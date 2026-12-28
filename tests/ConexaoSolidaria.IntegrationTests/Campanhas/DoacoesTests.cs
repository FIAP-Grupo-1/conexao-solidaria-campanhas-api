using System.Net;
using System.Text.Json;
using ConexaoSolidaria.Domain.Campanhas;
using ConexaoSolidaria.Infrastructure.Campanhas.Persistencia;
using ConexaoSolidaria.Infrastructure.Compartilhado.Persistencia;
using ConexaoSolidaria.IntegrationTests.Infra;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;

namespace ConexaoSolidaria.IntegrationTests.Campanhas;

[Collection(ApiCollection.Nome)]
public sealed class DoacoesTests(ApiFixture api) : IAsyncLifetime
{
    private readonly NpgsqlDataSource _banco = NpgsqlDataSource.Create(api.ConnectionString);
    private string _gestor = "";
    private string _doador = "";

    /// <summary>Campos trocados no corpo válido da campanha e motivo da recusa.</summary>
    public static TheoryData<string, string> CampanhasQueNaoRecebem => new()
    {
        { """{"status":"Concluida"}""", "A campanha não está ativa e não recebe doações." },
        { """{"status":"Cancelada"}""", "A campanha não está ativa e não recebe doações." },
        { """{"dataInicio":"2099-01-01T00:00:00Z"}""", "A campanha ainda não começou e não recebe doações." },
    };

    public async Task InitializeAsync()
    {
        await api.LimparAsync();
        _gestor = await api.Cliente.ObterTokenDeGestorAsync();
        _doador = await api.Cliente.ObterTokenDeDoadorAsync();
    }

    public Task DisposeAsync() => _banco.DisposeAsync().AsTask();

    [Fact]
    public async Task Post_QuandoSemTokenOuDeGestor_DeveRecusarSemGravar()
    {
        var campanha = await api.Cliente.CriarCampanhaAsync(_gestor);

        using var semToken = await api.Cliente.DoarAsync(token: null, campanha);
        using var deGestor = await api.Cliente.DoarAsync(_gestor, campanha);

        semToken.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        deGestor.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        await NadaDeveTerSidoGravadoAsync();
    }

    [Theory]
    [MemberData(nameof(CampanhasQueNaoRecebem))]
    public async Task Post_QuandoCampanhaNaoRecebe_DeveResponder422SemGravar(string campos, string detalhe)
    {
        var corpo = ClienteDeCampanhas.CorpoValido();
        using (var trocas = JsonDocument.Parse(campos))
        {
            foreach (var campo in trocas.RootElement.EnumerateObject())
                corpo[campo.Name] = campo.Value.GetString();
        }

        var campanha = await api.Cliente.CriarCampanhaAsync(_gestor, corpo);

        await DeveRecusarSemGravarAsync(campanha, HttpStatusCode.UnprocessableEntity, detalhe);
    }

    [Fact]
    public async Task Post_QuandoCampanhaVencida_DeveResponder422SemGravar() =>
        await DeveRecusarSemGravarAsync(
            await _banco.InserirCampanhaVencidaAsync(),
            HttpStatusCode.UnprocessableEntity,
            "O prazo para doar a esta campanha já terminou.");

    [Theory]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    [InlineData("c2a7f6de-91b4-4a3b-bb1e-1d2f3a4b5c33")]
    public Task Post_QuandoCampanhaNaoExiste_DeveResponder404SemGravar(string campanha) =>
        DeveRecusarSemGravarAsync(Guid.Parse(campanha), HttpStatusCode.NotFound, "Campanha não encontrada.");

    // A meta do corpo válido é 1000: a maior doação também prova que passar da meta não recusa.
    [Theory]
    [InlineData("0.01", "0.01")]
    [InlineData("999999999.99", "999999999.99")]
    [InlineData("150.000", "150.00")]
    [InlineData("\"10\"", "10.00")]
    public async Task Post_QuandoValorAceito_DeveGravarComDuasCasas(string enviado, string esperado)
    {
        var campanha = await api.Cliente.CriarCampanhaAsync(_gestor);

        using var resposta = await api.Cliente.DoarAsync(_doador, campanha, enviado);

        resposta.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        using var corpo = await resposta.LerJsonAsync();
        corpo.RootElement.GetProperty("valorDoacao").GetRawText().ShouldBe(esperado);
        (await _banco.ContarAsync($"SELECT count(*) FROM campanhas.doacoes WHERE valor = {esperado}")).ShouldBe(1);
    }

    [Fact]
    public async Task GravarAsync_QuandoOOutboxFalha_NaoDeveGravarADoacao()
    {
        var campanha = await api.Cliente.CriarCampanhaAsync(_gestor);
        await using var contexto = CriarContexto();

        // 65 caracteres não cabem em correlation_id: o insert do outbox falha depois do insert da doação.
        await Should.ThrowAsync<DbUpdateException>(() => GravarAsync(contexto, campanha, new string('x', 65)));

        await NadaDeveTerSidoGravadoAsync();
    }

    private async Task DeveRecusarSemGravarAsync(Guid campanha, HttpStatusCode status, string detalhe)
    {
        using var resposta = await api.Cliente.DoarAsync(_doador, campanha);

        resposta.StatusCode.ShouldBe(status);
        using var problema = await resposta.LerJsonAsync();
        problema.RootElement.GetProperty("detail").GetString().ShouldBe(detalhe);
        await NadaDeveTerSidoGravadoAsync();
    }

    // Sem linha no outbox, nada chega ao broker: só o publicador fala com ele.
    private async Task NadaDeveTerSidoGravadoAsync()
    {
        (await _banco.ContarAsync(BancoDeDoacoes.ContarDoacoes)).ShouldBe(0);
        (await _banco.ContarAsync(BancoDeDoacoes.ContarOutbox)).ShouldBe(0);
    }

    private AppDbContext CriarContexto(params IInterceptor[] interceptadores)
    {
        var opcoes = new DbContextOptionsBuilder<AppDbContext>().AddInterceptors(interceptadores);
        AppDbContext.Configurar(opcoes, api.ConnectionString);
        return new(((DbContextOptionsBuilder<AppDbContext>)opcoes).Options);
    }

    private static Task<Doacao> GravarAsync(AppDbContext contexto, Guid campanha, string correlationId) =>
        new GravadorDeDoacoes(contexto).GravarAsync(
            campanha,
            lida => lida!.ReceberDoacao(Guid.NewGuid(), ValorDaDoacao.Criar(10m), TimeProvider.System.GetUtcNow()),
            correlationId,
            CancellationToken.None);
}
