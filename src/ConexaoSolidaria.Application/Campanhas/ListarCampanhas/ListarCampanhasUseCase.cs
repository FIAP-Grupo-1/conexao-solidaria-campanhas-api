using ConexaoSolidaria.Application.Compartilhado;

namespace ConexaoSolidaria.Application.Campanhas.ListarCampanhas;

public sealed class ListarCampanhasUseCase(IConsultaDeCampanhas consulta)
{
    public async Task<PaginaResponse<CampanhaResponse>> ExecuteAsync(
        int? pagina, int? tamanhoPagina, CancellationToken ct) =>
        await consulta.ListarAsync(Paginacao.Criar(pagina, tamanhoPagina), ct);
}
