using ConexaoSolidaria.Domain.Campanhas;
using ConexaoSolidaria.Infrastructure.Compartilhado.Persistencia;
using Microsoft.EntityFrameworkCore;

namespace ConexaoSolidaria.Infrastructure.Campanhas.Persistencia;

internal sealed class CampanhaRepository(AppDbContext contexto) : ICampanhaRepository
{
    public Task<Campanha?> ObterPorIdAsync(Guid id, CancellationToken ct) =>
        contexto.Set<Campanha>().AsNoTracking().SingleOrDefaultAsync(campanha => campanha.Id == id, ct);

    public Task AdicionarAsync(Campanha campanha, CancellationToken ct)
    {
        contexto.Add(campanha);
        return contexto.SaveChangesAsync(ct);
    }

    // Update marca todas as colunas. Gravar só o que mudou misturaria duas edições simultâneas num estado que ninguém pediu.
    public async Task AtualizarAsync(Campanha campanha, CancellationToken ct)
    {
        await using var transacao = await contexto.Database.BeginTransactionAsync(ct);
        // Fila justa: sem isto, doações seguidas (FOR SHARE) adiam a edição sem fim.
        await contexto.Database.ExecuteSqlAsync($"LOCK TABLE campanhas.campanhas IN EXCLUSIVE MODE", ct);
        contexto.Update(campanha);
        await contexto.SaveChangesAsync(ct);
        await transacao.CommitAsync(ct);
    }
}
