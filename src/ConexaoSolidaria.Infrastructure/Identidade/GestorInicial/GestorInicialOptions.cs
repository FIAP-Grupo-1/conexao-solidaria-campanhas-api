namespace ConexaoSolidaria.Infrastructure.Identidade.GestorInicial;

public sealed class GestorInicialOptions
{
    public const string SectionName = "Seed";

    public string GestorEmail { get; init; } = "";
    public string GestorPassword { get; init; } = "";
}
