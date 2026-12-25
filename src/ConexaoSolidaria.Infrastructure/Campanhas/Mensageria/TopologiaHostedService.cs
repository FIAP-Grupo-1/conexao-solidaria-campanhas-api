using ConexaoSolidaria.Infrastructure.Compartilhado;
using ConexaoSolidaria.Infrastructure.Compartilhado.Mensageria;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Exceptions;

namespace ConexaoSolidaria.Infrastructure.Campanhas.Mensageria;

/// <summary>
/// Conecta, declara a topologia e espera a conexão cair para repetir. O laço substitui a recuperação automática do
/// cliente, que não cobre a primeira conexão nem um broker recriado sem dados. Nunca derruba a API.
/// </summary>
internal sealed partial class TopologiaHostedService(
    IOptions<RabbitMqOptions> opcoes,
    TimeProvider timeProvider,
    ILogger<TopologiaHostedService> logger) : BackgroundService
{
    private const ushort PreconditionFailed = 406;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var fabrica = CriarFabrica(opcoes.Value);
        var espera = new EsperaProgressiva(TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(30));

        while (!stoppingToken.IsCancellationRequested)
        {
            TimeSpan proxima;
            try
            {
                await DeclararEAguardarQuedaAsync(fabrica, espera, stoppingToken);
                proxima = espera.Proxima();
                LogConexaoEncerrada(proxima.TotalSeconds);
            }
            catch (OperationInterruptedException ex) when (
                ex.ShutdownReason?.ReplyCode == PreconditionFailed && !stoppingToken.IsCancellationRequested)
            {
                proxima = espera.Proxima();
                LogTopologiaDivergente(ex, proxima.TotalSeconds);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                proxima = espera.Proxima();
                LogBrokerIndisponivel(ex, proxima.TotalSeconds);
            }

            await Task.Delay(proxima, timeProvider, stoppingToken);
        }
    }

    private async Task DeclararEAguardarQuedaAsync(
        ConnectionFactory fabrica, EsperaProgressiva espera, CancellationToken ct)
    {
        await using var conexao = await fabrica.CreateConnectionAsync(ct);

        // Assina antes de declarar: uma queda durante a declaração também encerra a espera abaixo.
        var queda = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        conexao.ConnectionShutdownAsync += (_, _) =>
        {
            queda.TrySetResult();
            return Task.CompletedTask;
        };

        await using (var canal = await conexao.CreateChannelAsync(cancellationToken: ct))
        {
            await TopologiaDoacoes.DeclararAsync(canal, ct);
        }

        LogTopologiaDeclarada();
        espera.Reiniciar();

        await queda.Task.WaitAsync(ct);
    }

    private static ConnectionFactory CriarFabrica(RabbitMqOptions opcoes) => new()
    {
        HostName = opcoes.Host,
        Port = opcoes.Port,
        VirtualHost = opcoes.VirtualHost,
        UserName = opcoes.Username,
        Password = opcoes.Password,
        AutomaticRecoveryEnabled = false,
        TopologyRecoveryEnabled = false,
        RequestedConnectionTimeout = TimeSpan.FromSeconds(10),
        ClientProvidedName = "conexao-solidaria-campanhas-api",
    };

    [LoggerMessage(EventId = 2000, Level = LogLevel.Information, Message = "Topologia do RabbitMQ declarada")]
    private partial void LogTopologiaDeclarada();

    [LoggerMessage(EventId = 2001, Level = LogLevel.Warning,
        Message = "RabbitMQ indisponível; nova tentativa em {EsperaSegundos} s")]
    private partial void LogBrokerIndisponivel(Exception exception, double esperaSegundos);

    [LoggerMessage(EventId = 2002, Level = LogLevel.Warning,
        Message = "Conexão com o RabbitMQ encerrada; reconectando em {EsperaSegundos} s")]
    private partial void LogConexaoEncerrada(double esperaSegundos);

    [LoggerMessage(EventId = 2003, Level = LogLevel.Error,
        Message = "Topologia do RabbitMQ diverge do contrato (406); confira os argumentos da fila. Nova tentativa em {EsperaSegundos} s")]
    private partial void LogTopologiaDivergente(Exception exception, double esperaSegundos);
}
