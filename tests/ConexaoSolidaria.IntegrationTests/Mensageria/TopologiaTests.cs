using System.Text;
using ConexaoSolidaria.Infrastructure.Campanhas.Mensageria;
using ConexaoSolidaria.IntegrationTests.Infra;
using RabbitMQ.Client;
using RabbitMQ.Client.Exceptions;

namespace ConexaoSolidaria.IntegrationTests.Mensageria;

[Collection(ApiCollection.Nome)]
public sealed class TopologiaTests(ApiFixture api) : IAsyncLifetime
{
    private static readonly TimeSpan Limite = TimeSpan.FromSeconds(10);

    private IConnection _conexao = null!;
    private IChannel _canal = null!;

    public async Task InitializeAsync()
    {
        await api.LimparAsync();
        _conexao = await api.ConectarAoRabbitMqAsync();
        _canal = await _conexao.CreateChannelAsync();
    }

    public async Task DisposeAsync()
    {
        await _canal.DisposeAsync();
        await _conexao.DisposeAsync();
    }

    [Fact]
    public async Task DeclararAsync_QuandoTopologiaJaExiste_NaoDeveLancar() =>
        await Should.NotThrowAsync(() => TopologiaDoacoes.DeclararAsync(_canal, CancellationToken.None));

    [Fact]
    public async Task QueueDeclare_QuandoArgumentosDivergem_DeveFalharCom406()
    {
        var erro = await Should.ThrowAsync<OperationInterruptedException>(() => _canal.QueueDeclareAsync(
            TopologiaDoacoes.Fila,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: new Dictionary<string, object?> { ["x-queue-type"] = "quorum" }));

        erro.ShutdownReason!.ReplyCode.ShouldBe((ushort)406);
    }

    [Fact]
    public async Task Publicar_QuandoRoutingKeyDoContrato_DeveChegarAFila()
    {
        await PublicarAsync("mensagem-1");

        var entrega = await ReceberAsync(TopologiaDoacoes.Fila);

        Encoding.UTF8.GetString(entrega.Body.Span).ShouldBe("mensagem-1");
        await _canal.BasicAckAsync(entrega.DeliveryTag, multiple: false);
    }

    [Fact]
    public async Task Reject_QuandoSemRequeue_DeveIrDiretoParaADlq()
    {
        await PublicarAsync("invalida");
        var entrega = await ReceberAsync(TopologiaDoacoes.Fila);

        await _canal.BasicRejectAsync(entrega.DeliveryTag, requeue: false);

        var morta = await ReceberAsync(TopologiaDoacoes.FilaDlq);
        Encoding.UTF8.GetString(morta.Body.Span).ShouldBe("invalida");
        await _canal.BasicAckAsync(morta.DeliveryTag, multiple: false);
    }

    [Fact]
    public async Task Reject_QuandoSempreComRequeue_DeveEntregarSeisVezesEIrParaADlq()
    {
        await PublicarAsync("falha-passageira");

        for (var tentativa = 1; tentativa <= 6; tentativa++)
        {
            var entrega = await ReceberAsync(TopologiaDoacoes.Fila);
            await _canal.BasicRejectAsync(entrega.DeliveryTag, requeue: true);
        }

        var morta = await ReceberAsync(TopologiaDoacoes.FilaDlq);
        Encoding.UTF8.GetString(morta.Body.Span).ShouldBe("falha-passageira");
        await _canal.BasicAckAsync(morta.DeliveryTag, multiple: false);
        (await _canal.BasicGetAsync(TopologiaDoacoes.Fila, autoAck: true)).ShouldBeNull();
    }

    private async Task PublicarAsync(string corpo) =>
        await _canal.BasicPublishAsync(
            TopologiaDoacoes.Exchange,
            TopologiaDoacoes.RoutingKey,
            mandatory: true,
            new BasicProperties { Persistent = true },
            Encoding.UTF8.GetBytes(corpo));

    private async Task<BasicGetResult> ReceberAsync(string fila)
    {
        BasicGetResult? entrega = null;
        await Esperar.AteAsync(
            async () => (entrega = await _canal.BasicGetAsync(fila, autoAck: false)) is not null,
            Limite);
        return entrega!;
    }
}
