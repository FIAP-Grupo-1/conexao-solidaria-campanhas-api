using ConexaoSolidaria.Domain.Campanhas;
using ConexaoSolidaria.Domain.Campanhas.Excecoes;

namespace ConexaoSolidaria.Application.Campanhas.ObterCampanha;

public sealed class ObterCampanhaUseCase(ICampanhaRepository repositorio)
{
    public async Task<CampanhaResponse> ExecuteAsync(Guid id, CancellationToken ct) =>
        CampanhaResponse.De(
            await repositorio.ObterPorIdAsync(id, ct) ?? throw new CampanhaNaoEncontradaException());
}
