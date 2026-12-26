namespace ConexaoSolidaria.Infrastructure.Identidade.Seguranca;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    public string Key { get; init; } = "";
    public string Issuer { get; init; } = "conexao-solidaria";
    public string Audience { get; init; } = "conexao-solidaria-api";
    public int ExpirationMinutes { get; init; } = 60;
}
