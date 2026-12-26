namespace ConexaoSolidaria.Domain.Campanhas;

/// <summary>O nome de cada valor é gravado no banco e no JSON: renomear quebra os dois.</summary>
public enum StatusCampanha
{
    Ativa,
    Concluida,
    Cancelada,
}
