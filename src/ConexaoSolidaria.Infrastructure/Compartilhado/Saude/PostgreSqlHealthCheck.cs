using ConexaoSolidaria.Infrastructure.Compartilhado.Persistencia;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace ConexaoSolidaria.Infrastructure.Compartilhado.Saude;

/// <summary>Falha e estouro de tempo viram Unhealthy no próprio serviço de health checks, que captura a exceção.</summary>
public sealed class PostgreSqlHealthCheck(AppDbContext contexto) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        await contexto.Database.ExecuteSqlRawAsync("SELECT 1", cancellationToken);
        return HealthCheckResult.Healthy();
    }
}
