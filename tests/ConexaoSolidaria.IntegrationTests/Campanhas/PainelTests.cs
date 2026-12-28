using System.Net;
using System.Text.Json;
using ConexaoSolidaria.IntegrationTests.Infra;
using Npgsql;

namespace ConexaoSolidaria.IntegrationTests.Campanhas;

/// <summary>O painel é sempre chamado sem token, salvo no teste do token inválido.</summary>
[Collection(ApiCollection.Nome)]
public sealed class PainelTests(ApiFixture api) : IAsyncLifetime
{
    private readonly NpgsqlDataSource _banco = NpgsqlDataSource.Create(api.ConnectionString);
    private string _gestor = "";

    public async Task InitializeAsync()
    {
        await api.LimparAsync();
        _gestor = await api.Cliente.ObterTokenDeGestorAsync();
    }

    public Task DisposeAsync() => _banco.DisposeAsync().AsTask();

    [Fact]
    public async Task Get_QuandoHaVariosStatus_DeveMostrarSoAsAtivasComOsQuatroCampos()
    {
        var ativa = await CriarAsync("Ativa");
        await CriarAsync("Concluida");
        await CriarAsync("Cancelada");

        using var painel = await LerPainelAsync();

        painel.RootElement.GetProperty("totalItens").GetInt32().ShouldBe(1);
        var item = painel.RootElement.GetProperty("itens").EnumerateArray().ShouldHaveSingleItem();
        item.EnumerateObject().Select(campo => campo.Name)
            .ShouldBe(["id", "titulo", "metaFinanceira", "valorTotalArrecadado"]);
        item.GetProperty("id").GetGuid().ShouldBe(ativa);
        item.GetProperty("titulo").GetString().ShouldBe("Campanha de teste");
        item.GetProperty("metaFinanceira").GetDecimal().ShouldBe(1000m);
        item.GetProperty("valorTotalArrecadado").GetDecimal().ShouldBe(0m);
    }

    [Theory]
    [InlineData("Concluida")]
    [InlineData("Cancelada")]
    public async Task Get_QuandoStatusMuda_DeveSumirEVoltarAoReabrir(string status)
    {
        var id = await CriarAsync("Ativa");

        await MudarStatusAsync(id, status);
        (await ListarTotaisAsync()).ShouldBeEmpty();

        await MudarStatusAsync(id, "Ativa");
        (await ListarTotaisAsync()).Keys.ShouldBe([id]);
    }

    [Fact]
    public async Task Get_QuandoOWorkerGravaDoacoes_DeveMostrarOTotalSoDaquelaCampanha()
    {
        var (comDoacao, semDoacao) = (await CriarAsync("Ativa"), await CriarAsync("Ativa"));

        await _banco.RegistrarDoacaoAsync(Guid.NewGuid(), comDoacao, 100.25m);
        await DeveTerTotaisAsync(100.25m);

        await _banco.RegistrarDoacaoAsync(Guid.NewGuid(), comDoacao, 50.00m);
        await DeveTerTotaisAsync(150.25m);

        async Task DeveTerTotaisAsync(decimal total) =>
            (await ListarTotaisAsync()).ShouldBe(
                new Dictionary<Guid, decimal> { [comDoacao] = total, [semDoacao] = 0m }, ignoreOrder: true);
    }

    [Fact]
    public async Task Get_QuandoAtivaVencidaOuAindaNaoIniciada_DeveMostrar()
    {
        var vencida = await _banco.InserirCampanhaVencidaAsync();
        var corpo = ClienteDeCampanhas.CorpoValido();
        corpo["dataInicio"] = "2099-01-01T00:00:00Z";
        var naoIniciada = await api.Cliente.CriarCampanhaAsync(_gestor, corpo);

        (await ListarTotaisAsync()).Keys.ShouldBe([vencida, naoIniciada], ignoreOrder: true);
    }

    [Fact]
    public async Task Get_QuandoHaVariasPaginas_DeveManterAOrdemETotal()
    {
        var totais = new Dictionary<Guid, decimal>();
        for (var numero = 1; numero <= 5; numero++)
        {
            var id = await CriarAsync("Ativa");
            totais[id] = numero;
            await _banco.RegistrarDoacaoAsync(Guid.NewGuid(), id, numero);
        }

        var lidos = new List<(Guid Id, decimal Total)>();
        for (var pagina = 1; pagina <= 3; pagina++)
        {
            using var painel = await LerPainelAsync($"?pagina={pagina}&tamanhoPagina=2");
            painel.RootElement.GetProperty("totalItens").GetInt32().ShouldBe(5);
            lidos.AddRange(LerItens(painel));
        }

        // Pelo id, não pela ordem de criação: o UUID v7 só ordena por milissegundo.
        lidos.ShouldBe(totais
            .OrderByDescending(item => item.Key.ToString(), StringComparer.Ordinal)
            .Select(item => (item.Key, item.Value)));
    }

    [Fact]
    public async Task Get_QuandoTokenInvalido_DeveResponder200()
    {
        using var resposta = await api.Cliente.ChamarAsync(
            HttpMethod.Get, ClienteDeCampanhas.RotaDoPainel, token: "abc");

        resposta.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    private static IEnumerable<(Guid Id, decimal Total)> LerItens(JsonDocument painel) =>
        painel.RootElement.GetProperty("itens").EnumerateArray().Select(item =>
            (item.GetProperty("id").GetGuid(), item.GetProperty("valorTotalArrecadado").GetDecimal()));

    private Task<Guid> CriarAsync(string status) =>
        api.Cliente.CriarCampanhaAsync(_gestor, ClienteDeCampanhas.CorpoValido(status: status));

    private async Task MudarStatusAsync(Guid id, string status)
    {
        using var resposta = await api.Cliente.ChamarAsync(
            HttpMethod.Put,
            $"{ClienteDeCampanhas.Rota}/{id}",
            _gestor,
            ClienteDeCampanhas.CorpoValido(status: status).ToJsonString());
        resposta.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    private async Task<Dictionary<Guid, decimal>> ListarTotaisAsync()
    {
        using var painel = await LerPainelAsync();
        return LerItens(painel).ToDictionary(item => item.Id, item => item.Total);
    }

    private async Task<JsonDocument> LerPainelAsync(string consulta = "")
    {
        using var resposta = await api.Cliente.ChamarAsync(
            HttpMethod.Get, ClienteDeCampanhas.RotaDoPainel + consulta, token: null);
        resposta.StatusCode.ShouldBe(HttpStatusCode.OK);
        return await resposta.LerJsonAsync();
    }
}
