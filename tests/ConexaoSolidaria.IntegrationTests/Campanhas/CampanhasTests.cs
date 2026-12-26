using ConexaoSolidaria.Domain.Campanhas;
using ConexaoSolidaria.Infrastructure.Campanhas.Persistencia;
using ConexaoSolidaria.Infrastructure.Compartilhado.Persistencia;
using ConexaoSolidaria.IntegrationTests.Infra;
using Microsoft.EntityFrameworkCore;

namespace ConexaoSolidaria.IntegrationTests.Campanhas;

[Collection(ApiCollection.Nome)]
public sealed class CampanhasTests(ApiFixture api) : IAsyncLifetime
{
    public Task InitializeAsync() => api.LimparAsync();

    public Task DisposeAsync() => Task.CompletedTask;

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

    private static DateTimeOffset Utc(int ano) => new(ano, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private AppDbContext CriarContexto()
    {
        var builder = new DbContextOptionsBuilder<AppDbContext>();
        AppDbContext.Configurar(builder, api.ConnectionString);
        return new AppDbContext(builder.Options);
    }
}
