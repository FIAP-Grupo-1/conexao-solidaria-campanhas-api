using ConexaoSolidaria.API.Configuration;
using ConexaoSolidaria.Application.Identidade.CadastrarDoador;
using Microsoft.AspNetCore.Http.HttpResults;

namespace ConexaoSolidaria.API.Identidade;

public static class DoadoresEndpoints
{
    public static WebApplication MapDoadoresEndpoints(this WebApplication app)
    {
        app.MapGroup("/api/v1/doadores")
            .WithTags("Doadores")
            .MapPost("", CadastrarAsync)
            .WithName("CadastrarDoador")
            .AllowAnonymous()
            .RequireRateLimiting(LimiteDeRequisicoesConfig.Politica)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);

        return app;
    }

    // Sem Location: não há rota de consulta de doador.
    private static async Task<Created<CadastrarDoadorResponse>> CadastrarAsync(
        CadastrarDoadorRequest request, CadastrarDoadorUseCase casoDeUso, CancellationToken ct) =>
        TypedResults.Created((string?)null, await casoDeUso.ExecuteAsync(request, ct));
}
