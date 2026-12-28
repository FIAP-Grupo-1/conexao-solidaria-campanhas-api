using System.Net;
using ConexaoSolidaria.IntegrationTests.Infra;

namespace ConexaoSolidaria.IntegrationTests.Saude;

[Collection(ApiCollection.Nome)]
public sealed class HealthTests(ApiFixture api) : IAsyncLifetime
{
    public Task InitializeAsync() => api.LimparAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Theory]
    [InlineData("/health/live", """{"status":"Healthy","checks":[]}""")]
    [InlineData(
        "/health/ready",
        """{"status":"Healthy","checks":[{"name":"migrations","status":"Healthy"},{"name":"postgresql","status":"Healthy"}]}""")]
    [InlineData(
        "/health",
        """{"status":"Healthy","checks":[{"name":"migrations","status":"Healthy"},{"name":"postgresql","status":"Healthy"}]}""")]
    public async Task Get_QuandoDependenciasNoAr_DeveResponder200ComCorpoExato(string rota, string corpo)
    {
        using var resposta = await api.Cliente.GetAsync(rota);

        resposta.StatusCode.ShouldBe(HttpStatusCode.OK);
        resposta.Content.Headers.ContentType!.MediaType.ShouldBe("application/json");
        (await resposta.Content.ReadAsStringAsync()).ShouldBe(corpo);
    }
}
