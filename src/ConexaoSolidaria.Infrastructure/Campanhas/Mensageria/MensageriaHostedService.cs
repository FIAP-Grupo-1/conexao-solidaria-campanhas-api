using ConexaoSolidaria.Infrastructure.Campanhas.Outbox;
using ConexaoSolidaria.Infrastructure.Compartilhado;
using ConexaoSolidaria.Infrastructure.Compartilhado.Mensageria;
using ConexaoSolidaria.Infrastructure.Compartilhado.Persistencia;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Exceptions;

namespace ConexaoSolidaria.Infrastructure.Campanhas.Mensageria;

/// <summary>
/// Conecta, declara a topologia e publica o outbox até a conexão cair ou uma publicação falhar; então repete. O laço
/// substitui a recuperação automática do cliente, que não cobre a primeira conexão nem um broker recriado sem dados. Nunca
/// derruba a API.
/// </summary>
internal sealed partial class MensageriaHostedService(
    IOptions<RabbitMqOptions> opcoes,
    EstadoMigracoes migracoes,
    PublicadorDoOutbox publicador,
    TimeProvider timeProvider,
    ILogger<MensageriaHostedService> logger) : BackgroundService
{
    private const ushort PreconditionFailed = 406;

    private static readonly TimeSpan IntervaloDaConsulta = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan LimiteDoFechamento = TimeSpan.FromSeconds(2);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var fabrica = CriarFabrica(opcoes.Value);
        var espera = new EsperaProgressiva(TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(30));

        while (!stoppingToken.IsCancellationRequested)
        {
            TimeSpan proxima;
            try
            {
                var falha = await DeclararEPublicarAsync(fabrica, espera, stoppingToken);
                proxima = espera.Proxima();
                if (falha is null)
                    LogConexaoEncerrada(proxima.TotalSeconds);
                else
                    LogFalhaAoPublicar(falha, proxima.TotalSeconds);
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

    /// <summary>Devolve a falha que interrompeu a publicação, ou nulo se foi a conexão que caiu.</summary>
    private async Task<Exception?> DeclararEPublicarAsync(
        ConnectionFactory fabrica, EsperaProgressiva espera, CancellationToken ct)
    {
        await using var conexao = await fabrica.CreateConnectionAsync(ct);

        // Assina antes de declarar: uma queda durante a declaração também encerra o laço abaixo.
        var queda = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        conexao.ConnectionShutdownAsync += (_, _) =>
        {
            queda.TrySetResult();
            return Task.CompletedTask;
        };

        await using var canal = await conexao.CreateChannelAsync(
            new CreateChannelOptions(publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true), ct);
        try
        {
            await TopologiaDoacoes.DeclararAsync(canal, ct);
            LogTopologiaDeclarada();
            return await PublicarAteAQuedaAsync(canal, queda.Task, espera, ct);
        }
        finally
        {
            // Um broker travado não responde ao fechamento, e o cliente esperaria 20 s: a API não pararia a tempo.
            await conexao.AbortAsync(LimiteDoFechamento);
        }
    }

    private async Task<Exception?> PublicarAteAQuedaAsync(
        IChannel canal, Task queda, EsperaProgressiva espera, CancellationToken ct)
    {
        var esperaDoBanco = new EsperaProgressiva(IntervaloDaConsulta, TimeSpan.FromSeconds(30));
        while (!queda.IsCompleted)
        {
            ct.ThrowIfCancellationRequested();
            var intervalo = IntervaloDaConsulta;
            try
            {
                // Antes das migrations, a tabela do outbox pode não existir.
                var lote = migracoes.Concluidas ? await publicador.PublicarLoteAsync(canal, ct) : new(0, null);
                if (lote.FalhaDoBroker is not null)
                    return lote.FalhaDoBroker;

                // Só aqui, não ao conectar: um broker que aceita a conexão e recusa a publicação também é poupado.
                espera.Reiniciar();
                esperaDoBanco.Reiniciar();
                if (lote.Publicadas == PublicadorDoOutbox.TamanhoDoLote)
                    continue;
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                intervalo = esperaDoBanco.Proxima();
                LogOutboxIndisponivel(ex, intervalo.TotalSeconds);
            }

            await Task.WhenAny(queda, Task.Delay(intervalo, timeProvider, ct));
        }

        return null;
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

    [LoggerMessage(EventId = 2004, Level = LogLevel.Warning,
        Message = "Falha ao publicar no RabbitMQ; os eventos continuam no outbox. Reconectando em {EsperaSegundos} s")]
    private partial void LogFalhaAoPublicar(Exception exception, double esperaSegundos);

    [LoggerMessage(EventId = 2005, Level = LogLevel.Warning,
        Message = "Falha do banco ao ler ou gravar o outbox; nova tentativa em {EsperaSegundos} s")]
    private partial void LogOutboxIndisponivel(Exception exception, double esperaSegundos);
}
