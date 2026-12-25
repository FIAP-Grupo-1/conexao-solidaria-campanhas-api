using Microsoft.AspNetCore.Http.Json;
using Microsoft.Extensions.Options;

namespace ConexaoSolidaria.API.Configuration;

/// <summary>
/// Reserva para quando o Accept não admite JSON: o escritor padrão recusa a requisição e o erro sairia em texto puro ou
/// sem corpo. Deve ser registrado depois do AddProblemDetails, para o padrão continuar tendo a preferência.
/// </summary>
internal sealed class ProblemDetailsJsonWriter(
    IOptions<ProblemDetailsOptions> opcoes,
    IOptions<JsonOptions> json) : IProblemDetailsWriter
{
    public bool CanWrite(ProblemDetailsContext context) => true;

    public ValueTask WriteAsync(ProblemDetailsContext context)
    {
        // Só o construtor interessa: ele preenche o título e o type padrão do status.
        _ = TypedResults.Problem(context.ProblemDetails);
        opcoes.Value.CustomizeProblemDetails?.Invoke(context);

        return new ValueTask(context.HttpContext.Response.WriteAsJsonAsync(
            context.ProblemDetails,
            context.ProblemDetails.GetType(),
            json.Value.SerializerOptions,
            "application/problem+json",
            context.HttpContext.RequestAborted));
    }
}
