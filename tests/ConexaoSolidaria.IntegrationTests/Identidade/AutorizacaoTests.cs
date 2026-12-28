using System.Net;
using ConexaoSolidaria.IntegrationTests.Infra;

namespace ConexaoSolidaria.IntegrationTests.Identidade;

/// <summary>Usa tokens do login real, contra as políticas reais.</summary>
[Collection(ApiCollection.Nome)]
public sealed class AutorizacaoTests(ApiFixture api)
{
    [Fact]
    public async Task Rotas_QuandoSemToken_DevemResponder401()
    {
        using var deGestor = await ChamarRotaDeGestorAsync(token: null);
        using var deDoador = await ChamarRotaDeDoadorAsync(token: null);

        await DeveSerProblemaAsync(deGestor, HttpStatusCode.Unauthorized, "Não autenticado");
        await DeveSerProblemaAsync(deDoador, HttpStatusCode.Unauthorized, "Não autenticado");
        deDoador.Headers.WwwAuthenticate.ToString().ShouldBe("Bearer");
    }

    [Fact]
    public async Task Rotas_QuandoTokenDeDoador_DevemAceitarSoNaDeDoador()
    {
        var token = await api.Cliente.ObterTokenDeDoadorAsync();

        using var aceita = await ChamarRotaDeDoadorAsync(token);
        using var recusada = await ChamarRotaDeGestorAsync(token);

        // 400 pelo corpo vazio: a autorização, que vem antes, deixou passar.
        aceita.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        await DeveSerProblemaAsync(recusada, HttpStatusCode.Forbidden, "Acesso negado");
    }

    [Fact]
    public async Task Rotas_QuandoTokenDoGestorInicial_DevemAceitarSoNaDeGestor()
    {
        var token = await api.Cliente.ObterTokenDeGestorAsync();

        using var aceita = await ChamarRotaDeGestorAsync(token);
        using var recusada = await ChamarRotaDeDoadorAsync(token);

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

    private Task<HttpResponseMessage> ChamarRotaDeGestorAsync(string? token) =>
        api.Cliente.ChamarAsync(HttpMethod.Get, RotasProtegidas.Gestor, token);

    private Task<HttpResponseMessage> ChamarRotaDeDoadorAsync(string? token) =>
        api.Cliente.ChamarAsync(HttpMethod.Post, ClienteDeDoacoes.Rota, token, "{}");
}
