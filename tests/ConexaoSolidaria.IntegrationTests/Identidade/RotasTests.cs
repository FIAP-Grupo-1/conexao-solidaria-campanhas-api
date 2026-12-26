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
    private static readonly string[] AnonimasPermitidas = ["POST /api/v1/auth/login", "POST /api/v1/doadores"];

    // Lista fechada do que fica fora da varredura. Toda outra rota é conferida, com ou sem o prefixo /api.
    private static readonly string[] ForaDaVarredura =
        ["/health/live", "/health/ready", RotasProtegidas.Gestor, RotasProtegidas.Doador];

    [Fact]
    public void Rotas_QuandoSaoDaApi_DevemDeclararPoliticaOuEstarNaListaDeAnonimas()
    {
        var rotas = ListarRotasDaApi();

        rotas.Where(EhAnonima).Select(Descrever).ShouldBe(AnonimasPermitidas, ignoreOrder: true);
        rotas.Where(rota => !EhAnonima(rota) && !TemPolitica(rota)).Select(Descrever).ShouldBeEmpty();
    }

    [Fact]
    public void Rotas_QuandoSaoAnonimas_DevemTerOLimiteDeRequisicoes() =>
        ListarRotasDaApi().Where(EhAnonima)
            .Select(rota => rota.Metadata.GetMetadata<EnableRateLimitingAttribute>()?.PolicyName)
            .ShouldBe([LimiteDeRequisicoesConfig.Politica, LimiteDeRequisicoesConfig.Politica]);

    [Fact]
    public async Task Swagger_QuandoAberto_DeveTerEsquemaBearerECadeadoSoNasRotasComPolitica()
    {
        using var documento = await LerSwaggerAsync();

        var esquema = documento.RootElement.GetProperty("components").GetProperty("securitySchemes").GetProperty("Bearer");
        esquema.GetProperty("type").GetString().ShouldBe("http");
        esquema.GetProperty("scheme").GetString().ShouldBe("bearer");
        esquema.GetProperty("bearerFormat").GetString().ShouldBe("JWT");

        var cadeado = LerOperacao(documento, RotasProtegidas.Gestor, "get").GetProperty("security");
        cadeado[0].TryGetProperty("Bearer", out _).ShouldBeTrue();
        LerOperacao(documento, "/api/v1/auth/login", "post").TryGetProperty("security", out _).ShouldBeFalse();
        LerOperacao(documento, "/api/v1/doadores", "post").TryGetProperty("security", out _).ShouldBeFalse();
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

    private static bool TemPolitica(RouteEndpoint rota) =>
        rota.Metadata.GetOrderedMetadata<IAuthorizeData>().Any(dado => !string.IsNullOrEmpty(dado.Policy));

    private static string Descrever(RouteEndpoint rota) =>
        $"{string.Join(',', rota.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods ?? ["*"])} {Caminho(rota)}";

    private async Task<JsonDocument> LerSwaggerAsync() =>
        JsonDocument.Parse(await api.Cliente.GetStringAsync("/swagger/v1/swagger.json"));

    private static JsonElement LerOperacao(JsonDocument documento, string rota, string metodo) =>
        documento.RootElement.GetProperty("paths").GetProperty(rota).GetProperty(metodo);
}
