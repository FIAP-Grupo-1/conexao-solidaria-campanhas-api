using System.Net;
using System.Text.Json.Nodes;
using ConexaoSolidaria.IntegrationTests.Infra;
using Microsoft.IdentityModel.JsonWebTokens;

namespace ConexaoSolidaria.IntegrationTests.Identidade;

[Collection(ApiCollection.Nome)]
public sealed class LoginTests(ApiFixture api)
{
    [Fact]
    public async Task Post_QuandoCredenciaisCertas_DeveDevolverTokenSemDadosPessoais()
    {
        var email = ClienteDeIdentidade.NovoEmail();
        using var cadastro = await api.Cliente.CadastrarAsync(email);
        using var cadastrado = await cadastro.LerJsonAsync();

        using var resposta = await api.Cliente.EntrarAsync(email.ToUpperInvariant(), ClienteDeIdentidade.Senha);

        resposta.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var corpo = await resposta.LerJsonAsync();
        corpo.RootElement.EnumerateObject().Select(campo => campo.Name)
            .ShouldBe(["accessToken", "tokenType", "expiresIn"]);
        corpo.RootElement.GetProperty("tokenType").GetString().ShouldBe("Bearer");
        corpo.RootElement.GetProperty("expiresIn").GetInt32().ShouldBe(3600);
        var token = new JsonWebToken(corpo.RootElement.GetProperty("accessToken").GetString());
        token.Claims.Select(claim => claim.Type)
            .ShouldBe(["sub", "role", "jti", "iat", "nbf", "exp", "iss", "aud"], ignoreOrder: true);
        token.Subject.ShouldBe(cadastrado.RootElement.GetProperty("id").GetString());
        token.GetClaim("role").Value.ShouldBe("Doador");
    }

    [Fact]
    public async Task Post_QuandoCredencialRecusada_DeveResponderOMesmo401EmTodosOsCasos()
    {
        var email = ClienteDeIdentidade.NovoEmail();
        using var cadastro = await api.Cliente.CadastrarAsync(email);
        cadastro.StatusCode.ShouldBe(HttpStatusCode.Created);

        string[] corpos =
        [
            await RecusarAsync(email, "senha errada"),
            await RecusarAsync(email, new string('a', 73)),
            await RecusarAsync(ClienteDeIdentidade.NovoEmail(), ClienteDeIdentidade.Senha),
            await RecusarAsync("malformado", ClienteDeIdentidade.Senha),
        ];

        corpos.Distinct().Count().ShouldBe(1);
        var problema = JsonNode.Parse(corpos[0])!;
        problema["title"]!.GetValue<string>().ShouldBe("Não autenticado");
        problema["detail"]!.GetValue<string>().ShouldBe("E-mail ou senha inválidos.");
    }

    // O BCrypt ignora o que passa de 72 bytes: sem a regra, a senha de 73 entraria.
    [Fact]
    public async Task Post_QuandoSenhaPertoDoLimiteDoBCrypt_DeveAceitar72ERecusar73()
    {
        var email = ClienteDeIdentidade.NovoEmail();
        var senha = new string('a', 72);
        using var cadastro = await api.Cliente.CadastrarAsync(email, senha);
        using var cadastroLongo = await api.Cliente.CadastrarAsync(ClienteDeIdentidade.NovoEmail(), senha + "a");

        using var login = await api.Cliente.EntrarAsync(email, senha);
        using var loginLongo = await api.Cliente.EntrarAsync(email, senha + "a");

        cadastro.StatusCode.ShouldBe(HttpStatusCode.Created);
        cadastroLongo.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        login.StatusCode.ShouldBe(HttpStatusCode.OK);
        loginLongo.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    // Tira do corpo só o que muda a cada requisição.
    private async Task<string> RecusarAsync(string email, string senha)
    {
        using var resposta = await api.Cliente.EntrarAsync(email, senha);
        resposta.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        var corpo = JsonNode.Parse(await resposta.Content.ReadAsStringAsync())!.AsObject();
        corpo.Remove("correlationId").ShouldBeTrue();
        corpo.Remove("traceId");
        return corpo.ToJsonString();
    }
}
