using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json.Nodes;

namespace ConexaoSolidaria.IntegrationTests.Infra;

/// <summary>Chamadas de campanha e do painel pelas rotas reais.</summary>
public static class ClienteDeCampanhas
{
    public const string Rota = "/api/v1/campanhas";
    public const string RotaDoPainel = "/api/v1/painel/campanhas";

    /// <summary>Datas fixas e distantes: o teste não depende do dia em que roda.</summary>
    public static JsonObject CorpoValido(string titulo = "Campanha de teste", string status = "Ativa") => new()
    {
        ["titulo"] = titulo,
        ["descricao"] = "x",
        ["dataInicio"] = "2026-01-01T00:00:00Z",
        ["dataFim"] = "2100-01-01T00:00:00Z",
        ["metaFinanceira"] = 1000.00m,
        ["status"] = status,
    };

    public static async Task<HttpResponseMessage> ChamarAsync(
        this HttpClient cliente, HttpMethod metodo, string rota, string? token, string? corpo = null)
    {
        using var requisicao = new HttpRequestMessage(metodo, rota);
        if (token is not null)
            requisicao.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (corpo is not null)
            requisicao.Content = new StringContent(corpo, Encoding.UTF8, "application/json");

        return await cliente.SendAsync(requisicao);
    }

    public static Task<string> ObterTokenDeGestorAsync(this HttpClient cliente) =>
        cliente.ObterTokenAsync(ConfiguracaoDeTeste.GestorEmail, ConfiguracaoDeTeste.GestorPassword);

    public static async Task<Guid> CriarCampanhaAsync(this HttpClient cliente, string token, JsonObject? corpo = null)
    {
        using var resposta = await cliente.ChamarAsync(
            HttpMethod.Post, Rota, token, (corpo ?? CorpoValido()).ToJsonString());

        resposta.StatusCode.ShouldBe(HttpStatusCode.Created);
        using var campanha = await resposta.LerJsonAsync();
        return campanha.RootElement.GetProperty("id").GetGuid();
    }
}
