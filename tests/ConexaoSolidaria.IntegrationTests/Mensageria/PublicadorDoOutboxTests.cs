using System.Text;
using ConexaoSolidaria.Application.Campanhas.Eventos;
using ConexaoSolidaria.Infrastructure.Campanhas.Outbox;
using ConexaoSolidaria.Infrastructure.Compartilhado.Persistencia;
using ConexaoSolidaria.IntegrationTests.Infra;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using NSubstitute;
using RabbitMQ.Client;

namespace ConexaoSolidaria.IntegrationTests.Mensageria;

/// <summary>
/// Um lote por vez, com banco próprio (no da coleção, a API publicaria antes) e canal falso, para falhar ou parar no ponto
/// exato. O broker de verdade está em <c>DoacoesTests</c> e em <c>BrokerForaTests</c>.
/// </summary>
[Collection(ApiCollection.Nome)]
public sealed class PublicadorDoOutboxTests(ApiFixture api) : IAsyncLifetime
{
    private static readonly TimeSpan Limite = TimeSpan.FromSeconds(30);
    private static readonly DateTimeOffset Inicio = new(2027, 1, 15, 12, 0, 0, TimeSpan.Zero);

    private readonly List<ServiceProvider> _replicas = [];
    private readonly List<(string Id, string Corpo)> _enviadas = [];
    private string _connectionString = "";
    private NpgsqlDataSource _banco = null!;

    public async Task InitializeAsync()
    {
        _connectionString = await api.CriarBancoVazioAsync();
        _banco = NpgsqlDataSource.Create(_connectionString);
        await using var contexto = CriarContexto();
        await contexto.Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        foreach (var replica in _replicas)
            await replica.DisposeAsync();

        await _banco.DisposeAsync();
    }

    [Fact]
    public async Task PublicarLoteAsync_QuandoHaMaisQueUmLote_DevePublicarDoMaisAntigoAoMaisNovo()
    {
        var ids = await PreencherAsync(51);
        var publicador = CriarPublicador();
        var canal = CriarCanal(() => Task.CompletedTask);

        (await publicador.PublicarLoteAsync(canal, CancellationToken.None)).ShouldBe(new(50, null));
        (await publicador.PublicarLoteAsync(canal, CancellationToken.None)).ShouldBe(new(1, null));
        (await publicador.PublicarLoteAsync(canal, CancellationToken.None)).ShouldBe(new(0, null));

        _enviadas.Select(enviada => enviada.Id).ShouldBe(ids);
    }

    [Fact]
    public async Task PublicarLoteAsync_QuandoOBrokerFalha_DevePararEGravarSoAsConfirmadas()
    {
        var ids = await PreencherAsync(4);
        var falha = new InvalidOperationException("falha na terceira");
        var canal = CriarCanal(() => _enviadas.Count == 3 ? Task.FromException(falha) : Task.CompletedTask);

        var resultado = await CriarPublicador().PublicarLoteAsync(canal, CancellationToken.None);

        resultado.ShouldBe(new(2, falha));
        _enviadas.Count.ShouldBe(3);
        (await ListarPendentesAsync()).ShouldBe(ids[2..]);
    }

    [Fact]
    public async Task PublicarLoteAsync_QuandoAApiPara_DeveTerminarAMensagemEGravarOQueFoiConfirmado()
    {
        var ids = await PreencherAsync(4);
        using var parada = new CancellationTokenSource();
        var canal = CriarCanal(() => _enviadas.Count == 2 ? parada.CancelAsync() : Task.CompletedTask);

        var resultado = await CriarPublicador().PublicarLoteAsync(canal, parada.Token);

        resultado.ShouldBe(new(2, null));
        (await ListarPendentesAsync()).ShouldBe(ids[2..]);
    }

    // Outra réplica no meio do lote: nem espera, nem envia as mesmas.
    [Fact]
    public async Task PublicarLoteAsync_QuandoOutraReplicaEstaPublicando_DevePegarSoAsLivres()
    {
        var ids = await PreencherAsync(51);
        var outra = CriarPublicador();
        ResultadoDoLote? daOutra = null;
        var canal = CriarCanal(async () =>
        {
            if (_enviadas.Count == 1)
            {
                daOutra = await outra
                    .PublicarLoteAsync(CriarCanal(() => Task.CompletedTask), CancellationToken.None).WaitAsync(Limite);
            }
        });

        var resultado = await CriarPublicador().PublicarLoteAsync(canal, CancellationToken.None);

        resultado.ShouldBe(new(50, null));
        daOutra.ShouldBe(new(1, null));
        _enviadas.Select(enviada => enviada.Id).ShouldBe(ids, ignoreOrder: true);
    }

    [Fact]
    public async Task PublicarLoteAsync_QuandoOCommitFalhaDepoisDaConfirmacao_DeveRepetirAMensagemIdentica()
    {
        await PreencherAsync(1);
        var canal = CriarCanal(() => Task.CompletedTask);

        await Should.ThrowAsync<TimeoutException>(
            () => CriarPublicador(new CommitQueFalha()).PublicarLoteAsync(canal, CancellationToken.None));
        (await CriarPublicador().PublicarLoteAsync(canal, CancellationToken.None)).ShouldBe(new(1, null));

        _enviadas.Count.ShouldBe(2);
        _enviadas[1].ShouldBe(_enviadas[0]);
        (await ListarPendentesAsync()).ShouldBeEmpty();
    }

    private IChannel CriarCanal(Func<Task> aoPublicar)
    {
        var canal = Substitute.For<IChannel>();
        canal.BasicPublishAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                mandatory: true,
                Arg.Any<BasicProperties>(),
                Arg.Any<ReadOnlyMemory<byte>>(),
                Arg.Any<CancellationToken>())
            .Returns(chamada =>
            {
                _enviadas.Add((
                    chamada.Arg<BasicProperties>().MessageId!,
                    Encoding.UTF8.GetString(chamada.Arg<ReadOnlyMemory<byte>>().Span)));
                return new ValueTask(aoPublicar());
            });
        return canal;
    }

    private PublicadorDoOutbox CriarPublicador(params IInterceptor[] interceptadores)
    {
        var replica = new ServiceCollection()
            .AddDbContext<AppDbContext>(opcoes =>
            {
                AppDbContext.Configurar(opcoes, _connectionString);
                opcoes.AddInterceptors(interceptadores);
            })
            .BuildServiceProvider();
        _replicas.Add(replica);
        return new(
            replica.GetRequiredService<IServiceScopeFactory>(),
            TimeProvider.System,
            NullLogger<PublicadorDoOutbox>.Instance);
    }

    private AppDbContext CriarContexto()
    {
        var opcoes = new DbContextOptionsBuilder<AppDbContext>();
        AppDbContext.Configurar(opcoes, _connectionString);
        return new(opcoes.Options);
    }

    /// <summary>Grava do mais novo ao mais antigo, para a ordem da tabela não ajudar. Devolve os ids do mais antigo ao mais novo.</summary>
    private async Task<string[]> PreencherAsync(int quantidade)
    {
        var registros = Enumerable.Range(0, quantidade)
            .Select(segundo => OutboxRegistro.De(
                new DoacaoRecebidaEvent(
                    Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 10m, Inicio.AddSeconds(segundo)),
                "teste"))
            .ToArray();
        await using var contexto = CriarContexto();
        foreach (var registro in registros.Reverse())
        {
            contexto.Add(registro);
            await contexto.SaveChangesAsync();
        }

        return [.. registros.Select(registro => registro.Id.ToString())];
    }

    private async Task<List<string>> ListarPendentesAsync()
    {
        await using var contexto = CriarContexto();
        return await contexto.Set<OutboxRegistro>()
            .Where(registro => registro.PublicadoEm == null)
            .OrderBy(registro => registro.CriadoEm)
            .Select(registro => registro.Id.ToString())
            .ToListAsync();
    }

    /// <summary>Faz o papel do processo que cai depois da confirmação do broker e antes do commit.</summary>
    private sealed class CommitQueFalha : DbTransactionInterceptor
    {
        public override ValueTask<InterceptionResult> TransactionCommittingAsync(
            System.Data.Common.DbTransaction transaction,
            TransactionEventData eventData,
            InterceptionResult result,
            CancellationToken cancellationToken = default) => throw new TimeoutException("banco caiu no commit");
    }
}
