using System.Net;
using System.Text;
using System.Text.Json;
using ConexaoSolidaria.API.Configuration;
using ConexaoSolidaria.IntegrationTests.Infra;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ConexaoSolidaria.IntegrationTests.Identidade;

/// <summary>
/// Um host novo por teste: a janela de 1 minuto abre na primeira chamada e não vira no meio. Corpo vazio de campos: 400 sem
/// BCrypt e sem banco.
/// </summary>
public sealed class LimiteDeRequisicoesTests
{
    private const string RotaDoCadastro = "/api/v1/doadores";
    private const string RotaDoLogin = "/api/v1/auth/login";

    [Fact]
    public async Task Post_QuandoPassaDoLimite_DeveResponder429SoParaAqueleIp()
    {
        using var api = new ApiSemDependencias(limitePorMinuto: 3);

        // Login e cadastro dividem o contador, e trocar o X-Forwarded-For não ajuda.
        (await ObterStatusAsync(api, RotaDoLogin, "10.0.0.1", "192.0.2.1")).ShouldBe(HttpStatusCode.BadRequest);
        (await ObterStatusAsync(api, RotaDoCadastro, "10.0.0.1", "192.0.2.2")).ShouldBe(HttpStatusCode.BadRequest);
        (await ObterStatusAsync(api, RotaDoLogin, "10.0.0.1", "192.0.2.3")).ShouldBe(HttpStatusCode.BadRequest);

        using var recusada = await EnviarAsync(api, RotaDoCadastro, "10.0.0.1", "192.0.2.4");

        recusada.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        recusada.Headers.RetryAfter!.Delta!.Value.TotalSeconds.ShouldBeInRange(1, 60);
        using var problema = JsonDocument.Parse(await recusada.Content.ReadAsStringAsync());
        problema.RootElement.GetProperty("title").GetString().ShouldBe("Muitas requisições");
        problema.RootElement.GetProperty("detail").GetString().ShouldBe(
            "Muitas requisições em pouco tempo. Aguarde os segundos indicados no cabeçalho Retry-After e tente de novo.");
        problema.RootElement.GetProperty("correlationId").GetString().ShouldNotBeNullOrEmpty();

        (await ObterStatusAsync(api, RotaDoLogin, "10.0.0.2", "192.0.2.4")).ShouldBe(HttpStatusCode.BadRequest);
        using var saude = await api.Cliente.GetAsync("/health/live");
        saude.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Post_QuandoTesteNaoDefineOLimite_DeveAceitar20ERecusarA21()
    {
        // Vale o do appsettings.json, que vai na imagem.
        using var api = new ApiSemDependencias(limitePorMinuto: null);

        await DeveAceitar20ERecusarA21Async(
            () => ObterStatusAsync(api, RotaDoLogin, "10.0.0.1", "192.0.2.1"), HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Politica_QuandoNaoHaConfiguracao_DeveAceitar20ERecusarA21()
    {
        // Sem appsettings.json: vale o padrão do código.
        var builder = WebApplication.CreateEmptyBuilder(new WebApplicationOptions());
        builder.WebHost.UseTestServer();
        builder.Services.AddRouting();
        builder.Services.AddLimiteDeRequisicoes(new ConfigurationBuilder().Build());
        await using var app = builder.Build();
        app.UseRateLimiter();
        app.MapGet("/", () => Results.Ok()).RequireRateLimiting(LimiteDeRequisicoesConfig.Politica);
        await app.StartAsync();
        using var cliente = app.GetTestClient();

        await DeveAceitar20ERecusarA21Async(
            async () =>
            {
                using var resposta = await cliente.GetAsync("/");
                return resposta.StatusCode;
            },
            HttpStatusCode.OK);
    }

    private static async Task DeveAceitar20ERecusarA21Async(Func<Task<HttpStatusCode>> chamar, HttpStatusCode aceita)
    {
        for (var chamada = 1; chamada <= 20; chamada++)
            (await chamar()).ShouldBe(aceita, $"chamada {chamada}");

        (await chamar()).ShouldBe(HttpStatusCode.TooManyRequests);
    }

    private static async Task<HttpStatusCode> ObterStatusAsync(
        ApiSemDependencias api, string rota, string ip, string encaminhadoPor)
    {
        using var resposta = await EnviarAsync(api, rota, ip, encaminhadoPor);
        return resposta.StatusCode;
    }

    private static async Task<HttpResponseMessage> EnviarAsync(
        ApiSemDependencias api, string rota, string ip, string encaminhadoPor)
    {
        using var requisicao = new HttpRequestMessage(HttpMethod.Post, rota);
        requisicao.Content = new StringContent("{}", Encoding.UTF8, "application/json");
        requisicao.Headers.Add(IpDeTeste.Cabecalho, ip);
        requisicao.Headers.Add("X-Forwarded-For", encaminhadoPor);
        return await api.Cliente.SendAsync(requisicao);
    }
}
