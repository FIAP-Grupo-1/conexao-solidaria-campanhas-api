using ConexaoSolidaria.Domain.Campanhas;

namespace ConexaoSolidaria.Application.Campanhas.CriarCampanha;

public sealed class CriarCampanhaUseCase(ICampanhaRepository repositorio, TimeProvider relogio)
{
    public async Task<CampanhaResponse> ExecuteAsync(SalvarCampanhaRequest request, CancellationToken ct)
    {
        var campanha = Campanha.Criar(
            request.Titulo,
            request.Descricao,
            request.DataInicio,
            request.DataFim,
            request.MetaFinanceira,
            request.Status,
            relogio.GetUtcNow());

        await repositorio.AdicionarAsync(campanha, ct);

        return CampanhaResponse.De(campanha);
    }
}
