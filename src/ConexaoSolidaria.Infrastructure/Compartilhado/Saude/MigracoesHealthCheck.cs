using ConexaoSolidaria.Infrastructure.Compartilhado.Persistencia;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace ConexaoSolidaria.Infrastructure.Compartilhado.Saude;

public sealed class MigracoesHealthCheck(EstadoMigracoes estado) : IHealthCheck
{
    public Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context, CancellationToken cancellationToken = default) =>
        Task.FromResult(estado.Concluidas ? HealthCheckResult.Healthy() : HealthCheckResult.Unhealthy());
}
