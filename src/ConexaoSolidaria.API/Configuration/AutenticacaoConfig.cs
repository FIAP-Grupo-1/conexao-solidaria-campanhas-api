using System.Text;
using ConexaoSolidaria.Domain.Identidade;
using ConexaoSolidaria.Infrastructure.Identidade.Seguranca;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace ConexaoSolidaria.API.Configuration;

public static class AutenticacaoConfig
{
    public const string PoliticaGestorOng = "GestorOng";
    public const string PoliticaDoador = "Doador";

    /// <summary>
    /// Sem política padrão global: ela transformaria o 404 de rota inexistente em 401. Toda rota da API declara uma
    /// política ou <c>AllowAnonymous</c>, e um teste confere.
    /// </summary>
    public static IServiceCollection AddAutenticacaoConfig(this IServiceCollection services)
    {
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((bearer, jwt) =>
            {
                bearer.MapInboundClaims = false;
                // O motivo da recusa no WWW-Authenticate ajudaria só quem testa tokens forjados.
                bearer.IncludeErrorDetails = false;
                bearer.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = jwt.Value.Issuer,
                    ValidAudience = jwt.Value.Audience,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Value.Key)),
                    ValidateIssuerSigningKey = true,
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    RoleClaimType = "role",
                    NameClaimType = "sub",
                    // Cobre a diferença de relógio entre réplicas; o padrão, de 5 min, é longo demais.
                    ClockSkew = TimeSpan.FromSeconds(30),
                };
            });
        services.AddAuthorizationBuilder()
            .AddPolicy(PoliticaGestorOng, politica => politica.RequireRole(nameof(Papel.GestorONG)))
            .AddPolicy(PoliticaDoador, politica => politica.RequireRole(nameof(Papel.Doador)));

        return services;
    }
}
