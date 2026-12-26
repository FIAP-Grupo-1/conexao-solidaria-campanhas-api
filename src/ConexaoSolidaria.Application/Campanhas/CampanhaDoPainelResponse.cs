namespace ConexaoSolidaria.Application.Campanhas;

/// <summary>Resposta pública: só o que o painel mostra e o id, que o doador envia ao doar.</summary>
public sealed record CampanhaDoPainelResponse(
    Guid Id, string Titulo, decimal MetaFinanceira, decimal ValorTotalArrecadado);
