using ConexaoSolidaria.Application.Campanhas;
using ConexaoSolidaria.Application.Campanhas.ListarPainel;
using ConexaoSolidaria.Application.Compartilhado;
using Microsoft.AspNetCore.Http.HttpResults;

namespace ConexaoSolidaria.API.Campanhas;

public static class PainelEndpoints
{
    public static WebApplication MapPainelEndpoints(this WebApplication app)
    {
        // Sem limite de requisições: no Kubernetes todos chegam pelo mesmo IP, e um visitante bloquearia os outros.
        app.MapGroup("/api/v1/painel")
            .WithTags("Painel")
            .MapGet("/campanhas", ListarAsync)
            .WithName("ListarPainel")
            .AllowAnonymous()
            .ProducesProblem(StatusCodes.Status400BadRequest);

        return app;
    }

    private static async Task<Ok<PaginaResponse<CampanhaDoPainelResponse>>> ListarAsync(
        int? pagina, int? tamanhoPagina, ListarPainelUseCase casoDeUso, CancellationToken ct) =>
        TypedResults.Ok(await casoDeUso.ExecuteAsync(pagina, tamanhoPagina, ct));
}
