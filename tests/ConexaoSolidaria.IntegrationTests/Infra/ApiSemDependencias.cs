using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Serilog.Core;

namespace ConexaoSolidaria.IntegrationTests.Infra;

/// <summary>API com banco e broker inalcançáveis, para o que responde antes de chegar a eles. Não usa container.</summary>
public sealed class ApiSemDependencias : IDisposable
{
    private readonly WebApplicationFactory<Program> _api;

    public ApiSemDependencias()
        : this(1_000_000)
    {
    }

    internal ApiSemDependencias(int? limitePorMinuto)
    {
        _api = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:DefaultConnection", "Host=127.0.0.1;Port=1;Database=inalcancavel");
            builder.UseSetting("RabbitMq:Host", "127.0.0.1");
            builder.UseSetting("RabbitMq:Port", "1");
            builder.UseSetting("RabbitMq:Username", "sem-uso");
            builder.UseSetting("RabbitMq:Password", "sem-uso");
            builder.UseSetting("Swagger:Enabled", "true");
            builder.UsarIdentidade(limitePorMinuto);
            builder.ConfigureServices(services =>
            {
                services.AddSingleton<ILogEventSink>(Logs);
                services.AddSingleton<IStartupFilter, IpDeTeste>();
                services.AddSingleton<IStartupFilter, RotasProtegidas>();
            });
        });
        Cliente = _api.CreateClient();
    }

    public HttpClient Cliente { get; }

    public IServiceProvider Servicos => _api.Services;

    public LogsColetados Logs { get; } = new();

    public void Dispose()
    {
        Cliente.Dispose();
        _api.Dispose();
    }
}
