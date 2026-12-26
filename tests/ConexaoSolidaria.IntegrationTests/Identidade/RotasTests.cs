using System.Text.Json;
using ConexaoSolidaria.API.Configuration;
using ConexaoSolidaria.IntegrationTests.Infra;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace ConexaoSolidaria.IntegrationTests.Identidade;

public sealed class RotasTests(ApiSemDependencias api) : IClassFixture<ApiSemDependencias>
{
    // Rota pública nova entra aqui de propósito, nunca por esquecimento.
    private static readonly string[] AnonimasPermitidas =
        ["POST /api/v1/auth/login", "POST /api/v1/doadores", "GET /api/v1/painel/campanhas"];

    // Rota protegida e a política dela: com a política errada, a rota abriria para o papel errado.
    private static readonly string[] ComPolitica =
    [
        "POST /api/v1/campanhas GestorOng",
        "GET /api/v1/campanhas GestorOng",
        "PUT /api/v1/campanhas/{id:guid} GestorOng",
        "GET /api/v1/campanhas/{id:guid} GestorOng",
    ];

    // As que custam um BCrypt por chamada.
    private static readonly string[] ComLimite = ["POST /api/v1/auth/login", "POST /api/v1/doadores"];

    // Lista fechada do que fica fora da varredura. Toda outra rota é conferida, com ou sem o prefixo /api.
    private static readonly string[] ForaDaVarredura =
        ["/health/live", "/health/ready", RotasProtegidas.Gestor, RotasProtegidas.Doador];

    [Fact]
    public void Rotas_QuandoSaoDaApi_DevemDeclararPoliticaOuEstarNaListaDeAnonimas()
    {
        var rotas = ListarRotasDaApi();

        rotas.Where(EhAnonima).Select(Descrever).ShouldBe(AnonimasPermitidas, ignoreOrder: true);
        rotas.Where(rota => !EhAnonima(rota)).Select(rota => $"{Descrever(rota)} {LerPoliticas(rota)}")
            .ShouldBe(ComPolitica, ignoreOrder: true);
    }

    [Fact]
    public void Rotas_QuandoCustamBCrypt_DevemSerAsUnicasComLimiteDeRequisicoes()
    {
        var limitadas = ListarRotasDaApi()
            .Where(rota => rota.Metadata.GetMetadata<EnableRateLimitingAttribute>() is not null)
            .ToList();

        limitadas.Select(Descrever).ShouldBe(ComLimite, ignoreOrder: true);
        limitadas.ShouldAllBe(rota => rota.Metadata.GetMetadata<EnableRateLimitingAttribute>()!.PolicyName
            == LimiteDeRequisicoesConfig.Politica);
    }

    [Fact]
    public async Task Swagger_QuandoAberto_DeveTerEsquemaBearerECadeadoSoNasRotasComPolitica()
    {
        using var documento = await LerSwaggerAsync();

        var esquema = documento.RootElement.GetProperty("components").GetProperty("securitySchemes").GetProperty("Bearer");
        esquema.GetProperty("type").GetString().ShouldBe("http");
        esquema.GetProperty("scheme").GetString().ShouldBe("bearer");
        esquema.GetProperty("bearerFormat").GetString().ShouldBe("JWT");

        TemCadeado(documento, "/api/v1/campanhas", "post").ShouldBeTrue();
        TemCadeado(documento, "/api/v1/campanhas", "get").ShouldBeTrue();
        TemCadeado(documento, "/api/v1/campanhas/{id}", "put").ShouldBeTrue();
        TemCadeado(documento, "/api/v1/campanhas/{id}", "get").ShouldBeTrue();
        TemCadeado(documento, "/api/v1/painel/campanhas", "get").ShouldBeFalse();
        TemCadeado(documento, "/api/v1/auth/login", "post").ShouldBeFalse();
        TemCadeado(documento, "/api/v1/doadores", "post").ShouldBeFalse();
    }

    [Theory]
    [InlineData("/api/v1/auth/login", "maria@example.com;exemplo de senha")]
    [InlineData("/api/v1/doadores", "Maria Exemplo;maria@example.com;529.982.247-25;exemplo de senha")]
    public async Task Swagger_QuandoAberto_DeveTrazerExemploFicticio(string rota, string valores)
    {
        using var documento = await LerSwaggerAsync();

        var exemplo = LerOperacao(documento, rota, "post")
            .GetProperty("requestBody").GetProperty("content").GetProperty("application/json").GetProperty("example");

        exemplo.EnumerateObject().Select(campo => campo.Value.GetString()).ShouldBe(valores.Split(';'));
    }

    private List<RouteEndpoint> ListarRotasDaApi() =>
        [.. api.Servicos.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(rota => !ForaDaVarredura.Contains(Caminho(rota), StringComparer.OrdinalIgnoreCase))];

    // O ASP.NET atende a rota declarada sem a barra inicial, e o RawText a guarda como foi escrita.
    private static string Caminho(RouteEndpoint rota) => $"/{rota.RoutePattern.RawText!.Trim('/')}";

    private static bool EhAnonima(RouteEndpoint rota) => rota.Metadata.GetMetadata<IAllowAnonymous>() is not null;

    // Sem política, o texto fica vazio e a comparação com a lista falha.
    private static string LerPoliticas(RouteEndpoint rota) =>
        string.Join(',', rota.Metadata.GetOrderedMetadata<IAuthorizeData>().Select(dado => dado.Policy));

    private static string Descrever(RouteEndpoint rota) =>
        $"{string.Join(',', rota.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods ?? ["*"])} {Caminho(rota)}";

    private async Task<JsonDocument> LerSwaggerAsync() =>
        JsonDocument.Parse(await api.Cliente.GetStringAsync("/swagger/v1/swagger.json"));

    private static bool TemCadeado(JsonDocument documento, string rota, string metodo) =>
        LerOperacao(documento, rota, metodo).TryGetProperty("security", out var exigencias)
        && exigencias[0].TryGetProperty("Bearer", out _);

    private static JsonElement LerOperacao(JsonDocument documento, string rota, string metodo) =>
        documento.RootElement.GetProperty("paths").GetProperty(rota).GetProperty(metodo);
}
