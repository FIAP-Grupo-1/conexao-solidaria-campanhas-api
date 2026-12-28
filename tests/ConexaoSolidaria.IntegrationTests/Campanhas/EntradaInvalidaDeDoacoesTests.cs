using System.Net;
using System.Text.Json;
using ConexaoSolidaria.IntegrationTests.Infra;

namespace ConexaoSolidaria.IntegrationTests.Campanhas;

/// <summary>Esta API não tem banco: uma entrada inválida que passasse da validação viraria 500.</summary>
public sealed class EntradaInvalidaDeDoacoesTests(ApiSemDependencias api) : IClassFixture<ApiSemDependencias>
{
    private const string Ilegivel = "A requisição não pôde ser lida. Verifique o formato dos dados enviados.";
    private const string SemCampanha = "O campo idCampanha é obrigatório.";
    private const string SemValor = "O campo valorDoacao é obrigatório.";

    private const string Valor =
        "O valor da doação deve ser maior que zero, com até 2 casas decimais, e no máximo 999999999.99.";

    private const string Id = "\"idCampanha\":\"c2a7f6de-91b4-4a3b-bb1e-1d2f3a4b5c33\"";

    private static readonly string Token = TokensDeTeste.DeDoador();

    /// <summary>Corpo como texto, para valores como 1e-40 chegarem exatamente assim, e detalhe esperado.</summary>
    public static TheoryData<string, string> Corpos => new()
    {
        { "{}", SemCampanha },
        { """{"valorDoacao":10}""", SemCampanha },
        { """{"idCampanha":null,"valorDoacao":0}""", SemCampanha },
        { $"{{{Id}}}", SemValor },
        { $$"""{{{Id}},"valorDoacao":null}""", SemValor },
        { $$"""{{{Id}},"valorDoacao":0}""", Valor },
        { $$"""{{{Id}},"valorDoacao":-0.01}""", Valor },
        { $$"""{{{Id}},"valorDoacao":0.001}""", Valor },
        { $$"""{{{Id}},"valorDoacao":10.555}""", Valor },
        { $$"""{{{Id}},"valorDoacao":1e-40}""", Valor },
        { $$"""{{{Id}},"valorDoacao":1000000000}""", Valor },
        { $$"""{{{Id}},"valorDoacao":1e30}""", Ilegivel },
        { $$"""{{{Id}},"valorDoacao":"abc"}""", Ilegivel },
        { $$"""{{{Id}},"valorDoacao":"NaN"}""", Ilegivel },
        { """{"idCampanha":"abc","valorDoacao":10}""", Ilegivel },
        { """{"idCampanha":"","valorDoacao":10}""", Ilegivel },
        { "", Ilegivel },
        { "null", Ilegivel },
        { "{", Ilegivel },
        { "[]", Ilegivel },
    };

    [Theory]
    [MemberData(nameof(Corpos))]
    public async Task Post_QuandoCorpoInvalido_DeveResponder400(string corpo, string detalhe)
    {
        using var resposta = await api.Cliente.ChamarAsync(HttpMethod.Post, ClienteDeDoacoes.Rota, Token, corpo);

        var texto = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.ShouldBe(HttpStatusCode.BadRequest, texto);
        using var problema = JsonDocument.Parse(texto);
        problema.RootElement.GetProperty("title").GetString().ShouldBe("Requisição inválida");
        problema.RootElement.GetProperty("detail").GetString().ShouldBe(detalhe);
    }
}
