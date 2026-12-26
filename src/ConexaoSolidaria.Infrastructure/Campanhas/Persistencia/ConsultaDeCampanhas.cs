using ConexaoSolidaria.Application.Campanhas;
using ConexaoSolidaria.Application.Compartilhado;
using ConexaoSolidaria.Domain.Campanhas;
using ConexaoSolidaria.Infrastructure.Campanhas.Arrecadacao;
using ConexaoSolidaria.Infrastructure.Compartilhado.Persistencia;
using Microsoft.EntityFrameworkCore;

namespace ConexaoSolidaria.Infrastructure.Campanhas.Persistencia;

/// <summary>O id é um UUID v7: em ordem decrescente, as campanhas mais recentes vêm primeiro.</summary>
internal sealed class ConsultaDeCampanhas(AppDbContext contexto) : IConsultaDeCampanhas
{
    public async Task<PaginaResponse<CampanhaResponse>> ListarAsync(Paginacao paginacao, CancellationToken ct)
    {
        var campanhas = contexto.Set<Campanha>().AsNoTracking();

        var itens = await campanhas
            .OrderByDescending(campanha => campanha.Id)
            .Skip(paginacao.Pular)
            .Take(paginacao.TamanhoPagina)
            .Select(campanha => new CampanhaResponse(
                campanha.Id,
                campanha.Titulo,
                campanha.Descricao,
                campanha.DataInicio,
                campanha.DataFim,
                campanha.MetaFinanceira,
                campanha.Status))
            .ToListAsync(ct);

        return new(itens, paginacao.Pagina, paginacao.TamanhoPagina, await campanhas.CountAsync(ct));
    }

    public async Task<PaginaResponse<CampanhaDoPainelResponse>> ListarPainelAsync(
        Paginacao paginacao, CancellationToken ct)
    {
        var ativas = contexto.Set<Campanha>().AsNoTracking()
            .Where(campanha => campanha.Status == StatusCampanha.Ativa);

        // Sem linha em totais_campanha a coluna vem nula: a conversão para decimal? é necessária.
        var itens = await ativas
            .LeftJoin(
                contexto.Set<TotalCampanhaRegistro>(),
                campanha => campanha.Id,
                total => total.CampanhaId,
                (campanha, total) => new { Campanha = campanha, Total = (decimal?)total!.ValorTotal })
            .OrderByDescending(linha => linha.Campanha.Id)
            .Skip(paginacao.Pular)
            .Take(paginacao.TamanhoPagina)
            .Select(linha => new CampanhaDoPainelResponse(
                linha.Campanha.Id, linha.Campanha.Titulo, linha.Campanha.MetaFinanceira, linha.Total ?? 0m))
            .ToListAsync(ct);

        return new(itens, paginacao.Pagina, paginacao.TamanhoPagina, await ativas.CountAsync(ct));
    }
}
