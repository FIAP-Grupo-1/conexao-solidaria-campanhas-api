using RabbitMQ.Client;

namespace ConexaoSolidaria.Infrastructure.Campanhas.Mensageria;

/// <summary>
/// Exchanges, filas e bindings do contrato com o Worker (docs/contrato-doacao-recebida.md).
/// Qualquer argumento diferente faz o broker recusar a declaração com 406.
/// </summary>
public static class TopologiaDoacoes
{
    public const string Exchange = "conexao-solidaria.doacoes";
    public const string ExchangeDlx = "conexao-solidaria.doacoes.dlx";
    public const string Fila = "arrecadacao.doacao-recebida";
    public const string FilaDlq = "arrecadacao.doacao-recebida.dlq";
    public const string RoutingKey = "doacao.recebida";
    public const string RoutingKeyDlq = "arrecadacao.doacao-recebida";

    /// <summary>Declaração idempotente. A DLQ vem antes da fila principal, para nenhuma mensagem rejeitada se perder.</summary>
    public static async Task DeclararAsync(IChannel canal, CancellationToken ct)
    {
        await canal.ExchangeDeclareAsync(Exchange, ExchangeType.Topic, durable: true, autoDelete: false, cancellationToken: ct);
        await canal.ExchangeDeclareAsync(ExchangeDlx, ExchangeType.Direct, durable: true, autoDelete: false, cancellationToken: ct);

        await canal.QueueDeclareAsync(
            FilaDlq,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: new Dictionary<string, object?> { ["x-queue-type"] = "classic" },
            cancellationToken: ct);
        await canal.QueueBindAsync(FilaDlq, ExchangeDlx, RoutingKeyDlq, cancellationToken: ct);

        await canal.QueueDeclareAsync(
            Fila,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: new Dictionary<string, object?>
            {
                ["x-queue-type"] = "quorum",
                ["x-delivery-limit"] = 5,
                ["x-dead-letter-exchange"] = ExchangeDlx,
                ["x-dead-letter-routing-key"] = RoutingKeyDlq,
            },
            cancellationToken: ct);
        await canal.QueueBindAsync(Fila, Exchange, RoutingKey, cancellationToken: ct);
    }
}
