using System.Net;
using System.Text.Json;
using ConexaoSolidaria.IntegrationTests.Infra;
using Serilog.Events;

namespace ConexaoSolidaria.IntegrationTests.Observabilidade;

[Collection(ApiCollection.Nome)]
public sealed class CorrelationIdTests(ApiFixture api) : IAsyncLifetime
{
    private const string Cabecalho = "X-Correlation-Id";

    public Task InitializeAsync() => api.LimparAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Theory]
    [InlineData("/health/live", HttpStatusCode.OK)]
    [InlineData("/nada", HttpStatusCode.NotFound)]
    [InlineData(RotasDeErro.Rota, HttpStatusCode.InternalServerError)]
    public async Task Get_QuandoIdValidoEnviado_DeveDevolverNoCabecalhoERegistrarUmLog(string rota, HttpStatusCode status)
    {
        var id = NovoId();

        using var resposta = await EnviarAsync(rota, id);

        resposta.StatusCode.ShouldBe(status);
        resposta.Headers.GetValues(Cabecalho).ShouldBe([id]);
        var log = await ObterLogDaRequisicaoAsync(id);
        ((ScalarValue)log.Properties["StatusCode"]).Value.ShouldBe((int)status);
    }

    [Theory]
    [InlineData("/nada", 404, "Recurso não encontrado")]
    [InlineData(RotasDeErro.Rota, 500, "Erro interno")]
    public async Task Get_QuandoFalha_DeveResponderProblemDetailsComMesmoId(string rota, int status, string titulo)
    {
        var id = NovoId();

        using var resposta = await EnviarAsync(rota, id);

        resposta.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
        using var problema = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        problema.RootElement.GetProperty("status").GetInt32().ShouldBe(status);
        problema.RootElement.GetProperty("title").GetString().ShouldBe(titulo);
        problema.RootElement.GetProperty("correlationId").GetString().ShouldBe(id);
    }

    [Fact]
    public async Task Get_QuandoErroInesperado_NaoDeveVazarMensagemInternaMasDeveRegistrarErro()
    {
        var id = NovoId();

        using var resposta = await EnviarAsync(RotasDeErro.Rota, id);

        var corpo = await resposta.Content.ReadAsStringAsync();
        corpo.ShouldNotContain(RotasDeErro.MensagemInterna);
        corpo.ShouldContain("Ocorreu um erro inesperado ao processar a requisição.");
        api.Logs.DaRequisicao(id).ShouldContain(evento =>
            evento.Level == LogEventLevel.Error
            && evento.MessageTemplate.Text == "Erro não tratado em {Metodo} {Caminho}"
            && evento.Exception is InvalidOperationException);
    }

    [Fact]
    public async Task Get_QuandoIdInvalidoEnviado_DeveGerarNovoGuid()
    {
        using var resposta = await EnviarAsync("/health/live", "id com espaco");

        Guid.TryParse(resposta.Headers.GetValues(Cabecalho).Single(), out _).ShouldBeTrue();
    }

    [Fact]
    public async Task Get_QuandoHaQueryString_NaoDeveRegistrarNoLog()
    {
        var id = NovoId();

        using var resposta = await EnviarAsync("/health/live?token=valor-sigiloso", id);

        await ObterLogDaRequisicaoAsync(id);
        api.Logs.DaRequisicao(id)
            .SelectMany(evento => evento.Properties.Values.Select(valor => valor.ToString()).Append(evento.RenderMessage()))
            .ShouldAllBe(texto => !texto.Contains("valor-sigiloso"));
    }

    private static string NovoId() => $"teste-{Guid.NewGuid():N}";

    private async Task<HttpResponseMessage> EnviarAsync(string rota, string id)
    {
        using var requisicao = new HttpRequestMessage(HttpMethod.Get, rota);
        requisicao.Headers.Add(Cabecalho, id);
        return await api.Cliente.SendAsync(requisicao);
    }

    // O log sai depois da resposta; Single garante que há exatamente um por requisição.
    private async Task<LogEvent> ObterLogDaRequisicaoAsync(string id)
    {
        await Esperar.AteAsync(() => Task.FromResult(LogsHttp(id).Any()), TimeSpan.FromSeconds(5));
        return LogsHttp(id).Single();
    }

    private IEnumerable<LogEvent> LogsHttp(string id) =>
        api.Logs.DaRequisicao(id).Where(evento => evento.MessageTemplate.Text.StartsWith("HTTP ", StringComparison.Ordinal));
}
