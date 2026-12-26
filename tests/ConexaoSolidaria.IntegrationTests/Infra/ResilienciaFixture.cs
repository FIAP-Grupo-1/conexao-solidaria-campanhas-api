using System.Net;
using System.Net.Sockets;
using Microsoft.AspNetCore.Mvc.Testing;
using Testcontainers.PostgreSql;

namespace ConexaoSolidaria.IntegrationTests.Infra;

/// <summary>PostgreSQL próprio, criado sem iniciar, e broker apontado para uma porta sem ninguém escutando.</summary>
public sealed class ResilienciaFixture : IAsyncLifetime
{
    private readonly string _senhaPostgres = Guid.NewGuid().ToString("N");
    private readonly int _portaPostgres = SortearPortaLivre();
    private WebApplicationFactory<Program>? _api;
    private HttpClient? _cliente;

    public ResilienciaFixture() =>
        Postgres = new PostgreSqlBuilder("postgres:17-alpine")
            .WithDatabase("resiliencia")
            .WithUsername("teste")
            .WithPassword(_senhaPostgres)
            .WithPortBinding(_portaPostgres, 5432)
            .Build();

    public PostgreSqlContainer Postgres { get; }

    public HttpClient Cliente => _cliente ?? throw new InvalidOperationException("A fixture ainda não foi iniciada.");

    public Task InitializeAsync()
    {
        // Montada à mão: o container ainda não existe e não informa a connection string.
        var connectionString =
            $"Host=127.0.0.1;Port={_portaPostgres};Database=resiliencia;Username=teste;Password={_senhaPostgres}";

        _api = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:DefaultConnection", connectionString);
            builder.UseSetting("RabbitMq:Host", "127.0.0.1");
            builder.UseSetting("RabbitMq:Port", SortearPortaLivre().ToString());
            builder.UseSetting("RabbitMq:Username", "teste");
            builder.UseSetting("RabbitMq:Password", Guid.NewGuid().ToString("N"));
            builder.UsarIdentidade();
        });
        _cliente = _api.CreateClient();
        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        _cliente?.Dispose();
        if (_api is not null)
            await _api.DisposeAsync();

        await Postgres.DisposeAsync();
    }

    private static int SortearPortaLivre()
    {
        using var ouvinte = new TcpListener(IPAddress.Loopback, 0);
        ouvinte.Start();
        return ((IPEndPoint)ouvinte.LocalEndpoint).Port;
    }
}
