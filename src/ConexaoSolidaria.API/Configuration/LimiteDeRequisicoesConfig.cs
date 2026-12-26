using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace ConexaoSolidaria.API.Configuration;

/// <summary>Limite por IP para login e cadastro, que custam um BCrypt por chamada. Um contador só para as duas rotas.</summary>
public static class LimiteDeRequisicoesConfig
{
    public const string Politica = "autenticacao";

    private const string Chave = "RateLimiting:AuthPermitLimit";
    private const int LimitePadrao = 20;

    public static IServiceCollection AddLimiteDeRequisicoes(this IServiceCollection services, IConfiguration configuration)
    {
        var limite = LerLimite(configuration);

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = InformarEsperaAsync;
            // IP da conexão, sem ler X-Forwarded-For: confiar no cabeçalho permitiria burlar o limite.
            options.AddPolicy(Politica, contexto => RateLimitPartition.GetFixedWindowLimiter(
                contexto.Connection.RemoteIpAddress?.ToString() ?? "sem-ip",
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = limite,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0,
                }));
        });

        return services;
    }

    private static int LerLimite(IConfiguration configuration)
    {
        var valor = configuration[Chave];
        if (valor is null)
            return LimitePadrao;

        // NumberStyles.None recusa sinal, espaço e decimal.
        return int.TryParse(valor, NumberStyles.None, CultureInfo.InvariantCulture, out var limite) && limite >= 1
            ? limite
            : throw new InvalidOperationException(
                "Configuração inválida: a variável de ambiente RateLimiting__AuthPermitLimit deve ser um número inteiro maior ou igual a 1.");
    }

    private static ValueTask InformarEsperaAsync(OnRejectedContext contexto, CancellationToken ct)
    {
        if (contexto.Lease.TryGetMetadata(MetadataName.RetryAfter, out var espera))
        {
            var segundos = Math.Max(1, (int)Math.Ceiling(espera.TotalSeconds));
            contexto.HttpContext.Response.Headers.RetryAfter = segundos.ToString(CultureInfo.InvariantCulture);
        }

        return ValueTask.CompletedTask;
    }
}
