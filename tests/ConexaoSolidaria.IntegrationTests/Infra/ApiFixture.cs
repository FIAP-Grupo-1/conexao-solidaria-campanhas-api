using System.Net;
using ConexaoSolidaria.Infrastructure.Campanhas.Mensageria;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using RabbitMQ.Client;
using Serilog.Core;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;

namespace ConexaoSolidaria.IntegrationTests.Infra;

/// <summary>Um PostgreSQL, um RabbitMQ e uma API para todas as classes da coleção; os dados são limpos entre os testes.</summary>
public sealed class ApiFixture : IAsyncLifetime
{
    private readonly string _senhaRabbitMq = Guid.NewGuid().ToString("N");
    private readonly PostgreSqlContainer _postgres;
    private readonly RabbitMqContainer _rabbitMq;
    private WebApplicationFactory<Program>? _api;
    private HttpClient? _cliente;

    public ApiFixture()
    {
        _postgres = new PostgreSqlBuilder("postgres:17-alpine")
            .WithPassword(Guid.NewGuid().ToString("N"))
            .Build();
        _rabbitMq = new RabbitMqBuilder("rabbitmq:4.3-management-alpine")
            .WithUsername("teste")
            .WithPassword(_senhaRabbitMq)
            .Build();
    }

    public LogsColetados Logs { get; } = new();

    public HttpClient Cliente => _cliente ?? throw new InvalidOperationException("A fixture ainda não foi iniciada.");

    public string ConnectionString => _postgres.GetConnectionString();

    public async Task InitializeAsync()
    {
        await Task.WhenAll(_postgres.StartAsync(), _rabbitMq.StartAsync());

        _api = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:DefaultConnection", ConnectionString);
            builder.UseSetting("RabbitMq:Host", _rabbitMq.Hostname);
            builder.UseSetting("RabbitMq:Port", _rabbitMq.GetMappedPublicPort(5672).ToString());
            builder.UseSetting("RabbitMq:Username", "teste");
            builder.UseSetting("RabbitMq:Password", _senhaRabbitMq);
            builder.UsarIdentidade();
            builder.ConfigureServices(services =>
            {
                services.AddSingleton<ILogEventSink>(Logs);
                services.AddSingleton<IStartupFilter, RotasDeErro>();
                services.AddSingleton<IStartupFilter, RotasProtegidas>();
            });
        });
        _cliente = _api.CreateClient();

        await Esperar.AteAsync(
            async () =>
            {
                using var resposta = await Cliente.GetAsync("/health/ready");
                return resposta.StatusCode == HttpStatusCode.OK;
            },
            TimeSpan.FromSeconds(60));
        await Esperar.AteAsync(
            () => Task.FromResult(Logs.Eventos.Any(evento =>
                evento.MessageTemplate.Text == "Topologia do RabbitMQ declarada")),
            TimeSpan.FromSeconds(60));
    }

    /// <summary>Conexão própria do teste com o broker, fora da API.</summary>
    public Task<IConnection> ConectarAoRabbitMqAsync() =>
        new ConnectionFactory { Uri = new Uri(_rabbitMq.GetConnectionString()) }.CreateConnectionAsync();

    /// <summary>Tudo o que o PostgreSQL escreveu desde que subiu.</summary>
    public async Task<string> LerLogsDoPostgresAsync()
    {
        var (saida, erros) = await _postgres.GetLogsAsync();
        return saida + erros;
    }

    /// <summary>Banco sem nenhuma migration, no mesmo servidor. Devolve a connection string dele.</summary>
    public async Task<string> CriarBancoVazioAsync()
    {
        var nome = $"vazio_{Guid.NewGuid():N}";
        await using var banco = NpgsqlDataSource.Create(ConnectionString);
        await using var comando = banco.CreateCommand($"CREATE DATABASE {nome}");
        await comando.ExecuteNonQueryAsync();

        // Sem pool: a conexão não fica aberta depois do teste.
        return new NpgsqlConnectionStringBuilder(ConnectionString) { Database = nome, Pooling = false }.ConnectionString;
    }

    /// <summary>Chamado antes de cada teste: nenhum enxerga dados deixados por outro.</summary>
    public async Task LimparAsync()
    {
        await using var banco = NpgsqlDataSource.Create(ConnectionString);
        await using var comando = banco.CreateCommand(
            """
            TRUNCATE campanhas.campanhas, campanhas.doacoes, campanhas.outbox,
                arrecadacao.totais_campanha, arrecadacao.doacoes_processadas;
            DELETE FROM identidade.usuarios WHERE papel = 'Doador';
            """);
        await comando.ExecuteNonQueryAsync();

        await using var conexao = await ConectarAoRabbitMqAsync();
        await using var canal = await conexao.CreateChannelAsync();
        await canal.QueuePurgeAsync(TopologiaDoacoes.Fila);
        await canal.QueuePurgeAsync(TopologiaDoacoes.FilaDlq);
    }

    public async Task DisposeAsync()
    {
        _cliente?.Dispose();
        if (_api is not null)
            await _api.DisposeAsync();

        await _postgres.DisposeAsync();
        await _rabbitMq.DisposeAsync();
    }
}
