using System.Net;
using System.Net.Http.Headers;
using ConexaoSolidaria.IntegrationTests.Infra;

namespace ConexaoSolidaria.IntegrationTests.Identidade;

/// <summary>Usa tokens do login real, contra as políticas reais.</summary>
[Collection(ApiCollection.Nome)]
public sealed class AutorizacaoTests(ApiFixture api)
{
    [Theory]
    [InlineData(RotasProtegidas.Gestor)]
    [InlineData(RotasProtegidas.Doador)]
    public async Task Get_QuandoSemToken_DeveResponder401(string rota)
    {
        using var resposta = await ChamarAsync(rota, token: null);

        await DeveSerProblemaAsync(resposta, HttpStatusCode.Unauthorized, "Não autenticado");
        resposta.Headers.WwwAuthenticate.Single().Scheme.ShouldBe("Bearer");
    }

    [Fact]
    public async Task Get_QuandoTokenDeDoador_DeveAcessarSoARotaDeDoador()
    {
        var email = ClienteDeIdentidade.NovoEmail();
        using var cadastro = await api.Cliente.CadastrarAsync(email);
        var token = await api.Cliente.ObterTokenAsync(email, ClienteDeIdentidade.Senha);

        await DeveAcessarSoAsync(token, permitida: RotasProtegidas.Doador, negada: RotasProtegidas.Gestor);
    }

    [Fact]
    public async Task Get_QuandoTokenDoGestorInicial_DeveAcessarSoARotaDeGestor()
    {
        var token = await api.Cliente.ObterTokenAsync(
            ConfiguracaoDeTeste.GestorEmail, ConfiguracaoDeTeste.GestorPassword);

        await DeveAcessarSoAsync(token, permitida: RotasProtegidas.Gestor, negada: RotasProtegidas.Doador);
    }

    private async Task DeveAcessarSoAsync(string token, string permitida, string negada)
    {
        using var aceita = await ChamarAsync(permitida, token);
        using var recusada = await ChamarAsync(negada, token);

        aceita.StatusCode.ShouldBe(HttpStatusCode.OK);
        await DeveSerProblemaAsync(recusada, HttpStatusCode.Forbidden, "Acesso negado");
    }

    private static async Task DeveSerProblemaAsync(HttpResponseMessage resposta, HttpStatusCode status, string titulo)
    {
        resposta.StatusCode.ShouldBe(status);
        resposta.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
        using var problema = await resposta.LerJsonAsync();
        problema.RootElement.GetProperty("title").GetString().ShouldBe(titulo);
        problema.RootElement.GetProperty("correlationId").GetString().ShouldNotBeNullOrEmpty();
    }

    private async Task<HttpResponseMessage> ChamarAsync(string rota, string? token)
    {
        using var requisicao = new HttpRequestMessage(HttpMethod.Get, rota);
        if (token is not null)
            requisicao.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        return await api.Cliente.SendAsync(requisicao);
    }
}
