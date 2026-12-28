using System.Text.Json;
using System.Text.Json.Nodes;
using ConexaoSolidaria.API.Configuration;
using ConexaoSolidaria.IntegrationTests.Infra;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace ConexaoSolidaria.IntegrationTests.Identidade;

public sealed class RotasTests(ApiSemDependencias api) : IClassFixture<ApiSemDependencias>
{
    private const string ExemploDeCampanha =
        "Campanha do Agasalho;Arrecadação para a compra de cobertores e roupas de frio.;"
        + "2027-01-10T08:00:00-03:00;2030-12-31T23:59:59-03:00;15000.00;Ativa";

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
        "POST /api/v1/doacoes Doador",
    ];

    // As que custam um BCrypt por chamada.
    private static readonly string[] ComLimite = ["POST /api/v1/auth/login", "POST /api/v1/doadores"];

    // Lista fechada do que fica fora da varredura. Toda outra rota é conferida, com ou sem o prefixo /api.
    private static readonly string[] ForaDaVarredura =
        ["/health/live", "/health/ready", RotasProtegidas.Gestor, RotasProtegidas.Doador];

    /// <summary>Corpo e regras de cada campo. O status aponta para o schema com os três valores.</summary>
    public static TheoryData<string, string> RegrasDoCorpo => new()
    {
        {
            "CadastrarDoadorRequest",
            """
            {
              "nomeCompleto": { "type": "string", "minLength": 3, "maxLength": 150 },
              "email": { "type": "string", "maxLength": 254 },
              "cpf": { "type": "string", "minLength": 11, "maxLength": 14 },
              "senha": { "type": "string", "minLength": 8, "maxLength": 72 }
            }
            """
        },
        {
            "SalvarCampanhaRequest",
            """
            {
              "titulo": { "type": "string", "minLength": 3, "maxLength": 150 },
              "descricao": { "type": "string", "minLength": 1, "maxLength": 2000 },
              "dataInicio": { "type": "string", "format": "date-time" },
              "dataFim": { "type": "string", "format": "date-time" },
              "metaFinanceira": {
                "type": "number", "format": "double", "minimum": 0.01, "maximum": 9999999999999999.99
              },
              "status": { "$ref": "#/components/schemas/StatusCampanha" }
            }
            """
        },
        {
            "RegistrarDoacaoRequest",
            """
            {
              "idCampanha": { "type": "string", "format": "uuid" },
              "valorDoacao": { "type": "number", "format": "double", "minimum": 0.01, "maximum": 999999999.99 }
            }
            """
        },
    };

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
        TemCadeado(documento, "/api/v1/doacoes", "post").ShouldBeTrue();
        TemCadeado(documento, "/api/v1/painel/campanhas", "get").ShouldBeFalse();
        TemCadeado(documento, "/api/v1/auth/login", "post").ShouldBeFalse();
        TemCadeado(documento, "/api/v1/doadores", "post").ShouldBeFalse();
    }

    [Theory]
    [InlineData("/api/v1/auth/login", "post", "maria@example.com;exemplo de senha")]
    [InlineData("/api/v1/doadores", "post", "Maria Exemplo;maria@example.com;529.982.247-25;exemplo de senha")]
    [InlineData("/api/v1/doacoes", "post", "c2a7f6de-91b4-4a3b-bb1e-1d2f3a4b5c33;150.00")]
    [InlineData("/api/v1/campanhas", "post", ExemploDeCampanha)]
    [InlineData("/api/v1/campanhas/{id}", "put", ExemploDeCampanha)]
    public async Task Swagger_QuandoAberto_DeveTrazerExemploFicticio(string rota, string metodo, string valores)
    {
        using var documento = await LerSwaggerAsync();

        var exemplo = LerOperacao(documento, rota, metodo)
            .GetProperty("requestBody").GetProperty("content").GetProperty("application/json").GetProperty("example");

        exemplo.EnumerateObject().Select(campo => campo.Value.ToString()).ShouldBe(valores.Split(';'));
    }

    // Compara o campo inteiro: um nullable a mais também reprova.
    [Theory]
    [MemberData(nameof(RegrasDoCorpo))]
    public async Task Swagger_QuandoAberto_DeveMostrarAsRegrasDoCorpo(string corpo, string regras)
    {
        using var documento = await LerSwaggerAsync();
        var schema = LerSchemas(documento).GetProperty(corpo);
        var campos = JsonNode.Parse(schema.GetProperty("properties").GetRawText())!.AsObject();

        JsonNode.DeepEquals(campos, JsonNode.Parse(regras)).ShouldBeTrue(campos.ToJsonString());
        schema.GetProperty("required").EnumerateArray().Select(campo => campo.GetString())
            .ShouldBe(campos.Select(campo => campo.Key), ignoreOrder: true);
    }

    [Fact]
    public async Task Swagger_QuandoAberto_DevePermitirCampoExtraEListarOsStatus()
    {
        using var documento = await LerSwaggerAsync();
        var schemas = LerSchemas(documento);

        schemas.EnumerateObject()
            .Where(schema => schema.Value.TryGetProperty("additionalProperties", out var extra)
                && extra.ValueKind == JsonValueKind.False)
            .Select(schema => schema.Name)
            .ShouldBeEmpty();
        schemas.GetProperty("StatusCampanha").GetProperty("enum").EnumerateArray().Select(valor => valor.GetString())
            .ShouldBe(["Ativa", "Concluida", "Cancelada"]);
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

    private static JsonElement LerSchemas(JsonDocument documento) =>
        documento.RootElement.GetProperty("components").GetProperty("schemas");

    private static bool TemCadeado(JsonDocument documento, string rota, string metodo) =>
        LerOperacao(documento, rota, metodo).TryGetProperty("security", out var exigencias)
        && exigencias[0].TryGetProperty("Bearer", out _);

    private static JsonElement LerOperacao(JsonDocument documento, string rota, string metodo) =>
        documento.RootElement.GetProperty("paths").GetProperty(rota).GetProperty(metodo);
}
