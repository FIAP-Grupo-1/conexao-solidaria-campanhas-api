using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace ConexaoSolidaria.Infrastructure.Compartilhado.Persistencia;

/// <summary>
/// Aplica as migrations e os dados iniciais em segundo plano, sem limite de tentativas: banco fora do ar não pode virar
/// reinício em laço.
/// Entre réplicas vale o bloqueio do EF Core; a nova tentativa cobre a corrida na criação da tabela de histórico.
/// </summary>
internal sealed partial class MigracoesHostedService(
    IServiceScopeFactory scopeFactory,
    EstadoMigracoes estado,
    TimeProvider timeProvider,
    ILogger<MigracoesHostedService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var espera = new EsperaProgressiva(TimeSpan.FromSeconds(3), TimeSpan.FromSeconds(30));

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var escopo = scopeFactory.CreateAsyncScope();
                var contexto = escopo.ServiceProvider.GetRequiredService<AppDbContext>();
                await contexto.Database.MigrateAsync(stoppingToken);

                // Antes de marcar como concluídas: a API não pode ficar pronta sem os dados iniciais.
                foreach (var inicializador in escopo.ServiceProvider.GetServices<IInicializadorDeDados>())
                    await inicializador.ExecutarAsync(stoppingToken);

                estado.MarcarConcluidas();
                LogMigracoesAplicadas();
                return;
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                var proxima = espera.Proxima();
                LogFalhaAoPreparar(ex, proxima.TotalSeconds);
                await Task.Delay(proxima, timeProvider, stoppingToken);
            }
        }
    }

    [LoggerMessage(EventId = 1000, Level = LogLevel.Information, Message = "Migrations aplicadas")]
    private partial void LogMigracoesAplicadas();

    [LoggerMessage(EventId = 1001, Level = LogLevel.Warning,
        Message = "Falha ao preparar o banco; nova tentativa em {EsperaSegundos} s")]
    private partial void LogFalhaAoPreparar(Exception exception, double esperaSegundos);
}
