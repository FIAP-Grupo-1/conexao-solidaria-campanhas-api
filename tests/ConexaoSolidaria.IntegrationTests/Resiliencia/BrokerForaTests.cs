using System.Diagnostics;
using System.Net;
using ConexaoSolidaria.Application.Campanhas.Eventos;
using ConexaoSolidaria.Infrastructure.Campanhas.Mensageria;
using ConexaoSolidaria.IntegrationTests.Infra;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;
using RabbitMQ.Client;
using Serilog.Events;

namespace ConexaoSolidaria.IntegrationTests.Resiliencia;

/// <summary>
/// Doação com o broker fora, sem fila, sem confirmar ou recusando. Cada teste sobe a própria API e deixa o broker como o
/// encontrou.
/// </summary>
public sealed class BrokerForaTests(AmbienteProprio ambiente) : IClassFixture<AmbienteProprio>, IAsyncLifetime
{
    // A espera entre tentativas de conexão chega a 30 s.
    private static readonly TimeSpan Limite = TimeSpan.FromSeconds(90);

    // 10 s da confirmação em andamento e 2 s do fechamento, com folga; o host desiste em 30 s.
    private static readonly TimeSpan LimiteDaParada = TimeSpan.FromSeconds(20);

    private readonly LogsColetados _logs = new();
    private readonly List<WebApplicationFactory<Program>> _apis = [];
    private NpgsqlDataSource _banco = null!;
    private string _doador = "";
    private Guid _campanha;

    public async Task InitializeAsync()
    {
        _banco = NpgsqlDataSource.Create(ambiente.ConnectionString);
        var cliente = await SubirApiAsync();

        // O teste anterior pode ter deixado um evento pendente ou uma repetição que ninguém leu.
        await EsperarOutboxVazioAsync();
        await using (var conexao = await ambiente.ConectarAoRabbitMqAsync())
        await using (var canal = await conexao.CreateChannelAsync())
        {
            await canal.QueuePurgeAsync(TopologiaDoacoes.Fila);
        }

        _campanha = await cliente.CriarCampanhaAsync(await cliente.ObterTokenDeGestorAsync());
        _doador = await cliente.ObterTokenDeDoadorAsync();
    }

    public async Task DisposeAsync()
    {
        foreach (var api in _apis)
            await api.DisposeAsync();

        await _banco.DisposeAsync();
    }

    [Fact]
    public async Task Post_QuandoBrokerCaiEVolta_DeveResponder202EEntregarTodasPelasDuasReplicas()
    {
        HttpClient[] clientes = [_apis[0].CreateClient(), await SubirApiAsync()];
        await ambiente.ExecutarNoRabbitMqAsync("stop_app");

        // Mais de um lote por réplica.
        var aceitas = new HashSet<Guid>();
        for (var numero = 0; numero < 120; numero++)
            aceitas.Add(await clientes[numero % 2].DoarComSucessoAsync(_doador, _campanha));

        using var ready = await clientes[0].GetAsync("/health/ready");
        ready.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await _banco.ContarAsync(BancoDeDoacoes.ContarPendentes)).ShouldBe(120);

        await ambiente.ExecutarNoRabbitMqAsync("start_app");

        await DevemChegarAsync(aceitas);
        await EsperarOutboxVazioAsync();
    }

    [Fact]
    public async Task Post_QuandoAFilaFoiApagada_DeveRecriarEEntregar()
    {
        await using (var conexao = await ambiente.ConectarAoRabbitMqAsync())
        await using (var canal = await conexao.CreateChannelAsync())
        {
            await canal.QueueDeleteAsync(TopologiaDoacoes.Fila);
        }

        var aceita = await _apis[0].CreateClient().DoarComSucessoAsync(_doador, _campanha);

        // Sem fila ligada, o broker devolve a mensagem, e o evento continua pendente até a topologia ser refeita.
        await EsperarLogAsync("Falha ao publicar no RabbitMQ");
        await EsperarOutboxVazioAsync();
        await DevemChegarAsync([aceita]);
    }

    [Fact]
    public async Task Post_QuandoOBrokerNaoConfirma_DeveDesistirNoLimitePararATempoEEntregarDepois()
    {
        // Alarme de memória: o broker aceita a conexão e deixa de ler o que chega.
        await ambiente.ExecutarNoRabbitMqAsync("set_vm_memory_high_watermark", "absolute", "1");
        var aceita = await _apis[0].CreateClient().DoarComSucessoAsync(_doador, _campanha);

        await EsperarLogAsync("Falha ao publicar no RabbitMQ");
        (await _banco.ContarAsync(BancoDeDoacoes.ContarPendentes)).ShouldBe(1);
        await EsperarLogAsync("Topologia do RabbitMQ declarada", vezes: 2);

        // De novo presa na confirmação.
        var relogio = Stopwatch.StartNew();
        await _apis[0].Services.GetRequiredService<IHost>().StopAsync();
        relogio.Elapsed.ShouldBeLessThan(LimiteDaParada);

        await ambiente.ExecutarNoRabbitMqAsync("set_vm_memory_high_watermark", "0.6");
        await SubirApiAsync();
        await EsperarOutboxVazioAsync();
        // Pode chegar repetida: as tentativas que o broker não confirmou também estavam a caminho.
        await DevemChegarAsync([aceita]);
    }

    [Fact]
    public async Task Post_QuandoOBrokerRecusaAPublicacao_DeveEsperarCadaVezMais()
    {
        // Pode declarar tudo, mas não publicar na exchange: a conexão dá certo e a publicação falha na hora. O broker fecha a
        // conexão ao mudar a permissão, por isso a primeira espera medida pode não ser a de 5 s.
        await ambiente.ExecutarNoRabbitMqAsync(
            "set_permissions", "teste", ".*", @"^(arrecadacao\..*|conexao-solidaria\.doacoes\.dlx)$", ".*");
        await _apis[0].CreateClient().DoarComSucessoAsync(_doador, _campanha);

        await EsperarLogAsync("Falha ao publicar no RabbitMQ", vezes: 2);
        var esperas = _logs.Eventos
            .Where(evento => evento.MessageTemplate.Text.StartsWith("Falha ao publicar no RabbitMQ", StringComparison.Ordinal))
            .Select(evento => (double)((ScalarValue)evento.Properties["EsperaSegundos"]).Value!)
            .ToList();
        esperas[1].ShouldBe(esperas[0] * 2);

        await ambiente.ExecutarNoRabbitMqAsync("set_permissions", "teste", ".*", ".*", ".*");
    }

    [Fact]
    public async Task Post_QuandoOOutboxFicaIndisponivel_DeveManterAConexaoEEntregarDepois()
    {
        await ExecutarNoBancoAsync("ALTER TABLE campanhas.outbox RENAME TO outbox_fora");
        await EsperarLogAsync("Falha do banco ao ler ou gravar o outbox");
        await ExecutarNoBancoAsync("ALTER TABLE campanhas.outbox_fora RENAME TO outbox");

        var aceita = await _apis[0].CreateClient().DoarComSucessoAsync(_doador, _campanha);

        await DevemChegarAsync([aceita]);
        _logs.Eventos.Count(evento => evento.MessageTemplate.Text == "Topologia do RabbitMQ declarada").ShouldBe(1);
    }

    private async Task ExecutarNoBancoAsync(string sql)
    {
        await using var comando = _banco.CreateCommand(sql);
        await comando.ExecuteNonQueryAsync();
    }

    private async Task<HttpClient> SubirApiAsync()
    {
        var api = ambiente.CriarApi(_logs);
        _apis.Add(api);
        var cliente = api.CreateClient();
        await EsperarLogAsync("Migrations aplicadas", _apis.Count);
        await EsperarLogAsync("Topologia do RabbitMQ declarada");
        return cliente;
    }

    private Task EsperarLogAsync(string inicio, int vezes = 1) =>
        Esperar.AteAsync(
            () => Task.FromResult(_logs.Eventos.Count(evento =>
                evento.MessageTemplate.Text.StartsWith(inicio, StringComparison.Ordinal)) >= vezes),
            Limite);

    private Task EsperarOutboxVazioAsync() =>
        Esperar.AteAsync(async () => await _banco.ContarAsync(BancoDeDoacoes.ContarPendentes) == 0, Limite);

    // Conjunto, não contagem: a entrega é "pelo menos uma vez".
    private async Task DevemChegarAsync(HashSet<Guid> aceitas)
    {
        await using var conexao = await ambiente.ConectarAoRabbitMqAsync();
        await using var canal = await conexao.CreateChannelAsync();
        var recebidas = new HashSet<Guid>();
        while (recebidas.Count < aceitas.Count)
            recebidas.Add(DoacaoRecebidaSerializer.Desserializar((await canal.ReceberDoacaoAsync(Limite)).Body.Span).DoacaoId);

        recebidas.ShouldBe(aceitas, ignoreOrder: true);
    }
}
