using System.Text.RegularExpressions;
using Serilog.Context;

namespace ConexaoSolidaria.API.Configuration;

/// <summary>Aceita ou gera o id de correlação e o leva para o log, o ProblemDetails e a resposta.</summary>
public sealed partial class CorrelationIdMiddleware(RequestDelegate next)
{
    public const string HeaderName = "X-Correlation-Id";
    public const string ItemKey = "CorrelationId";

    public async Task InvokeAsync(HttpContext context)
    {
        // Cabeçalho repetido chega unido por vírgula, que o formato não aceita.
        var correlationId = Resolver(context.Request.Headers[HeaderName].ToString());
        context.Items[ItemKey] = correlationId;

        // OnStarting porque o tratador de exceções limpa os cabeçalhos já escritos.
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[HeaderName] = correlationId;
            return Task.CompletedTask;
        });

        using (LogContext.PushProperty(ItemKey, correlationId))
        {
            await next(context);
        }
    }

    internal static string Resolver(string? recebido) =>
        recebido is not null && FormatoAceito().IsMatch(recebido) ? recebido : Guid.NewGuid().ToString();

    // \z em vez de $: o $ aceitaria uma quebra de linha no fim e permitiria injeção em log.
    [GeneratedRegex(@"^[A-Za-z0-9._-]{1,64}\z", RegexOptions.CultureInvariant)]
    private static partial Regex FormatoAceito();
}
