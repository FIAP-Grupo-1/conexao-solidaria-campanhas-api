using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using ConexaoSolidaria.Application.Campanhas.Eventos;
using ConexaoSolidaria.Domain.Campanhas;
using ConexaoSolidaria.Infrastructure.Campanhas.Persistencia;
using ConexaoSolidaria.Infrastructure.Compartilhado.Persistencia;
using ConexaoSolidaria.IntegrationTests.Infra;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.IdentityModel.JsonWebTokens;
using Npgsql;
using RabbitMQ.Client;

namespace ConexaoSolidaria.IntegrationTests.Campanhas;

[Collection(ApiCollection.Nome)]
public sealed class DoacoesTests(ApiFixture api) : IAsyncLifetime
{
    private static readonly TimeSpan Limite = TimeSpan.FromSeconds(30);

    private readonly NpgsqlDataSource _banco = NpgsqlDataSource.Create(api.ConnectionString);
    private string _gestor = "";
    private string _doador = "";

    /// <summary>Campos trocados no corpo válido da campanha e motivo da recusa.</summary>
    public static TheoryData<string, string> CampanhasQueNaoRecebem => new()
    {
        { """{"status":"Concluida"}""", "A campanha não está ativa e não recebe doações." },
        { """{"status":"Cancelada"}""", "A campanha não está ativa e não recebe doações." },
        { """{"dataInicio":"2099-01-01T00:00:00Z"}""", "A campanha ainda não começou e não recebe doações." },
    };

    public async Task InitializeAsync()
    {
        await api.LimparAsync();
        _gestor = await api.Cliente.ObterTokenDeGestorAsync();
        _doador = await api.Cliente.ObterTokenDeDoadorAsync();
    }

    public Task DisposeAsync() => _banco.DisposeAsync().AsTask();

    [Fact]
    public async Task Post_QuandoValida_DeveResponder202EPublicarAMensagemDoContrato()
    {
        var campanha = await api.Cliente.CriarCampanhaAsync(_gestor);
        var doadorId = new JsonWebToken(_doador).Subject;
        using var requisicao = new HttpRequestMessage(HttpMethod.Post, ClienteDeDoacoes.Rota);
        requisicao.Headers.Authorization = new("Bearer", _doador);
        requisicao.Headers.Add("X-Correlation-Id", "doacao-de-teste");
        // O doador do corpo não é o do token: tem de ser ignorado.
        requisicao.Content = new StringContent(
            $$"""{"idCampanha":"{{campanha}}","valorDoacao":10.5,"doadorId":"{{Guid.NewGuid()}}"}""",
            Encoding.UTF8,
            "application/json");

        using var resposta = await api.Cliente.SendAsync(requisicao);

        resposta.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        resposta.Headers.Location.ShouldBeNull();
        using var corpo = await resposta.LerJsonAsync();
        corpo.RootElement.EnumerateObject().Select(campo => campo.Name)
            .ShouldBe(["id", "idCampanha", "valorDoacao", "recebidaEm"]);
        var id = corpo.RootElement.GetProperty("id").GetGuid();
        var recebidaEm = corpo.RootElement.GetProperty("recebidaEm").GetDateTimeOffset();
        corpo.RootElement.GetProperty("idCampanha").GetGuid().ShouldBe(campanha);
        corpo.RootElement.GetProperty("valorDoacao").GetRawText().ShouldBe("10.50");

        var mensagem = await ReceberAsync();
        var horario = recebidaEm.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);
        var eventId = Guid.Parse(mensagem.BasicProperties.MessageId!);
        Encoding.UTF8.GetString(mensagem.Body.Span).ShouldBe(
            $$"""{"eventId":"{{eventId}}","doacaoId":"{{id}}","campanhaId":"{{campanha}}","""
            + $$""" "doadorId":"{{doadorId}}","valor":10.50,"ocorridoEm":"{{horario}}"}""".TrimStart());
        mensagem.Exchange.ShouldBe("conexao-solidaria.doacoes");
        mensagem.RoutingKey.ShouldBe("doacao.recebida");
        mensagem.BasicProperties.Type.ShouldBe("DoacaoRecebidaEvent");
        mensagem.BasicProperties.ContentType.ShouldBe("application/json");
        mensagem.BasicProperties.DeliveryMode.ShouldBe(DeliveryModes.Persistent);
        mensagem.BasicProperties.CorrelationId.ShouldBe("doacao-de-teste");
        mensagem.BasicProperties.Headers!["x-schema-version"].ShouldBe(1);

        (await _banco.ContarAsync(
            $"""
            SELECT count(*) FROM campanhas.doacoes WHERE id = '{id}' AND campanha_id = '{campanha}'
                AND doador_id = '{doadorId}' AND valor = 10.50 AND recebida_em = '{recebidaEm:O}'
            """)).ShouldBe(1);
        await EsperarOutboxVazioAsync();
        // Publicada, a linha fica na tabela. A espera acima só conta as pendentes e não veria a falta dela.
        (await _banco.ContarAsync(BancoDeDoacoes.ContarOutbox)).ShouldBe(1);
    }

    [Fact]
    public async Task Post_QuandoSemTokenOuDeGestor_DeveRecusarSemGravar()
    {
        var campanha = await api.Cliente.CriarCampanhaAsync(_gestor);

        using var semToken = await api.Cliente.DoarAsync(token: null, campanha);
        using var deGestor = await api.Cliente.DoarAsync(_gestor, campanha);

        semToken.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        deGestor.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        await NadaDeveTerSidoGravadoAsync();
    }

    [Theory]
    [MemberData(nameof(CampanhasQueNaoRecebem))]
    public async Task Post_QuandoCampanhaNaoRecebe_DeveResponder422SemGravar(string campos, string detalhe)
    {
        var corpo = ClienteDeCampanhas.CorpoValido();
        using (var trocas = JsonDocument.Parse(campos))
        {
            foreach (var campo in trocas.RootElement.EnumerateObject())
                corpo[campo.Name] = campo.Value.GetString();
        }

        var campanha = await api.Cliente.CriarCampanhaAsync(_gestor, corpo);

        await DeveRecusarSemGravarAsync(campanha, HttpStatusCode.UnprocessableEntity, detalhe);
    }

    [Fact]
    public async Task Post_QuandoCampanhaVencida_DeveResponder422SemGravar() =>
        await DeveRecusarSemGravarAsync(
            await _banco.InserirCampanhaVencidaAsync(),
            HttpStatusCode.UnprocessableEntity,
            "O prazo para doar a esta campanha já terminou.");

    [Theory]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    [InlineData("c2a7f6de-91b4-4a3b-bb1e-1d2f3a4b5c33")]
    public Task Post_QuandoCampanhaNaoExiste_DeveResponder404SemGravar(string campanha) =>
        DeveRecusarSemGravarAsync(Guid.Parse(campanha), HttpStatusCode.NotFound, "Campanha não encontrada.");

    // A meta do corpo válido é 1000: a maior doação também prova que passar da meta não recusa.
    [Theory]
    [InlineData("0.01", "0.01")]
    [InlineData("999999999.99", "999999999.99")]
    [InlineData("150.000", "150.00")]
    [InlineData("\"10\"", "10.00")]
    public async Task Post_QuandoValorAceito_DeveGravarComDuasCasas(string enviado, string esperado)
    {
        var campanha = await api.Cliente.CriarCampanhaAsync(_gestor);

        using var resposta = await api.Cliente.DoarAsync(_doador, campanha, enviado);

        resposta.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        using var corpo = await resposta.LerJsonAsync();
        corpo.RootElement.GetProperty("valorDoacao").GetRawText().ShouldBe(esperado);
        (await _banco.ContarAsync($"SELECT count(*) FROM campanhas.doacoes WHERE valor = {esperado}")).ShouldBe(1);
    }

    [Fact]
    public async Task Post_QuandoAceita_SoDeveMudarOTotalDepoisDoWorker()
    {
        var campanha = await api.Cliente.CriarCampanhaAsync(_gestor);
        await api.Cliente.DoarComSucessoAsync(_doador, campanha);
        await api.Cliente.DoarComSucessoAsync(_doador, campanha);

        // Com as duas já na fila, a API não tem mais nada a fazer por elas.
        var eventos = new[] { await LerEventoAsync(), await LerEventoAsync() };
        await EsperarOutboxVazioAsync();
        (await _banco.ContarAsync(BancoDeDoacoes.ContarArrecadacao)).ShouldBe(0);
        (await LerTotalDoPainelAsync()).ShouldBe(0m);

        foreach (var evento in eventos)
            await _banco.RegistrarDoacaoAsync(evento.DoacaoId, evento.CampanhaId, evento.Valor);

        (await LerTotalDoPainelAsync()).ShouldBe(300m);
    }

    // Edição primeiro: a doação espera e enxerga o cancelamento.
    [Fact]
    public async Task Post_QuandoCampanhaEstaSendoCancelada_DeveEsperarEResponder422()
    {
        var campanha = await api.Cliente.CriarCampanhaAsync(_gestor);
        await using var conexao = await _banco.OpenConnectionAsync();
        await using var edicao = await conexao.BeginTransactionAsync();
        await using var cancelar = new NpgsqlCommand(
            $"UPDATE campanhas.campanhas SET status = 'Cancelada' WHERE id = '{campanha}'", conexao, edicao);
        await cancelar.ExecuteNonQueryAsync();

        var doacao = api.Cliente.DoarAsync(_doador, campanha);
        (await _banco.FicouPresaAsync(doacao)).ShouldBeTrue();
        await edicao.CommitAsync();

        using var resposta = await doacao;
        resposta.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        await NadaDeveTerSidoGravadoAsync();
    }

    // Doação primeiro: outra doação passa, o cancelamento espera, e as duas doações valem.
    [Fact]
    public async Task GravarAsync_QuandoHaDoacaoEmAndamento_DeveSegurarSoAEdicao()
    {
        var campanha = await api.Cliente.CriarCampanhaAsync(_gestor);
        Task<HttpResponseMessage>? cancelamento = null;
        var ficouPresa = false;
        await using var contexto = CriarContexto(new AntesDeGravar(async () =>
        {
            await api.Cliente.DoarComSucessoAsync(_doador, campanha).WaitAsync(Limite);
            cancelamento = api.Cliente.ChamarAsync(
                HttpMethod.Put,
                $"{ClienteDeCampanhas.Rota}/{campanha}",
                _gestor,
                ClienteDeCampanhas.CorpoValido(status: "Cancelada").ToJsonString());
            ficouPresa = await _banco.FicouPresaAsync(cancelamento);
        }));

        await GravarAsync(contexto, campanha, "corrida");

        using var resposta = await cancelamento!;
        ficouPresa.ShouldBeTrue();
        resposta.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await _banco.ContarAsync(BancoDeDoacoes.ContarDoacoes)).ShouldBe(2);
        // Cancelada depois de aceitar: os dois eventos saem assim mesmo.
        await ReceberAsync();
        await ReceberAsync();
    }

    // Doações seguidas, cada uma entrando antes de a anterior terminar, não podem adiar a edição.
    [Fact]
    public async Task Put_QuandoHaDoacoesContinuas_DeveCancelarSemEsperarQueElasParem()
    {
        const int simultaneas = 20;
        // Com a fila, a edição leva milissegundos; sem ela, espera as doações pararem. A folga é para máquina lenta.
        var prazo = TimeSpan.FromSeconds(5);
        var campanha = await api.Cliente.CriarCampanhaAsync(_gestor);
        using var fim = new CancellationTokenSource();
        var doadores = Enumerable.Range(0, simultaneas).Select(_ => DoarAteRecusarAsync(campanha, fim.Token)).ToArray();
        long aceitasNoCancelamento;
        try
        {
            await Esperar.AteAsync(
                async () => await _banco.ContarAsync(BancoDeDoacoes.ContarDoacoes) >= 5 * simultaneas, Limite);

            using var resposta = await api.Cliente.ChamarAsync(
                HttpMethod.Put,
                $"{ClienteDeCampanhas.Rota}/{campanha}",
                _gestor,
                ClienteDeCampanhas.CorpoValido(status: "Cancelada").ToJsonString()).WaitAsync(prazo);

            resposta.StatusCode.ShouldBe(HttpStatusCode.OK);
            aceitasNoCancelamento = await _banco.ContarAsync(BancoDeDoacoes.ContarDoacoes);
            // Cada doador só para quando é recusado.
            (await Task.WhenAll(doadores).WaitAsync(Limite))
                .ShouldAllBe(status => status == HttpStatusCode.UnprocessableEntity);
        }
        finally
        {
            await fim.CancelAsync();
            await Task.WhenAll(doadores);
        }

        (await _banco.ContarAsync(BancoDeDoacoes.ContarDoacoes)).ShouldBe(aceitasNoCancelamento);
    }

    [Fact]
    public async Task GravarAsync_QuandoOOutboxFalha_NaoDeveGravarADoacao()
    {
        var campanha = await api.Cliente.CriarCampanhaAsync(_gestor);
        await using var contexto = CriarContexto();

        // 65 caracteres não cabem em correlation_id: o insert do outbox falha depois do insert da doação.
        await Should.ThrowAsync<DbUpdateException>(() => GravarAsync(contexto, campanha, new string('x', 65)));

        await NadaDeveTerSidoGravadoAsync();
    }

    [Fact]
    public async Task Post_QuandoAceita_DeveRegistrarSoOsIds()
    {
        const string valor = "87654.32";
        var campanha = await api.Cliente.CriarCampanhaAsync(_gestor);

        using var resposta = await api.Cliente.DoarAsync(_doador, campanha, valor);
        using var corpo = await resposta.LerJsonAsync();
        var id = corpo.RootElement.GetProperty("id").GetGuid();
        var eventId = (await ReceberAsync()).BasicProperties.MessageId;
        await EsperarOutboxVazioAsync();

        var correlationId = resposta.Headers.GetValues("X-Correlation-Id").Single();
        api.Logs.DaRequisicao(correlationId)
            .Select(evento => $"{evento.Level} {evento.RenderMessage(CultureInfo.InvariantCulture)}")
            .Where(linha => !linha.Contains("HTTP ", StringComparison.Ordinal))
            .ShouldBe(
                [
                    $"Information Doação aceita: {id}, campanha {campanha}, doador {new JsonWebToken(_doador).Subject}",
                    $"Information Evento de doação publicado: {eventId}, correlação \"{correlationId}\"",
                ],
                ignoreOrder: true);
        api.Logs.Eventos
            .Where(evento => $"{evento.RenderMessage()} {string.Join(' ', evento.Properties)} {evento.Exception}"
                .Contains(valor, StringComparison.Ordinal))
            .ShouldBeEmpty();
    }

    private async Task<HttpStatusCode> DoarAteRecusarAsync(Guid campanha, CancellationToken fim)
    {
        HttpStatusCode status;
        do
        {
            using var resposta = await api.Cliente.DoarAsync(_doador, campanha);
            status = resposta.StatusCode;
        }
        while (status == HttpStatusCode.Accepted && !fim.IsCancellationRequested);

        return status;
    }

    private async Task DeveRecusarSemGravarAsync(Guid campanha, HttpStatusCode status, string detalhe)
    {
        using var resposta = await api.Cliente.DoarAsync(_doador, campanha);

        resposta.StatusCode.ShouldBe(status);
        using var problema = await resposta.LerJsonAsync();
        problema.RootElement.GetProperty("detail").GetString().ShouldBe(detalhe);
        await NadaDeveTerSidoGravadoAsync();
    }

    // Sem linha no outbox, nada chega ao broker: só o publicador fala com ele.
    private async Task NadaDeveTerSidoGravadoAsync()
    {
        (await _banco.ContarAsync(BancoDeDoacoes.ContarDoacoes)).ShouldBe(0);
        (await _banco.ContarAsync(BancoDeDoacoes.ContarOutbox)).ShouldBe(0);
    }

    private Task EsperarOutboxVazioAsync() =>
        Esperar.AteAsync(async () => await _banco.ContarAsync(BancoDeDoacoes.ContarPendentes) == 0, Limite);

    private async Task<BasicGetResult> ReceberAsync()
    {
        await using var conexao = await api.ConectarAoRabbitMqAsync();
        await using var canal = await conexao.CreateChannelAsync();
        return await canal.ReceberDoacaoAsync(Limite);
    }

    private async Task<DoacaoRecebidaEvent> LerEventoAsync() =>
        DoacaoRecebidaSerializer.Desserializar((await ReceberAsync()).Body.Span);

    private async Task<decimal> LerTotalDoPainelAsync()
    {
        using var painel = JsonDocument.Parse(await api.Cliente.GetStringAsync(ClienteDeCampanhas.RotaDoPainel));
        return painel.RootElement.GetProperty("itens").EnumerateArray().ShouldHaveSingleItem()
            .GetProperty("valorTotalArrecadado").GetDecimal();
    }

    private AppDbContext CriarContexto(params IInterceptor[] interceptadores)
    {
        var opcoes = new DbContextOptionsBuilder<AppDbContext>().AddInterceptors(interceptadores);
        AppDbContext.Configurar(opcoes, api.ConnectionString);
        return new(((DbContextOptionsBuilder<AppDbContext>)opcoes).Options);
    }

    private static Task<Doacao> GravarAsync(AppDbContext contexto, Guid campanha, string correlationId) =>
        new GravadorDeDoacoes(contexto).GravarAsync(
            campanha,
            lida => lida!.ReceberDoacao(Guid.NewGuid(), ValorDaDoacao.Criar(10m), TimeProvider.System.GetUtcNow()),
            correlationId,
            CancellationToken.None);

    /// <summary>Executa a ação com a campanha já bloqueada e a doação ainda não gravada.</summary>
    private sealed class AntesDeGravar(Func<Task> acao) : SaveChangesInterceptor
    {
        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            await acao();
            return result;
        }
    }
}
