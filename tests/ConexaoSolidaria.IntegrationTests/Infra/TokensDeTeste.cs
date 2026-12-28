using System.Text;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace ConexaoSolidaria.IntegrationTests.Infra;

/// <summary>
/// Token assinado no teste, para a API sem banco, que não tem login. Só para recusas anteriores ao banco: 200, 401 e 403 são
/// provados com o login real.
/// </summary>
public static class TokensDeTeste
{
    public static string DeGestor() => De("GestorONG");

    public static string DeDoador() => De("Doador");

    private static string De(string papel) => new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
    {
        Issuer = "conexao-solidaria",
        Audience = "conexao-solidaria-api",
        Expires = DateTime.UtcNow.AddHours(1),
        Claims = new Dictionary<string, object> { ["sub"] = Guid.NewGuid().ToString(), ["role"] = papel },
        SigningCredentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(ConfiguracaoDeTeste.JwtKey)), SecurityAlgorithms.HmacSha256),
    });
}
