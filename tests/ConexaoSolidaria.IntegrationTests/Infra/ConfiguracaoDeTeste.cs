using System.Security.Cryptography;
using Microsoft.AspNetCore.Hosting;

namespace ConexaoSolidaria.IntegrationTests.Infra;

/// <summary>Configuração de identidade que toda API de teste precisa para subir. Os segredos são gerados por processo.</summary>
public static class ConfiguracaoDeTeste
{
    public const string GestorEmail = "gestor@example.com";

    public static string GestorPassword { get; } = Guid.NewGuid().ToString("N");

    public static string JwtKey { get; } = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));

    /// <summary>
    /// O limite padrão é alto porque, no servidor de teste, todas as chamadas dividem um contador só. Com nulo, o limite
    /// não é definido e vale o do <c>appsettings.json</c>.
    /// </summary>
    public static IWebHostBuilder UsarIdentidade(this IWebHostBuilder builder, int? limitePorMinuto = 1_000_000)
    {
        builder
            .UseSetting("Jwt:Key", JwtKey)
            .UseSetting("Seed:GestorEmail", GestorEmail)
            .UseSetting("Seed:GestorPassword", GestorPassword);

        return limitePorMinuto is { } limite
            ? builder.UseSetting("RateLimiting:AuthPermitLimit", limite.ToString())
            : builder;
    }
}
