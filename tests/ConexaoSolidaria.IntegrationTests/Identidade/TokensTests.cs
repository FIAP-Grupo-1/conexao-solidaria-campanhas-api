using System.Net;
using System.Net.Http.Headers;
using System.Text;
using ConexaoSolidaria.IntegrationTests.Infra;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace ConexaoSolidaria.IntegrationTests.Identidade;

public sealed class TokensTests(ApiSemDependencias api) : IClassFixture<ApiSemDependencias>
{
    private static readonly DateTime Agora = DateTime.UtcNow;

    // Cada caso muda uma coisa só em relação ao token válido.
    private static readonly Dictionary<string, Action<SecurityTokenDescriptor>> Alteracoes = new()
    {
        ["expirado"] = token => token.Expires = Agora.AddHours(-1),
        ["expirado há 2 minutos"] = token => token.Expires = Agora.AddMinutes(-2),
        ["ainda não vale"] = token => token.NotBefore = Agora.AddMinutes(30),
        ["outra chave"] = token => token.SigningCredentials = Assinar(new string('x', 64), SecurityAlgorithms.HmacSha256),
        ["outro emissor"] = token => token.Issuer = "outro-emissor",
        ["outra audiência"] = token => token.Audience = "outra-audiencia",
        ["outro algoritmo"] = token =>
            token.SigningCredentials = Assinar(ConfiguracaoDeTeste.JwtKey, SecurityAlgorithms.HmacSha384),
        ["sem assinatura"] = token => token.SigningCredentials = null,
    };

    public static TheoryData<string> Casos => [.. Alteracoes.Keys];

    [Fact]
    public async Task Get_QuandoTokenValido_DeveResponder200()
    {
        using var resposta = await ChamarAsync(MontarValido());

        resposta.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Theory]
    [MemberData(nameof(Casos))]
    public async Task Get_QuandoTokenInvalido_DeveResponder401(string caso)
    {
        var token = MontarValido();
        Alteracoes[caso](token);

        using var resposta = await ChamarAsync(token);

        resposta.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        // Inteiro: o motivo da recusa não aparece.
        resposta.Headers.WwwAuthenticate.ToString().ShouldBe("Bearer");
    }

    private static SecurityTokenDescriptor MontarValido() => new()
    {
        Issuer = "conexao-solidaria",
        Audience = "conexao-solidaria-api",
        IssuedAt = Agora.AddHours(-2),
        NotBefore = Agora.AddHours(-2),
        Expires = Agora.AddHours(1),
        Claims = new Dictionary<string, object> { ["sub"] = Guid.NewGuid().ToString(), ["role"] = "GestorONG" },
        SigningCredentials = Assinar(ConfiguracaoDeTeste.JwtKey, SecurityAlgorithms.HmacSha256),
    };

    private static SigningCredentials Assinar(string chave, string algoritmo) =>
        new(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(chave)), algoritmo);

    private async Task<HttpResponseMessage> ChamarAsync(SecurityTokenDescriptor token)
    {
        using var requisicao = new HttpRequestMessage(HttpMethod.Get, RotasProtegidas.Gestor);
        requisicao.Headers.Authorization =
            new AuthenticationHeaderValue("Bearer", new JsonWebTokenHandler().CreateToken(token));
        return await api.Cliente.SendAsync(requisicao);
    }
}
