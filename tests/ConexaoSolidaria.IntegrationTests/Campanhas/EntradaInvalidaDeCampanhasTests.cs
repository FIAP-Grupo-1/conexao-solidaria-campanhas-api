using System.Net;
using System.Text.Json;
using ConexaoSolidaria.IntegrationTests.Infra;

namespace ConexaoSolidaria.IntegrationTests.Campanhas;

/// <summary>Esta API não tem banco: uma entrada inválida que passasse da validação viraria 500.</summary>
public sealed class EntradaInvalidaDeCampanhasTests(ApiSemDependencias api) : IClassFixture<ApiSemDependencias>
{
    private const string Ilegivel = "A requisição não pôde ser lida. Verifique o formato dos dados enviados.";
    private const string Titulo = "O título deve ter de 3 a 150 caracteres, sem caracteres de controle.";
    private const string Status = "O status deve ser Ativa, Concluida ou Cancelada.";

    private const string Fuso =
        "Informe as datas com hora e fuso, como 2027-01-31T23:59:59-03:00 ou 2027-02-01T02:59:59Z.";

    private const string Descricao =
        "A descrição deve ter de 1 a 2000 caracteres e, entre os de controle, só aceita quebra de linha e tabulação.";

    private const string Meta =
        "A meta financeira deve ser maior que zero, com até 2 casas decimais, e no máximo 9999999999999999.99.";

    private static readonly string Token = TokensDeTeste.DeGestor();

    /// <summary>Campo, valor como vai no JSON e detalhe esperado.</summary>
    public static TheoryData<string, string, string> CamposInvalidos => new()
    {
        { "titulo", "\"ab\"", Titulo },
        { "titulo", "\"abc\\ndef\"", Titulo },
        { "titulo", "\"abc\\u0000def\"", Titulo },
        { "titulo", "123", Ilegivel },
        { "titulo", "\"abc\\ud800\"", Ilegivel },
        { "descricao", "\"  \"", Descricao },
        { "descricao", "\"abc\\u0000def\"", Descricao },
        { "descricao", "\"abc\\ud800\"", Ilegivel },
        { "dataInicio", "\"2100-01-01T00:00:01Z\"", "A data de término não pode ser anterior à data de início." },
        { "dataFim", "\"2026-01-02T00:00:00Z\"", "A data de término não pode estar no passado." },
        { "dataInicio", "\"2027-01-31T23:59:59\"", Fuso },
        { "dataFim", "\"2027-01-31T23:59:59\"", Fuso },
        { "dataFim", "\"2027-01-31\"", Fuso },
        { "dataFim", "\"\"", Fuso },
        { "dataFim", "1801440000", Fuso },
        { "dataFim", "\"2027-02-30T10:00:00Z\"", Fuso },
        { "dataFim", "\"2027-01-31T10:00:00-03\"", Fuso },
        { "dataFim", "\"2027-01-31T10:00:00+99:00\"", Fuso },
        { "dataFim", "\"2027-01-31t10:00:00z\"", Fuso },
        { "dataFim", "\"2027-01-31T24:00:00Z\"", Fuso },
        { "dataInicio", "\"0001-01-01T00:00:00+14:00\"", Fuso },
        { "dataFim", "\"9999-12-31T23:59:59-03:00\"", Fuso },
        { "metaFinanceira", "0", Meta },
        { "metaFinanceira", "-1", Meta },
        { "metaFinanceira", "10.555", Meta },
        { "metaFinanceira", "1e-40", Meta },
        { "metaFinanceira", "10000000000000000", Meta },
        { "metaFinanceira", "1e30", Ilegivel },
        { "metaFinanceira", "\"abc\"", Ilegivel },
        { "metaFinanceira", "\"NaN\"", Ilegivel },
        { "status", "0", Status },
        { "status", "99", Status },
        { "status", "\"1\"", Status },
        { "status", "\"ativa\"", Status },
        { "status", "\" Ativa\"", Status },
        { "status", "\"Concluida,Cancelada\"", Status },
        { "status", "true", Status },
        { "status", "{}", Status },
    };

    [Theory]
    [MemberData(nameof(CamposInvalidos))]
    public Task Post_QuandoCampoInvalido_DeveResponder400(string campo, string valor, string detalhe)
    {
        // Montado como texto: valores como \ud800 e 1e-40 precisam chegar exatamente assim.
        var campos = ClienteDeCampanhas.CorpoValido()
            .Select(item => $"\"{item.Key}\":{(item.Key == campo ? valor : item.Value!.ToJsonString())}");

        return DeveResponder400Async(
            HttpMethod.Post, ClienteDeCampanhas.Rota, detalhe, $"{{{string.Join(',', campos)}}}");
    }

    [Theory]
    [InlineData("titulo", "O campo titulo é obrigatório.")]
    [InlineData("descricao", "O campo descricao é obrigatório.")]
    [InlineData("dataInicio", "O campo dataInicio é obrigatório.")]
    [InlineData("dataFim", "O campo dataFim é obrigatório.")]
    [InlineData("metaFinanceira", "O campo metaFinanceira é obrigatório.")]
    [InlineData("status", "O campo status é obrigatório.")]
    public async Task Post_QuandoCampoAusenteOuNulo_DeveResponder400(string campo, string detalhe)
    {
        var corpo = ClienteDeCampanhas.CorpoValido();

        corpo[campo] = null;
        await DeveResponder400Async(HttpMethod.Post, ClienteDeCampanhas.Rota, detalhe, corpo.ToJsonString());

        corpo.Remove(campo);
        await DeveResponder400Async(HttpMethod.Post, ClienteDeCampanhas.Rota, detalhe, corpo.ToJsonString());
    }

    [Theory]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("{")]
    [InlineData("[]")]
    public async Task PostEPut_QuandoCorpoIlegivel_DevemResponder400(string corpo)
    {
        await DeveResponder400Async(HttpMethod.Post, ClienteDeCampanhas.Rota, Ilegivel, corpo);
        await DeveResponder400Async(HttpMethod.Put, $"{ClienteDeCampanhas.Rota}/{Guid.NewGuid()}", Ilegivel, corpo);
    }

    [Theory]
    [InlineData("pagina=0", false)]
    [InlineData("pagina=-1", false)]
    [InlineData("pagina=1000001", false)]
    [InlineData("tamanhoPagina=0", false)]
    [InlineData("tamanhoPagina=101", false)]
    [InlineData("pagina=", true)]
    [InlineData("pagina=abc", true)]
    [InlineData("pagina=1.5", true)]
    [InlineData("pagina=1&pagina=2", true)]
    [InlineData("pagina=99999999999", true)]
    public async Task Listas_QuandoPaginacaoForaDaRegra_DevemResponder400(string consulta, bool ilegivel)
    {
        var detalhe = ilegivel ? Ilegivel : "A pagina deve ser de 1 a 1000000 e o tamanhoPagina, de 1 a 100.";

        await DeveResponder400Async(HttpMethod.Get, $"{ClienteDeCampanhas.Rota}?{consulta}", detalhe);
        await DeveResponder400Async(HttpMethod.Get, $"{ClienteDeCampanhas.RotaDoPainel}?{consulta}", detalhe);
    }

    private async Task DeveResponder400Async(HttpMethod metodo, string rota, string detalhe, string? corpo = null)
    {
        using var resposta = await api.Cliente.ChamarAsync(metodo, rota, Token, corpo);

        var texto = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.ShouldBe(HttpStatusCode.BadRequest, texto);
        resposta.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
        using var problema = JsonDocument.Parse(texto);
        problema.RootElement.GetProperty("title").GetString().ShouldBe("Requisição inválida");
        problema.RootElement.GetProperty("detail").GetString().ShouldBe(detalhe);
        problema.RootElement.GetProperty("correlationId").GetString().ShouldNotBeNullOrEmpty();
    }
}
