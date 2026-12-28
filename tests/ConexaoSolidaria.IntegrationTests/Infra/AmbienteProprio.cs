using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using RabbitMQ.Client;
using Serilog.Core;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;

namespace ConexaoSolidaria.IntegrationTests.Infra;

/// <summary>
/// PostgreSQL e RabbitMQ só do teste, para derrubar o broker sem atrapalhar a coleção. O broker cai por <c>rabbitmqctl</c>,
/// não pela parada do container, que mudaria a porta publicada.
/// </summary>
public sealed class AmbienteProprio : IAsyncLifetime
{
    private readonly string _senha = Guid.NewGuid().ToString("N");
    private readonly PostgreSqlContainer _postgres;
    private readonly RabbitMqContainer _rabbitMq;

    public AmbienteProprio()
    {
        _postgres = new PostgreSqlBuilder("postgres:17-alpine").WithPassword(_senha).Build();
        _rabbitMq = new RabbitMqBuilder("rabbitmq:4.3-management-alpine")
            .WithUsername("teste")
            .WithPassword(_senha)
            .Build();
    }

    public string ConnectionString => _postgres.GetConnectionString();

    public Task InitializeAsync() => Task.WhenAll(_postgres.StartAsync(), _rabbitMq.StartAsync());

    /// <summary>Uma réplica da API ligada a este banco e a este broker.</summary>
    public WebApplicationFactory<Program> CriarApi(LogsColetados logs) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:DefaultConnection", ConnectionString);
            builder.UseSetting("RabbitMq:Host", _rabbitMq.Hostname);
            builder.UseSetting("RabbitMq:Port", _rabbitMq.GetMappedPublicPort(5672).ToString());
            builder.UseSetting("RabbitMq:Username", "teste");
            builder.UseSetting("RabbitMq:Password", _senha);
            builder.UsarIdentidade();
            builder.ConfigureServices(services => services.AddSingleton<ILogEventSink>(logs));
        });

    public Task<IConnection> ConectarAoRabbitMqAsync() =>
        new ConnectionFactory { Uri = new Uri(_rabbitMq.GetConnectionString()) }.CreateConnectionAsync();

    public async Task ExecutarNoRabbitMqAsync(params string[] argumentos)
    {
        var resultado = await _rabbitMq.ExecAsync(["rabbitmqctl", .. argumentos]);
        resultado.ExitCode.ShouldBe(0L, resultado.Stderr);
    }

    public async Task DisposeAsync()
    {
        await _postgres.DisposeAsync();
        await _rabbitMq.DisposeAsync();
    }
}
