using ConexaoSolidaria.Domain.Campanhas;

namespace ConexaoSolidaria.Application.Campanhas;

/// <summary>Corpo de criar e de editar. Os campos são anuláveis para a ausência virar 400 do domínio.</summary>
public sealed record SalvarCampanhaRequest(
    string? Titulo,
    string? Descricao,
    DateTimeOffset? DataInicio,
    DateTimeOffset? DataFim,
    decimal? MetaFinanceira,
    StatusCampanha? Status);
