using ConexaoSolidaria.Infrastructure.Compartilhado.Persistencia;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace ConexaoSolidaria.Infrastructure.Compartilhado.Saude;

/// <summary>Falha e estouro de tempo viram Unhealthy no próprio serviço de health checks, que captura a exceção.</summary>
/// <remarks>
/// Com o banco travado, o Npgsql não volta quando o token é cancelado. Por isso o limite vale para a espera: a consulta
/// abandonada termina sozinha, pelos limites do Npgsql, em um escopo próprio que só é descartado depois dela.
/// </remarks>
public sealed class PostgreSqlHealthCheck(IServiceScopeFactory scopeFactory) : IHealthCheck
{
    private static readonly TimeSpan LimiteDoComando = TimeSpan.FromSeconds(3);

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        // Sem o token: o cancelamento do Npgsql abre outra conexão de forma síncrona e atrasaria o fim da espera.
        var consulta = Task.Run(ConsultarAsync, CancellationToken.None);

        // Lê a exceção de uma consulta abandonada, para ela não virar exceção não observada.
        _ = consulta.ContinueWith(
            static tarefa => _ = tarefa.Exception,
            CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted,
            TaskScheduler.Default);

        // O token termina no limite registrado para a verificação ou quando a requisição é cancelada.
        await consulta.WaitAsync(cancellationToken);
        return HealthCheckResult.Healthy();
    }

    private async Task ConsultarAsync()
    {
        await using var escopo = scopeFactory.CreateAsyncScope();
        var contexto = escopo.ServiceProvider.GetRequiredService<AppDbContext>();
        contexto.Database.SetCommandTimeout(LimiteDoComando);
        await contexto.Database.ExecuteSqlRawAsync("SELECT 1");
    }
}
