using OpenTelemetry.Metrics;

namespace ConexaoSolidaria.API.Configuration;

public static class MetricasConfig
{
    public static IServiceCollection AddMetricasConfig(this IServiceCollection services)
    {
        // Os dois medidores já vêm no .NET: requisições por rota e uso do processo.
        services.AddOpenTelemetry().WithMetrics(metricas => metricas
            .AddMeter("Microsoft.AspNetCore.Hosting", "System.Runtime")
            .AddPrometheusExporter());

        return services;
    }

    /// <summary>Sem autenticação, para o Prometheus ler de dentro do cluster. O Ingress não deve publicar esta rota.</summary>
    public static WebApplication MapMetricasConfig(this WebApplication app)
    {
        app.MapPrometheusScrapingEndpoint("/metrics").DisableHttpMetrics();

        return app;
    }
}
