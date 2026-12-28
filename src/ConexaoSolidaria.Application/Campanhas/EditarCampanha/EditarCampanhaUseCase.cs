using ConexaoSolidaria.Domain.Campanhas;
using ConexaoSolidaria.Domain.Campanhas.Excecoes;

namespace ConexaoSolidaria.Application.Campanhas.EditarCampanha;

public sealed class EditarCampanhaUseCase(ICampanhaRepository repositorio, TimeProvider relogio)
{
    public async Task<CampanhaResponse> ExecuteAsync(Guid id, SalvarCampanhaRequest request, CancellationToken ct)
    {
        // Antes de validar: id inexistente é 404, mesmo com campos inválidos.
        var campanha = await repositorio.ObterPorIdAsync(id, ct) ?? throw new CampanhaNaoEncontradaException();

        campanha.Editar(
            request.Titulo,
            request.Descricao,
            request.DataInicio,
            request.DataFim,
            request.MetaFinanceira,
            request.Status,
            relogio.GetUtcNow());

        await repositorio.AtualizarAsync(campanha, ct);

        return CampanhaResponse.De(campanha);
    }
}
