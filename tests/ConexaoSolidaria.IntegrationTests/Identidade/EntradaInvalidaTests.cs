using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using ConexaoSolidaria.IntegrationTests.Infra;
using Serilog.Events;

namespace ConexaoSolidaria.IntegrationTests.Identidade;

public sealed class EntradaInvalidaTests(ApiSemDependencias api) : IClassFixture<ApiSemDependencias>
{
    private const string RotaDoCadastro = "/api/v1/doadores";
    private const string RotaDoLogin = "/api/v1/auth/login";
    private const string DetalheIlegivel = "A requisição não pôde ser lida. Verifique o formato dos dados enviados.";
    private const string EmailObrigatorio = "O campo email é obrigatório.";
    private const string NomeInvalido = "O nome completo deve ter de 3 a 150 caracteres, sem caracteres de controle.";

    private const string SenhaInvalida =
        "A senha deve ter no mínimo 8 caracteres e no máximo 72 bytes em UTF-8, e não pode ser só espaços.";

    /// <summary>Rota, corpo e detalhe. O campo que a rota não tem é ignorado, e a falha passa a ser a do primeiro campo.</summary>
    public static TheoryData<string, string, string> CorposRuins
    {
        get
        {
            var casos = new TheoryData<string, string, string>();
            foreach (var corpo in new[] { "", "null", "{", "[]", """{"senha":123}""", """{"email":"\ud800"}""" })
            {
                casos.Add(RotaDoCadastro, corpo, DetalheIlegivel);
                casos.Add(RotaDoLogin, corpo, DetalheIlegivel);
            }

            casos.Add(RotaDoCadastro, """{"cpf":123}""", DetalheIlegivel);
            casos.Add(RotaDoLogin, """{"cpf":123}""", EmailObrigatorio);
            return casos;
        }
    }

    [Theory]
    [MemberData(nameof(CorposRuins))]
    public async Task Post_QuandoCorpoIlegivelOuIncompleto_DeveResponder400(string rota, string corpo, string detalhe)
    {
        using var conteudo = new StringContent(corpo, Encoding.UTF8, "application/json");

        await DeveResponder400Async(rota, conteudo, detalhe);
    }

    [Theory]
    [InlineData(RotaDoCadastro)]
    [InlineData(RotaDoLogin)]
    public async Task Post_QuandoUtf8Invalido_DeveResponder400(string rota)
    {
        using var conteudo = new ByteArrayContent([.. "{\"email\":\""u8, 0xFF, .. "\"}"u8]);
        conteudo.Headers.ContentType = new MediaTypeHeaderValue("application/json");

        await DeveResponder400Async(rota, conteudo, DetalheIlegivel);
    }

    [Theory]
    [InlineData(RotaDoCadastro)]
    [InlineData(RotaDoLogin)]
    public async Task Post_QuandoTipoDeConteudoNaoEJson_DeveResponder415(string rota)
    {
        using var conteudo = new StringContent("{}", Encoding.UTF8, "text/plain");

        using var resposta = await api.Cliente.PostAsync(rota, conteudo);

        resposta.StatusCode.ShouldBe(HttpStatusCode.UnsupportedMediaType);
        resposta.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
    }

    // utf-7 é reconhecido pelo nome, mas o .NET se recusa a usá-lo.
    [Theory]
    [InlineData(RotaDoCadastro, "utf8")]
    [InlineData(RotaDoLogin, "utf8")]
    [InlineData(RotaDoCadastro, "foo")]
    [InlineData(RotaDoLogin, "utf-7")]
    [InlineData(RotaDoLogin, "\"utf8\"")]
    // Entre aspas, com texto que não serve de nome sem elas.
    [InlineData(RotaDoLogin, "\"a b\"")]
    [InlineData(RotaDoCadastro, "\"utf-8;x\"")]
    [InlineData(RotaDoLogin, "\"utf\\-8\"")]
    [InlineData(RotaDoCadastro, "\"<x>\"")]
    public async Task Post_QuandoCharsetNaoEReconhecido_DeveResponder415(string rota, string charset)
    {
        using var conteudo = new ByteArrayContent("{}"u8.ToArray());
        conteudo.Headers.TryAddWithoutValidation("Content-Type", $"application/json; charset={charset}");

        using var resposta = await api.Cliente.PostAsync(rota, conteudo);

        var texto = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.ShouldBe(HttpStatusCode.UnsupportedMediaType, texto);
        resposta.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
        using var problema = JsonDocument.Parse(texto);
        var correlationId = problema.RootElement.GetProperty("correlationId").GetString()!;
        var eventos = api.Logs.DaRequisicao(correlationId);
        eventos.ShouldNotBeEmpty();
        eventos.ShouldAllBe(evento => evento.Level < LogEventLevel.Error);
    }

    // A mensagem do campo prova que o corpo foi lido.
    [Theory]
    [InlineData("utf-8")]
    [InlineData("\"utf-8\"")]
    [InlineData("\"UTF-8\"")]
    [InlineData("\"\"")]
    public async Task Post_QuandoCharsetConhecido_DeveLerOCorpoComOuSemAspas(string charset)
    {
        using var conteudo = new ByteArrayContent("{}"u8.ToArray());
        conteudo.Headers.TryAddWithoutValidation("Content-Type", $"application/json; charset={charset}");

        await DeveResponder400Async(RotaDoLogin, conteudo, EmailObrigatorio);
    }

    [Theory]
    [InlineData("nomeCompleto", "x\0y-sigiloso", NomeInvalido)]
    [InlineData("nomeCompleto", null, NomeInvalido)]
    [InlineData("email", "sigiloso@invalido", "O e-mail informado não é válido.")]
    [InlineData("email", null, "O e-mail informado não é válido.")]
    [InlineData("cpf", "529.982.247-24", "O CPF informado não é válido.")]
    [InlineData("cpf", null, "O CPF informado não é válido.")]
    [InlineData("senha", "sigilo", SenhaInvalida)]
    [InlineData("senha", null, SenhaInvalida)]
    public async Task PostDoadores_QuandoCampoInvalido_DeveResponder400SemRepetirOValor(
        string campo, string? valor, string detalhe)
    {
        var corpo = new Dictionary<string, string?>
        {
            ["nomeCompleto"] = "Maria Exemplo",
            ["email"] = "maria@example.com",
            ["cpf"] = "529.982.247-25",
            ["senha"] = "senha de teste",
            [campo] = valor,
        };
        using var conteudo = JsonContent.Create(corpo);

        var texto = await DeveResponder400Async(RotaDoCadastro, conteudo, detalhe);

        if (valor is not null)
            texto.ShouldNotContain(valor.Replace("\0", "\\u0000"));
    }

    [Theory]
    [InlineData(null, "senha de teste", EmailObrigatorio)]
    [InlineData(" ", "senha de teste", EmailObrigatorio)]
    [InlineData("maria@example.com", null, "O campo senha é obrigatório.")]
    [InlineData("maria@example.com", "", "O campo senha é obrigatório.")]
    public async Task PostLogin_QuandoFaltaCampo_DeveResponder400(string? email, string? senha, string detalhe)
    {
        using var conteudo = JsonContent.Create(new { email, senha });

        await DeveResponder400Async(RotaDoLogin, conteudo, detalhe);
    }

    private async Task<string> DeveResponder400Async(string rota, HttpContent conteudo, string detalhe)
    {
        using var resposta = await api.Cliente.PostAsync(rota, conteudo);

        var texto = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.ShouldBe(HttpStatusCode.BadRequest, texto);
        resposta.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
        using var problema = JsonDocument.Parse(texto);
        problema.RootElement.GetProperty("title").GetString().ShouldBe("Requisição inválida");
        problema.RootElement.GetProperty("detail").GetString().ShouldBe(detalhe);
        problema.RootElement.GetProperty("correlationId").GetString().ShouldNotBeNullOrEmpty();
        return texto;
    }
}
