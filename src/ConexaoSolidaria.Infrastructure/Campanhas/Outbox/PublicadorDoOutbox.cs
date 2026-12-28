using System.Text;
using ConexaoSolidaria.Application.Campanhas.Eventos;
using ConexaoSolidaria.Infrastructure.Campanhas.Mensageria;
using ConexaoSolidaria.Infrastructure.Compartilhado.Persistencia;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;

namespace ConexaoSolidaria.Infrastructure.Campanhas.Outbox;

/// <summary>
/// Publica os eventos pendentes, do mais antigo ao mais novo, e marca só os que o broker confirmou. Entrega "pelo menos uma
/// vez": se o processo cair entre a confirmação e o commit, a mensagem sai de novo, idêntica.
/// </summary>
internal sealed partial class PublicadorDoOutbox(
    IServiceScopeFactory scopeFactory,
    TimeProvider timeProvider,
    ILogger<PublicadorDoOutbox> logger)
{
    public const int TamanhoDoLote = 50;

    private const int VersaoDoContrato = 1;

    // Sem limite, um broker sem memória prenderia o publicador e a transação para sempre.
    private static readonly TimeSpan LimiteDaConfirmacao = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan LimiteDaGravacao = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Exige um canal com confirmação rastreada. Falha do banco é lançada; falha do broker volta no resultado, depois de
    /// gravar o que já foi confirmado. Com <paramref name="ct"/> cancelado, termina a mensagem em andamento e para.
    /// </summary>
    public async Task<ResultadoDoLote> PublicarLoteAsync(IChannel canal, CancellationToken ct)
    {
        await using var escopo = scopeFactory.CreateAsyncScope();
        var contexto = escopo.ServiceProvider.GetRequiredService<AppDbContext>();

        // A transação segura as linhas até gravar publicado_em; SKIP LOCKED faz outra réplica pegar as seguintes.
        await using var transacao = await contexto.Database.BeginTransactionAsync(ct);
        var pendentes = await contexto.Set<OutboxRegistro>()
            .FromSql(
                $"""
                SELECT * FROM campanhas.outbox WHERE publicado_em IS NULL
                ORDER BY criado_em LIMIT {TamanhoDoLote} FOR UPDATE SKIP LOCKED
                """)
            .ToListAsync(ct);

        var publicadas = 0;
        Exception? falha = null;
        foreach (var registro in pendentes)
        {
            if (ct.IsCancellationRequested)
                break;

            falha = await TentarPublicarAsync(canal, registro);
            if (falha is not null)
                break;

            registro.MarcarPublicado(timeProvider.GetUtcNow());
            publicadas++;
            LogPublicado(registro.Id, registro.CorrelationId);
        }

        if (publicadas > 0)
        {
            // Sem o ct: na parada da API, o que o broker confirmou ainda é gravado, para não sair de novo.
            using var limite = new CancellationTokenSource(LimiteDaGravacao);
            await contexto.SaveChangesAsync(limite.Token);
            await transacao.CommitAsync(limite.Token);
        }

        return new(publicadas, falha);
    }

    private static async Task<Exception?> TentarPublicarAsync(IChannel canal, OutboxRegistro registro)
    {
        var propriedades = new BasicProperties
        {
            MessageId = registro.Id.ToString(),
            Type = nameof(DoacaoRecebidaEvent),
            ContentType = "application/json",
            DeliveryMode = DeliveryModes.Persistent,
            CorrelationId = registro.CorrelationId,
            Headers = new Dictionary<string, object?> { ["x-schema-version"] = VersaoDoContrato },
        };

        using var limite = new CancellationTokenSource(LimiteDaConfirmacao);
        try
        {
            // Só volta depois da confirmação. Mandatory: sem fila ligada, lança em vez de perder a mensagem.
            await canal.BasicPublishAsync(
                TopologiaDoacoes.Exchange,
                TopologiaDoacoes.RoutingKey,
                mandatory: true,
                propriedades,
                Encoding.UTF8.GetBytes(registro.Conteudo),
                limite.Token);
            return null;
        }
        catch (OperationCanceledException) when (limite.IsCancellationRequested)
        {
            return new TimeoutException($"O RabbitMQ não confirmou a mensagem em {LimiteDaConfirmacao.TotalSeconds} s.");
        }
        catch (Exception ex)
        {
            return ex;
        }
    }

    // Não usar {EventId} no texto: o Serilog já tem uma propriedade com esse nome, e ela ficaria no lugar do id.
    [LoggerMessage(EventId = 2100, Level = LogLevel.Information,
        Message = "Evento de doação publicado: {MensagemId}, correlação {CorrelationId}")]
    private partial void LogPublicado(Guid mensagemId, string correlationId);
}
