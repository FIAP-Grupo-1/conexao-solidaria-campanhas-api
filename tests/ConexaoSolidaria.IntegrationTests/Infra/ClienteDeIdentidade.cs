using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace ConexaoSolidaria.IntegrationTests.Infra;

/// <summary>Chamadas de cadastro e login pelas rotas reais.</summary>
public static class ClienteDeIdentidade
{
    public const string Senha = "senha de teste";

    /// <summary>Único por teste: nenhum depende de limpar a tabela.</summary>
    public static string NovoEmail() => $"doador-{Guid.NewGuid():N}@example.com";

    /// <summary>Pede o papel de gestor em toda chamada, de propósito: a API tem de ignorá-lo.</summary>
    public static Task<HttpResponseMessage> CadastrarAsync(
        this HttpClient cliente,
        string email,
        string senha = Senha,
        string cpf = "529.982.247-25",
        string nomeCompleto = "Maria Exemplo") =>
        cliente.PostAsJsonAsync("/api/v1/doadores", new { nomeCompleto, email, cpf, senha, papel = "GestorONG" });

    public static Task<HttpResponseMessage> EntrarAsync(this HttpClient cliente, string email, string senha) =>
        cliente.PostAsJsonAsync("/api/v1/auth/login", new { email, senha });

    public static async Task<string> ObterTokenAsync(this HttpClient cliente, string email, string senha)
    {
        using var resposta = await cliente.EntrarAsync(email, senha);
        resposta.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var corpo = await resposta.LerJsonAsync();
        return corpo.RootElement.GetProperty("accessToken").GetString()!;
    }

    public static async Task<JsonDocument> LerJsonAsync(this HttpResponseMessage resposta) =>
        JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
}
