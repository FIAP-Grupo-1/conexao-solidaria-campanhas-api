using ConexaoSolidaria.Application.Compartilhado;

namespace ConexaoSolidaria.Application.Campanhas.ListarPainel;

public sealed class ListarPainelUseCase(IConsultaDeCampanhas consulta)
{
    public async Task<PaginaResponse<CampanhaDoPainelResponse>> ExecuteAsync(
        int? pagina, int? tamanhoPagina, CancellationToken ct) =>
        await consulta.ListarPainelAsync(Paginacao.Criar(pagina, tamanhoPagina), ct);
}
