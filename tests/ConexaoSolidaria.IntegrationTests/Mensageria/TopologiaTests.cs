using System.Collections.Concurrent;
using System.Text;
using ConexaoSolidaria.Infrastructure.Campanhas.Mensageria;
using ConexaoSolidaria.Infrastructure.Campanhas.Outbox;
using ConexaoSolidaria.Infrastructure.Compartilhado.Mensageria;
using ConexaoSolidaria.Infrastructure.Compartilhado.Persistencia;
using ConexaoSolidaria.IntegrationTests.Infra;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Exceptions;
using Testcontainers.RabbitMq;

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

    // R-03: valores literais de docs/contrato-doacao-recebida.md §2, de propósito sem as constantes do código.
    [Fact]
    public async Task Declarar_QuandoValoresLiteraisDoContrato_NaoDeveFalharCom406() =>
        await Should.NotThrowAsync(async () =>
        {
            await _canal.ExchangeDeclareAsync("conexao-solidaria.doacoes", "topic", durable: true, autoDelete: false);
            await _canal.ExchangeDeclareAsync("conexao-solidaria.doacoes.dlx", "direct", durable: true, autoDelete: false);
            await _canal.QueueDeclareAsync(
                "arrecadacao.doacao-recebida",
                durable: true,
                exclusive: false,
                autoDelete: false,
                arguments: new Dictionary<string, object?>
                {
                    ["x-queue-type"] = "quorum",
                    ["x-delivery-limit"] = 5,
                    ["x-dead-letter-exchange"] = "conexao-solidaria.doacoes.dlx",
                    ["x-dead-letter-routing-key"] = "arrecadacao.doacao-recebida",
                });
            await _canal.QueueDeclareAsync(
                "arrecadacao.doacao-recebida.dlq",
                durable: true,
                exclusive: false,
                autoDelete: false,
                arguments: new Dictionary<string, object?> { ["x-queue-type"] = "classic" });
        });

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

/// <summary>
/// R-04: laço de reconexão e ramo do 406 do serviço. Cada teste tem o próprio broker, porque cria fila divergente ou
/// fecha conexões, o que atrapalharia a API da coleção.
/// </summary>
public sealed class TopologiaTestsReconexao : IAsyncLifetime
{
    private const int TopologiaDeclarada = 2000;
    private const int BrokerIndisponivel = 2001;
    private const int ConexaoEncerrada = 2002;
    private const int TopologiaDivergente = 2003;
    private const int OutboxIndisponivel = 2005;
    private const string Usuario = "teste";

    private static readonly TimeSpan Limite = TimeSpan.FromSeconds(30);

    private readonly string _senha = Guid.NewGuid().ToString("N");
    private readonly EventosDoServico _eventos = new();
    private readonly RabbitMqContainer _rabbitMq;

    public TopologiaTestsReconexao() =>
        _rabbitMq = new RabbitMqBuilder("rabbitmq:4.3-management-alpine")
            .WithUsername(Usuario)
            .WithPassword(_senha)
            .Build();

    public Task InitializeAsync() => _rabbitMq.StartAsync();

    public async Task DisposeAsync() => await _rabbitMq.DisposeAsync();

    [Fact]
    public async Task ExecuteAsync_QuandoFilaTemArgumentoDivergente_DeveRegistrar2003ERepetir()
    {
        await using var conexao = await ConectarAsync();
        await using var canal = await conexao.CreateChannelAsync();
        await canal.QueueDeclareAsync(
            TopologiaDoacoes.Fila,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: new Dictionary<string, object?> { ["x-queue-type"] = "quorum" });
        using var servico = CriarServico();

        await servico.StartAsync(CancellationToken.None);
        await EsperarEventoAsync(TopologiaDivergente, vezes: 2);
        await servico.StopAsync(CancellationToken.None);

        _eventos.Contar(BrokerIndisponivel).ShouldBe(0);
        _eventos.Contar(TopologiaDeclarada).ShouldBe(0);
    }

    [Fact]
    public async Task ExecuteAsync_QuandoBrokerFechaAConexao_DeveRegistrar2002ERedeclararATopologia()
    {
        using var servico = CriarServico();
        await servico.StartAsync(CancellationToken.None);
        await EsperarEventoAsync(TopologiaDeclarada, vezes: 1);
        await using (var conexao = await ConectarAsync())
        {
            await using var canal = await conexao.CreateChannelAsync();
            await canal.QueueDeleteAsync(TopologiaDoacoes.Fila);
        }

        var fechamento = await _rabbitMq.ExecAsync(["rabbitmqctl", "close_all_connections", "teste do R-04"]);

        fechamento.ExitCode.ShouldBe(0L, fechamento.Stderr);
        await EsperarEventoAsync(ConexaoEncerrada, vezes: 1);
        await EsperarEventoAsync(TopologiaDeclarada, vezes: 2);
        await using var novaConexao = await ConectarAsync();
        await using var novoCanal = await novaConexao.CreateChannelAsync();
        // A fila foi apagada: só existe e recebe pela routing key se o serviço a declarou e a ligou de novo.
        await novoCanal.BasicPublishAsync(
            TopologiaDoacoes.Exchange, TopologiaDoacoes.RoutingKey, mandatory: true, "apos-queda"u8.ToArray());
        await Esperar.AteAsync(
            async () => await novoCanal.BasicGetAsync(TopologiaDoacoes.Fila, autoAck: true) is not null,
            Limite);
        await servico.StopAsync(CancellationToken.None);
        _eventos.Contar(BrokerIndisponivel).ShouldBe(0);
        // As migrations não foram marcadas como concluídas: consultar o outbox já seria erro.
        _eventos.Contar(OutboxIndisponivel).ShouldBe(0);
    }

    // Sem marcar as migrations como concluídas, o serviço só cuida da topologia e nunca chega ao banco.
    private MensageriaHostedService CriarServico() =>
        new(
            Options.Create(new RabbitMqOptions
            {
                Host = _rabbitMq.Hostname,
                Port = _rabbitMq.GetMappedPublicPort(5672),
                Username = Usuario,
                Password = _senha,
            }),
            new EstadoMigracoes(),
            new PublicadorDoOutbox(
                new ServiceCollection().BuildServiceProvider().GetRequiredService<IServiceScopeFactory>(),
                TimeProvider.System,
                NullLogger<PublicadorDoOutbox>.Instance),
            TimeProvider.System,
            _eventos);

    private Task<IConnection> ConectarAsync() =>
        new ConnectionFactory { Uri = new Uri(_rabbitMq.GetConnectionString()) }.CreateConnectionAsync();

    private Task EsperarEventoAsync(int evento, int vezes) =>
        Esperar.AteAsync(() => Task.FromResult(_eventos.Contar(evento) >= vezes), Limite);

    /// <summary>Logger em memória: guarda só o id de cada evento do serviço.</summary>
    private sealed class EventosDoServico : ILogger<MensageriaHostedService>
    {
        private readonly ConcurrentQueue<int> _ids = new();

        public int Contar(int evento) => _ids.Count(id => id == evento);

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter) => _ids.Enqueue(eventId.Id);
    }
}
