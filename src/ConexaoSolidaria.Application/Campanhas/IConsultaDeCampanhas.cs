using ConexaoSolidaria.Application.Compartilhado;

namespace ConexaoSolidaria.Application.Campanhas;

/// <summary>Listas de leitura, projetadas direto na resposta. As mais recentes vêm primeiro.</summary>
public interface IConsultaDeCampanhas
{
    Task<PaginaResponse<CampanhaResponse>> ListarAsync(Paginacao paginacao, CancellationToken ct);

    /// <summary>Só as ativas, com o total que o Worker gravou.</summary>
    Task<PaginaResponse<CampanhaDoPainelResponse>> ListarPainelAsync(Paginacao paginacao, CancellationToken ct);
}
