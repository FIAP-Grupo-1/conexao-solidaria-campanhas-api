using ConexaoSolidaria.Infrastructure.Compartilhado.Saude;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace ConexaoSolidaria.API.Configuration;

public sealed record SaudeResponse(string Status, IReadOnlyList<VerificacaoSaude> Checks);

public sealed record VerificacaoSaude(string Name, string Status);

public static class HealthChecksConfig
{
    private const string TagReady = "ready";

    public static IServiceCollection AddHealthChecksConfig(this IServiceCollection services)
    {
        // RabbitMQ fica de fora: a API precisa aceitar requisições com o broker parado.
        services.AddHealthChecks()
            .AddCheck<MigracoesHealthCheck>("migrations", tags: [TagReady])
            .AddCheck<PostgreSqlHealthCheck>("postgresql", tags: [TagReady], timeout: TimeSpan.FromSeconds(3));

        return services;
    }

    public static WebApplication MapHealthChecksConfig(this WebApplication app)
    {
        // Fora das métricas: as sondas chamam a cada poucos segundos e esconderiam o tráfego real.
        app.MapHealthChecks("/health/live", new HealthCheckOptions
        {
            Predicate = _ => false,
            ResponseWriter = EscreverAsync,
        }).DisableHttpMetrics();
        var prontidao = new HealthCheckOptions
        {
            Predicate = verificacao => verificacao.Tags.Contains(TagReady),
            ResponseWriter = EscreverAsync,
        };
        app.MapHealthChecks("/health/ready", prontidao).DisableHttpMetrics();
        // O endereço citado no enunciado, com o resultado do ready. Para liveness, use /health/live.
        app.MapHealthChecks("/health", prontidao).DisableHttpMetrics();

        return app;
    }

    // Só nome e status: descrição, exceção e duração revelariam detalhe interno.
    private static Task EscreverAsync(HttpContext context, HealthReport relatorio) =>
        context.Response.WriteAsJsonAsync(new SaudeResponse(
            relatorio.Status.ToString(),
            [.. relatorio.Entries.Select(item => new VerificacaoSaude(item.Key, item.Value.Status.ToString()))]));
}
