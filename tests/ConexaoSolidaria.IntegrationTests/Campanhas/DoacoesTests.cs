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

    public async Task InitializeAsync()
    {
        await api.LimparAsync();
        _gestor = await api.Cliente.ObterTokenDeGestorAsync();
    }

    public Task DisposeAsync() => _banco.DisposeAsync().AsTask();

    [Fact]
    public async Task GravarAsync_QuandoOOutboxFalha_NaoDeveGravarADoacao()
    {
        var campanha = await api.Cliente.CriarCampanhaAsync(_gestor);
        await using var contexto = CriarContexto();

        // 65 caracteres não cabem em correlation_id: o insert do outbox falha depois do insert da doação.
        await Should.ThrowAsync<DbUpdateException>(() => GravarAsync(contexto, campanha, new string('x', 65)));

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
