using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using ConexaoSolidaria.Domain.Campanhas;
using ConexaoSolidaria.Infrastructure.Campanhas.Persistencia;
using ConexaoSolidaria.Infrastructure.Compartilhado.Persistencia;
using ConexaoSolidaria.IntegrationTests.Infra;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;
using Npgsql;
using Serilog.Events;

namespace ConexaoSolidaria.IntegrationTests.Campanhas;

[Collection(ApiCollection.Nome)]
public sealed class CampanhasTests(ApiFixture api) : IAsyncLifetime
{
    private const string NaoEncontrada = "Campanha não encontrada.";

    private readonly NpgsqlDataSource _banco = NpgsqlDataSource.Create(api.ConnectionString);
    private string _gestor = "";

    /// <summary>Campos trocados no corpo válido: o que cabe no domínio precisa caber no banco.</summary>
    public static TheoryData<string> Limites => new()
    {
        """{"dataInicio":"0001-01-01T00:00:00Z","dataFim":"9999-12-31T23:59:59Z"}""",
        """{"metaFinanceira":0.01}""",
        """{"metaFinanceira":9999999999999999.99}""",
        $$"""{"titulo":"{{new string('é', 150)}}","descricao":"{{new string('é', 2000)}}"}""",
    };

    public async Task InitializeAsync()
    {
        await api.LimparAsync();
        _gestor = await api.Cliente.ObterTokenDeGestorAsync();
    }

    public Task DisposeAsync() => _banco.DisposeAsync().AsTask();

    [Theory]
    [InlineData("POST", false)]
    [InlineData("GET", false)]
    [InlineData("PUT", true)]
    [InlineData("GET", true)]
    public async Task Rota_QuandoSemTokenOuDeDoador_DeveRecusarSemMudarNada(string metodo, bool comId)
    {
        var id = await api.Cliente.CriarCampanhaAsync(_gestor);
        var email = ClienteDeIdentidade.NovoEmail();
        using var cadastro = await api.Cliente.CadastrarAsync(email);
        var doador = await api.Cliente.ObterTokenAsync(email, ClienteDeIdentidade.Senha);
        var rota = comId ? $"{ClienteDeCampanhas.Rota}/{id}" : ClienteDeCampanhas.Rota;
        var corpo = metodo == "GET" ? null : ClienteDeCampanhas.CorpoValido("Outro título", "Cancelada").ToJsonString();
        var antes = await LerLinhasAsync();

        using var semToken = await api.Cliente.ChamarAsync(new HttpMethod(metodo), rota, token: null, corpo);
        using var deDoador = await api.Cliente.ChamarAsync(new HttpMethod(metodo), rota, doador, corpo);

        semToken.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        deDoador.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        antes.Count.ShouldBe(1);
        (await LerLinhasAsync()).ShouldBe(antes);
    }

    [Fact]
    public async Task Post_QuandoValida_DeveResponder201ComLocationEOMesmoCorpoDaConsulta()
    {
        const string corpo = """
            {
              "id": "00000000-0000-0000-0000-000000000001",
              "titulo": " Campanha do Agasalho ",
              "descricao": "x",
              "dataInicio": "2027-01-10T08:00:00.123-03:00",
              "dataFim": "2030-12-31T23:59:59.999-03:00",
              "metaFinanceira": 15000,
              "status": "Ativa"
            }
            """;

        using var resposta = await api.Cliente.ChamarAsync(HttpMethod.Post, ClienteDeCampanhas.Rota, _gestor, corpo);

        var texto = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.ShouldBe(HttpStatusCode.Created, texto);
        var id = JsonNode.Parse(texto)!["id"]!.GetValue<Guid>();
        id.Version.ShouldBe(7);
        texto.ShouldBe(
            $$"""
            {"id":"{{id}}","titulo":"Campanha do Agasalho","descricao":"x",
            "dataInicio":"2027-01-10T11:00:00Z","dataFim":"2031-01-01T02:59:59Z",
            "metaFinanceira":15000.00,"status":"Ativa"}
            """.ReplaceLineEndings(""));
        resposta.Headers.Location!.OriginalString.ShouldBe($"{ClienteDeCampanhas.Rota}/{id}");
        (await LerTextoAsync(resposta.Headers.Location.OriginalString)).ShouldBe(texto);
    }

    [Theory]
    [MemberData(nameof(Limites))]
    public async Task Post_QuandoValorNoLimite_DeveGravarEDevolverNaListaENoDetalhe(string campos)
    {
        var corpo = ClienteDeCampanhas.CorpoValido();
        foreach (var campo in JsonNode.Parse(campos)!.AsObject())
            corpo[campo.Key] = campo.Value!.DeepClone();

        var id = await api.Cliente.CriarCampanhaAsync(_gestor, corpo);

        var detalhe = await LerTextoAsync($"{ClienteDeCampanhas.Rota}/{id}");
        foreach (var campo in JsonNode.Parse(campos)!.AsObject())
            JsonNode.DeepEquals(JsonNode.Parse(detalhe)![campo.Key], campo.Value).ShouldBeTrue(detalhe);
        using var lista = JsonDocument.Parse(await LerTextoAsync(ClienteDeCampanhas.Rota));
        lista.RootElement.GetProperty("itens").EnumerateArray().ShouldHaveSingleItem().GetRawText().ShouldBe(detalhe);
    }

    [Theory]
    [InlineData("metaFinanceira", "\"1000\"", "1000.00")]
    [InlineData("metaFinanceira", "1e2", "100.00")]
    [InlineData("metaFinanceira", "10.500", "10.50")]
    [InlineData("dataInicio", "\"2030-01-31T10:00Z\"", "\"2030-01-31T10:00:00Z\"")]
    public async Task Post_QuandoOutraEscritaDoValor_DeveAceitarEDevolverNoFormatoPadrao(
        string campo, string enviado, string devolvido)
    {
        // Montado como texto: 1e2 e 10.500 precisam chegar exatamente assim.
        var campos = ClienteDeCampanhas.CorpoValido()
            .Select(item => $"\"{item.Key}\":{(item.Key == campo ? enviado : item.Value!.ToJsonString())}");
        var corpo = $"{{{string.Join(',', campos)}}}";

        using var resposta = await api.Cliente.ChamarAsync(HttpMethod.Post, ClienteDeCampanhas.Rota, _gestor, corpo);

        var texto = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.ShouldBe(HttpStatusCode.Created, texto);
        using var criada = JsonDocument.Parse(texto);
        criada.RootElement.GetProperty(campo).GetRawText().ShouldBe(devolvido);
        (await LerTextoAsync(resposta.Headers.Location!.OriginalString)).ShouldBe(texto);
    }

    // O corpo vazio de campos prova a ordem: a campanha é procurada antes da validação.
    [Theory]
    [InlineData("PUT", "00000000-0000-0000-0000-000000000001", NaoEncontrada)]
    [InlineData("GET", "00000000-0000-0000-0000-000000000001", NaoEncontrada)]
    [InlineData("PUT", "abc", null)]
    [InlineData("GET", "abc", null)]
    public async Task Rota_QuandoIdNaoExisteOuNaoEUuid_DeveResponder404(string metodo, string id, string? detalhe)
    {
        using var resposta = await api.Cliente.ChamarAsync(
            new HttpMethod(metodo), $"{ClienteDeCampanhas.Rota}/{id}", _gestor, metodo == "PUT" ? "{}" : null);

        resposta.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        using var problema = await resposta.LerJsonAsync();
        problema.RootElement.GetProperty("title").GetString().ShouldBe("Recurso não encontrado");
        (problema.RootElement.TryGetProperty("detail", out var valor) ? valor.GetString() : null).ShouldBe(detalhe);
    }

    [Fact]
    public async Task Get_QuandoHaVariosStatus_DevePaginarTodosDoMaisRecenteAoMaisAntigo()
    {
        var criadas = new List<string>();
        foreach (var status in new[] { "Ativa", "Concluida", "Cancelada", "Ativa", "Concluida" })
        {
            var id = await api.Cliente.CriarCampanhaAsync(_gestor, ClienteDeCampanhas.CorpoValido(status: status));
            criadas.Add($"{id} {status}");
        }

        // Pelo id, não pela ordem de criação: o UUID v7 só ordena por milissegundo.
        var ordenadas = criadas.OrderDescending(StringComparer.Ordinal).ToList();

        await DeveListarAsync("", 1, 20, ordenadas);
        await DeveListarAsync("?pagina=1&tamanhoPagina=2", 1, 2, ordenadas[..2]);
        await DeveListarAsync("?pagina=3&tamanhoPagina=2", 3, 2, ordenadas[4..]);
        await DeveListarAsync("?pagina=1000000&tamanhoPagina=100", 1_000_000, 100, []);
    }

    [Fact]
    public async Task Put_QuandoValida_DeveTrocarOsSeisCamposEManterOResto()
    {
        var id = await api.Cliente.CriarCampanhaAsync(_gestor);
        var outra = await api.Cliente.CriarCampanhaAsync(_gestor);
        var antes = await LerLinhasAsync();
        var criadoEm = await LerCriadoEmAsync(id);
        var corpo = $$"""
            {
              "id": "{{outra}}",
              "titulo": "Outro título",
              "descricao": "y",
              "dataInicio": "2030-01-01T00:00:00Z",
              "dataFim": "2099-01-01T00:00:00Z",
              "metaFinanceira": 20.50,
              "status": "Cancelada"
            }
            """;

        using var resposta = await EditarAsync(id, corpo);

        var texto = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.ShouldBe(HttpStatusCode.OK, texto);
        var esperado = JsonNode.Parse(corpo)!;
        esperado["id"] = id.ToString();
        JsonNode.DeepEquals(JsonNode.Parse(texto), esperado).ShouldBeTrue(texto);
        (await LerTextoAsync($"{ClienteDeCampanhas.Rota}/{id}")).ShouldBe(texto);
        (await LerLinhasAsync())[outra].ShouldBe(antes[outra]);
        (await LerCriadoEmAsync(id)).ShouldBe(criadoEm);
    }

    [Fact]
    public async Task Put_QuandoCampanhaVencida_DeveConcluirEReabrirSemMudarOTermino()
    {
        var id = await _banco.InserirCampanhaVencidaAsync();
        var campanha = JsonNode.Parse(await LerTextoAsync($"{ClienteDeCampanhas.Rota}/{id}"))!;

        // Devolve o que leu, só com outro status.
        foreach (var status in new[] { "Concluida", "Ativa" })
        {
            campanha["status"] = status;
            using var resposta = await EditarAsync(id, campanha.ToJsonString());
            resposta.StatusCode.ShouldBe(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        }

        campanha["dataFim"] = "2026-01-02T00:00:00Z";
        campanha["dataInicio"] = "2026-01-01T00:00:00Z";
        using var recusada = await EditarAsync(id, campanha.ToJsonString());
        recusada.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        using var problema = await recusada.LerJsonAsync();
        problema.RootElement.GetProperty("detail").GetString().ShouldBe("A data de término não pode estar no passado.");
    }

    [Fact]
    public async Task PostEPut_QuandoAceitos_DevemRegistrarQuemFezSemOTexto()
    {
        const string titulo = "Titulo que nao vai para o log";
        var gestorId = new JsonWebToken(_gestor).Subject;
        using var criacao = await api.Cliente.ChamarAsync(
            HttpMethod.Post, ClienteDeCampanhas.Rota, _gestor, ClienteDeCampanhas.CorpoValido(titulo).ToJsonString());
        using var criada = await criacao.LerJsonAsync();
        var id = criada.RootElement.GetProperty("id").GetGuid();
        using var edicao = await EditarAsync(id, ClienteDeCampanhas.CorpoValido(titulo, "Concluida").ToJsonString());
        using var recusada = await EditarAsync(id, ClienteDeCampanhas.CorpoValido(titulo, "ativa").ToJsonString());

        (await LerRegistrosAsync(criacao)).ShouldBe(
            [$"1200 Information Campanha criada: {id}, status Ativa, pelo gestor {gestorId}"]);
        (await LerRegistrosAsync(edicao)).ShouldBe(
            [$"1201 Information Campanha editada: {id}, status Concluida, pelo gestor {gestorId}"]);
        recusada.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await LerRegistrosAsync(recusada)).ShouldBeEmpty();
        api.Logs.Eventos
            .Where(evento => $"{evento.RenderMessage()} {string.Join(' ', evento.Properties)} {evento.Exception}"
                .Contains(titulo, StringComparison.Ordinal))
            .ShouldBeEmpty();
    }

    // Se a gravação levasse só o que mudou, o final teria o título e o início de A com o término de B.
    [Fact]
    public async Task AtualizarAsync_QuandoDuasEdicoesPartemDoMesmoEstado_DeveValerAUltimaPorInteiro()
    {
        var agora = DateTimeOffset.UtcNow;
        var (inicio, termino) = (Utc(2090), Utc(2100));
        var original = Campanha.Criar("Original", "x", inicio, termino, 1000m, StatusCampanha.Ativa, agora);
        await using var contextoA = CriarContexto();
        await using var contextoB = CriarContexto();
        var repositorioA = new CampanhaRepository(contextoA);
        var repositorioB = new CampanhaRepository(contextoB);
        await using var criacao = CriarContexto();
        await new CampanhaRepository(criacao).AdicionarAsync(original, CancellationToken.None);

        var edicaoA = (await repositorioA.ObterPorIdAsync(original.Id, CancellationToken.None)).ShouldNotBeNull();
        var edicaoB = (await repositorioB.ObterPorIdAsync(original.Id, CancellationToken.None)).ShouldNotBeNull();
        edicaoA.Editar("Título de A", "x", Utc(2098), Utc(2099), 1000m, StatusCampanha.Ativa, agora);
        edicaoB.Editar("Original", "x", inicio, Utc(2095), 1000m, StatusCampanha.Ativa, agora);
        await repositorioA.AtualizarAsync(edicaoA, CancellationToken.None);
        await repositorioB.AtualizarAsync(edicaoB, CancellationToken.None);

        await using var leitura = CriarContexto();
        var final = (await new CampanhaRepository(leitura).ObterPorIdAsync(original.Id, CancellationToken.None))
            .ShouldNotBeNull();
        (final.Titulo, final.DataInicio, final.DataFim).ShouldBe(("Original", inicio, Utc(2095)));
    }

    private Task<HttpResponseMessage> EditarAsync(Guid id, string corpo) =>
        api.Cliente.ChamarAsync(HttpMethod.Put, $"{ClienteDeCampanhas.Rota}/{id}", _gestor, corpo);

    /// <summary>Eventos 1200 e 1201 da requisição. O log HTTP é o último dela: depois dele, nada mais falta.</summary>
    private async Task<List<string>> LerRegistrosAsync(HttpResponseMessage resposta)
    {
        var correlationId = resposta.Headers.GetValues("X-Correlation-Id").Single();
        await Esperar.AteAsync(
            () => Task.FromResult(api.Logs.DaRequisicao(correlationId).Any(evento =>
                evento.MessageTemplate.Text.StartsWith("HTTP ", StringComparison.Ordinal))),
            TimeSpan.FromSeconds(10));

        // O Serilog põe aspas em volta de texto ao montar a mensagem.
        return [.. api.Logs.DaRequisicao(correlationId)
            .Select(evento => (Id: LerEventId(evento), Evento: evento))
            .Where(item => item.Id is "1200" or "1201")
            .Select(item => $"{item.Id} {item.Evento.Level} {item.Evento.RenderMessage().Replace("\"", "")}")];
    }

    private static string? LerEventId(LogEvent evento) =>
        evento.Properties.TryGetValue("EventId", out var valor) && valor is StructureValue estrutura
            ? estrutura.Properties.Single(propriedade => propriedade.Name == "Id").Value.ToString()
            : null;

    private async Task<DateTimeOffset> LerCriadoEmAsync(Guid id)
    {
        await using var comando = _banco.CreateCommand("SELECT criado_em FROM campanhas.campanhas WHERE id = @id");
        comando.Parameters.AddWithValue("id", id);
        await using var leitor = await comando.ExecuteReaderAsync();
        (await leitor.ReadAsync()).ShouldBeTrue();
        return leitor.GetFieldValue<DateTimeOffset>(0);
    }

    private async Task DeveListarAsync(string consulta, int pagina, int tamanho, List<string> esperadas)
    {
        using var lista = JsonDocument.Parse(await LerTextoAsync(ClienteDeCampanhas.Rota + consulta));

        lista.RootElement.GetProperty("pagina").GetInt32().ShouldBe(pagina);
        lista.RootElement.GetProperty("tamanhoPagina").GetInt32().ShouldBe(tamanho);
        lista.RootElement.GetProperty("totalItens").GetInt32().ShouldBe(5);
        lista.RootElement.GetProperty("itens").EnumerateArray()
            .Select(item => $"{item.GetProperty("id").GetString()} {item.GetProperty("status").GetString()}")
            .ShouldBe(esperadas);
    }

    private async Task<string> LerTextoAsync(string rota)
    {
        using var resposta = await api.Cliente.ChamarAsync(HttpMethod.Get, rota, _gestor);
        var texto = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.ShouldBe(HttpStatusCode.OK, texto);
        return texto;
    }

    /// <summary>Cada linha da tabela como texto, com todas as colunas, por id.</summary>
    private async Task<Dictionary<Guid, string>> LerLinhasAsync()
    {
        await using var comando = _banco.CreateCommand("SELECT id, campanha::text FROM campanhas.campanhas campanha");
        await using var leitor = await comando.ExecuteReaderAsync();

        var linhas = new Dictionary<Guid, string>();
        while (await leitor.ReadAsync())
            linhas.Add(leitor.GetGuid(0), leitor.GetString(1));

        return linhas;
    }

    private static DateTimeOffset Utc(int ano) => new(ano, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private AppDbContext CriarContexto()
    {
        var builder = new DbContextOptionsBuilder<AppDbContext>();
        AppDbContext.Configurar(builder, api.ConnectionString);
        return new AppDbContext(builder.Options);
    }
}
