namespace ConexaoSolidaria.Application.Compartilhado;

public sealed record PaginaResponse<T>(IReadOnlyList<T> Itens, int Pagina, int TamanhoPagina, int TotalItens);
