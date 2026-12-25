using System.Diagnostics;
using System.Net;
using ConexaoSolidaria.IntegrationTests.Infra;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Serilog.Core;
using Serilog.Events;
using Testcontainers.RabbitMq;

namespace ConexaoSolidaria.IntegrationTests.Resiliencia;

[Collection(ResilienciaCollection.Nome)]
public sealed class DependenciasForaTests(ResilienciaFixture ambiente)
{
    // A espera entre tentativas de migration chega a 30 s.
    private static readonly TimeSpan Limite = TimeSpan.FromSeconds(90);

    private static readonly TimeSpan LimiteDaResposta = TimeSpan.FromSeconds(5);

    [Fact]
    public async Task Health_QuandoDependenciasCaemEVoltam_DeveManterLiveERefletirSoOBancoNoReady()
    {
        // Sobe sem banco e sem broker.
        (await ObterStatusAsync("/health/live")).ShouldBe(HttpStatusCode.OK);
        (await ObterStatusAsync("/health/ready")).ShouldBe(HttpStatusCode.ServiceUnavailable);

        // Banco no ar, broker ainda fora.
        await ambiente.Postgres.StartAsync();
        await EsperarReadyAsync(HttpStatusCode.OK);

        // Banco cai depois das migrations.
        await ambiente.Postgres.StopAsync();
        await EsperarReadyAsync(HttpStatusCode.ServiceUnavailable);
        var relogio = Stopwatch.StartNew();
        (await ObterStatusAsync("/health/ready")).ShouldBe(HttpStatusCode.ServiceUnavailable);
        relogio.Elapsed.ShouldBeLessThanOrEqualTo(LimiteDaResposta);
        (await ObterStatusAsync("/health/live")).ShouldBe(HttpStatusCode.OK);

        // Banco volta sem reiniciar a API.
        await ambiente.Postgres.StartAsync();
        await EsperarReadyAsync(HttpStatusCode.OK);
    }

    private Task EsperarReadyAsync(HttpStatusCode esperado) =>
        Esperar.AteAsync(async () => await ObterStatusAsync("/health/ready") == esperado, Limite);

    private async Task<HttpStatusCode> ObterStatusAsync(string rota)
    {
        using var resposta = await ambiente.Cliente.GetAsync(rota);
        return resposta.StatusCode;
    }
}

/// <summary>Parada da API com o broker conectado. Broker próprio, para contar só as conexões dela.</summary>
public sealed class ParadaComBrokerConectadoTests : IAsyncLifetime
{
    private const string NomeDaConexao = "conexao-solidaria-campanhas-api";

    private static readonly TimeSpan Limite = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan LimiteDaParada = TimeSpan.FromSeconds(10);

    private readonly string _senha = Guid.NewGuid().ToString("N");
    private readonly LogsColetados _logs = new();
    private readonly RabbitMqContainer _rabbitMq;

    public ParadaComBrokerConectadoTests() =>
        _rabbitMq = new RabbitMqBuilder("rabbitmq:4.3-management-alpine")
            .WithUsername("teste")
            .WithPassword(_senha)
            .Build();

    public Task InitializeAsync() => _rabbitMq.StartAsync();

    public async Task DisposeAsync() => await _rabbitMq.DisposeAsync();

    [Fact]
    public async Task StopAsync_QuandoBrokerConectado_DevePararSemErroEFecharAConexao()
    {
        await using var api = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            // O banco não entra neste cenário: a porta 1 não tem ninguém escutando.
            builder.UseSetting(
                "ConnectionStrings:DefaultConnection",
                $"Host=127.0.0.1;Port=1;Database=parada;Username=teste;Password={_senha}");
            builder.UseSetting("RabbitMq:Host", _rabbitMq.Hostname);
            builder.UseSetting("RabbitMq:Port", _rabbitMq.GetMappedPublicPort(5672).ToString());
            builder.UseSetting("RabbitMq:Username", "teste");
            builder.UseSetting("RabbitMq:Password", _senha);
            builder.ConfigureServices(services => services.AddSingleton<ILogEventSink>(_logs));
        });
        var host = api.Services.GetRequiredService<IHost>();
        await Esperar.AteAsync(
            () => Task.FromResult(_logs.Eventos.Any(evento =>
                evento.MessageTemplate.Text == "Topologia do RabbitMQ declarada")),
            Limite);
        (await ListarConexoesAsync()).ShouldContain(NomeDaConexao);

        var relogio = Stopwatch.StartNew();
        await Should.NotThrowAsync(() => host.StopAsync());

        relogio.Elapsed.ShouldBeLessThan(LimiteDaParada);
        await Esperar.AteAsync(
            async () => !(await ListarConexoesAsync()).Contains(NomeDaConexao),
            LimiteDaParada);
        _logs.Eventos.ShouldNotContain(evento => evento.Level >= LogEventLevel.Error);
    }

    private async Task<string> ListarConexoesAsync()
    {
        var resultado = await _rabbitMq.ExecAsync(["rabbitmqctl", "-q", "list_connections", "client_properties"]);
        resultado.ExitCode.ShouldBe(0L, resultado.Stderr);
        return resultado.Stdout;
    }
}
