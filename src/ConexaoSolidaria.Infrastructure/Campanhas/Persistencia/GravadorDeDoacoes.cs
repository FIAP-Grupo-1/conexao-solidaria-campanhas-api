using ConexaoSolidaria.Application.Campanhas.Eventos;
using ConexaoSolidaria.Application.Campanhas.RegistrarDoacao;
using ConexaoSolidaria.Domain.Campanhas;
using ConexaoSolidaria.Infrastructure.Campanhas.Outbox;
using ConexaoSolidaria.Infrastructure.Compartilhado.Persistencia;
using Microsoft.EntityFrameworkCore;

namespace ConexaoSolidaria.Infrastructure.Campanhas.Persistencia;

internal sealed class GravadorDeDoacoes(AppDbContext contexto) : IGravadorDeDoacoes
{
    public async Task<Doacao> GravarAsync(
        Guid campanhaId, Func<Campanha?, Doacao> receber, string correlationId, CancellationToken ct)
    {
        await using var transacao = await contexto.Database.BeginTransactionAsync(ct);

        // FOR SHARE: a edição espera a doação e a doação espera a edição, mas duas doações não se esperam.
        var linhas = await contexto.Set<Campanha>()
            .FromSql($"SELECT * FROM campanhas.campanhas WHERE id = {campanhaId} FOR SHARE")
            .AsNoTracking()
            .ToListAsync(ct);

        var doacao = receber(linhas.SingleOrDefault());
        contexto.Add(doacao);
        contexto.Add(OutboxRegistro.De(DoacaoRecebidaEvent.De(doacao), correlationId));
        await contexto.SaveChangesAsync(ct);

        await transacao.CommitAsync(ct);
        return doacao;
    }
}
