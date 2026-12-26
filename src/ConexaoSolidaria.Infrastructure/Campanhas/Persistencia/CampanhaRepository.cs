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
    public Task AtualizarAsync(Campanha campanha, CancellationToken ct)
    {
        contexto.Update(campanha);
        return contexto.SaveChangesAsync(ct);
    }
}
