using System.Net;
using ConexaoSolidaria.IntegrationTests.Infra;

namespace ConexaoSolidaria.IntegrationTests.Observabilidade;

[Collection(MetricasCollection.Nome)]
public sealed class MetricasTests(ApiSemDependencias api)
{
    private const string Contador = "http_server_request_duration_seconds_count";

    [Fact]
    public async Task Get_SemToken_DeveResponderNoFormatoDoPrometheus()
    {
        using var resposta = await api.Cliente.GetAsync("/metrics");

        resposta.StatusCode.ShouldBe(HttpStatusCode.OK);
        resposta.Content.Headers.ContentType!.MediaType.ShouldBe("text/plain");
        (await resposta.Content.ReadAsStringAsync()).ShouldContain("dotnet_process_memory_working_set_bytes");
    }

    [Fact]
    public async Task Get_QuandoARotaTemId_DeveContarPeloModeloENaoPeloId()
    {
        var id = Guid.NewGuid();
        (await api.Cliente.GetAsync($"/api/v1/campanhas/{id}")).Dispose();

        var metricas = await EsperarSerieAsync("GET", "/api/v1/campanhas/{id:guid}", 401);
        metricas.ShouldNotContain(id.ToString());
    }

    [Fact]
    public async Task Get_QuandoOErroVeioDeExcecao_DeveManterARota()
    {
        // Sem banco, a consulta lança. O tratador de exceções limpa a rota: sem ela, não haveria erro por rota.
        using var resposta = await api.Cliente.GetAsync("/api/v1/painel/campanhas");
        ((int)resposta.StatusCode).ShouldBeGreaterThanOrEqualTo(500);

        await EsperarSerieAsync("GET", "/api/v1/painel/campanhas", (int)resposta.StatusCode);
    }

    [Fact]
    public async Task Get_QuandoHouveSondaDeSaude_NaoDeveContarSondaNemColeta()
    {
        (await api.Cliente.GetAsync("/health")).Dispose();
        (await api.Cliente.GetAsync("/health/live")).Dispose();
        (await api.Cliente.GetAsync("/health/ready")).Dispose();
        (await api.Cliente.GetAsync("/metrics")).Dispose();
        (await api.Cliente.GetAsync("/api/v1/campanhas")).Dispose();

        // O ASP.NET registra a raiz do grupo com a barra final.
        var metricas = await EsperarSerieAsync("GET", "/api/v1/campanhas/", 401);
        metricas.ShouldNotContain("http_route=\"/health");
        metricas.ShouldNotContain("http_route=\"/metrics");
    }

    // A resposta do /metrics fica em cache por uma fração de segundo.
    private async Task<string> EsperarSerieAsync(string metodo, string rota, int status)
    {
        var metricas = "";
        await Esperar.AteAsync(
            async () =>
            {
                metricas = await api.Cliente.GetStringAsync("/metrics");
                return metricas.Split('\n').Any(linha =>
                    linha.StartsWith(Contador, StringComparison.Ordinal)
                    && linha.Contains($"http_request_method=\"{metodo}\"", StringComparison.Ordinal)
                    && linha.Contains($"http_response_status_code=\"{status}\"", StringComparison.Ordinal)
                    && linha.Contains($"http_route=\"{rota}\"", StringComparison.Ordinal));
            },
            TimeSpan.FromSeconds(10));
        return metricas;
    }
}
