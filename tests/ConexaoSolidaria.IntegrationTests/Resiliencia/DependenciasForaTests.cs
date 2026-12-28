using System.Diagnostics;
using System.Net;
using ConexaoSolidaria.Infrastructure.Compartilhado.Persistencia;
using ConexaoSolidaria.IntegrationTests.Infra;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Serilog.Core;
using Serilog.Events;
using Testcontainers.PostgreSql;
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
        (await ObterStatusAsync("/health")).ShouldBe(HttpStatusCode.ServiceUnavailable);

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

        // Banco travado: a conexão não é recusada, só fica sem resposta. Quem encerra a espera é o limite da API.
        await ambiente.Postgres.PauseAsync();
        try
        {
            // A primeira chamada usa a conexão que já está no pool; as seguintes precisam abrir outra.
            for (var chamada = 1; chamada <= 3; chamada++)
            {
                relogio.Restart();
                (await ObterStatusAsync("/health/ready")).ShouldBe(HttpStatusCode.ServiceUnavailable);
                relogio.Elapsed.ShouldBeLessThanOrEqualTo(LimiteDaResposta, $"chamada {chamada} com o banco pausado");
            }

            (await ObterStatusAsync("/health/live")).ShouldBe(HttpStatusCode.OK);
        }
        finally
        {
            await ambiente.Postgres.UnpauseAsync();
        }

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

/// <summary>
/// Parada da API com o broker conectado. Broker próprio, para contar só as conexões dela. O banco fica no ar e já
/// migrado: fora do ar ou vazio, o EF Core registra erros de migration que nada têm a ver com a parada.
/// </summary>
public sealed class ParadaComBrokerConectadoTests : IAsyncLifetime
{
    private const string NomeDaConexao = "conexao-solidaria-campanhas-api";

    private static readonly TimeSpan Limite = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan LimiteDaParada = TimeSpan.FromSeconds(10);

    private readonly string _senha = Guid.NewGuid().ToString("N");
    private readonly LogsColetados _logs = new();
    private readonly PostgreSqlContainer _postgres;
    private readonly RabbitMqContainer _rabbitMq;

    public ParadaComBrokerConectadoTests()
    {
        _postgres = new PostgreSqlBuilder("postgres:17-alpine")
            .WithPassword(_senha)
            .Build();
        _rabbitMq = new RabbitMqBuilder("rabbitmq:4.3-management-alpine")
            .WithUsername("teste")
            .WithPassword(_senha)
            .Build();
    }

    public async Task InitializeAsync()
    {
        await Task.WhenAll(_postgres.StartAsync(), _rabbitMq.StartAsync());

        var opcoes = new DbContextOptionsBuilder<AppDbContext>();
        AppDbContext.Configurar(opcoes, _postgres.GetConnectionString());
        await using var contexto = new AppDbContext(opcoes.Options);
        await contexto.Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        await _postgres.DisposeAsync();
        await _rabbitMq.DisposeAsync();
    }

    [Fact]
    public async Task StopAsync_QuandoBrokerConectado_DevePararSemErroEFecharAConexao()
    {
        await using var api = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:DefaultConnection", _postgres.GetConnectionString());
            builder.UseSetting("RabbitMq:Host", _rabbitMq.Hostname);
            builder.UseSetting("RabbitMq:Port", _rabbitMq.GetMappedPublicPort(5672).ToString());
            builder.UseSetting("RabbitMq:Username", "teste");
            builder.UseSetting("RabbitMq:Password", _senha);
            builder.UsarIdentidade();
            builder.ConfigureServices(services => services.AddSingleton<ILogEventSink>(_logs));
        });
        var host = api.Services.GetRequiredService<IHost>();
        await EsperarLogAsync("Migrations aplicadas");
        await EsperarLogAsync("Topologia do RabbitMQ declarada");
        (await ListarConexoesAsync()).ShouldContain(NomeDaConexao);

        var relogio = Stopwatch.StartNew();
        await Should.NotThrowAsync(() => host.StopAsync());

        relogio.Elapsed.ShouldBeLessThan(LimiteDaParada);
        await Esperar.AteAsync(
            async () => !(await ListarConexoesAsync()).Contains(NomeDaConexao),
            LimiteDaParada);
        _logs.Eventos
            .Where(evento => evento.Level >= LogEventLevel.Error)
            .Select(evento => $"{evento.RenderMessage()} {evento.Exception}")
            .ShouldBeEmpty();
    }

    private Task EsperarLogAsync(string mensagem) =>
        Esperar.AteAsync(
            () => Task.FromResult(_logs.Eventos.Any(evento => evento.MessageTemplate.Text == mensagem)),
            Limite);

    private async Task<string> ListarConexoesAsync()
    {
        var resultado = await _rabbitMq.ExecAsync(["rabbitmqctl", "-q", "list_connections", "client_properties"]);
        resultado.ExitCode.ShouldBe(0L, resultado.Stderr);
        return resultado.Stdout;
    }
}
