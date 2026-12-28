using System.Security.Claims;
using ConexaoSolidaria.API.Configuration;
using ConexaoSolidaria.Application.Campanhas;
using ConexaoSolidaria.Application.Campanhas.CriarCampanha;
using ConexaoSolidaria.Application.Campanhas.EditarCampanha;
using ConexaoSolidaria.Application.Campanhas.ListarCampanhas;
using ConexaoSolidaria.Application.Campanhas.ObterCampanha;
using ConexaoSolidaria.Application.Compartilhado;
using Microsoft.AspNetCore.Http.HttpResults;

namespace ConexaoSolidaria.API.Campanhas;

public static class CampanhasEndpoints
{
    private const string Rota = "/api/v1/campanhas";

    public static WebApplication MapCampanhasEndpoints(this WebApplication app)
    {
        // A política fica no grupo: uma rota nova aqui já nasce restrita ao gestor.
        var grupo = app.MapGroup(Rota)
            .WithTags("Campanhas")
            .RequireAuthorization(AutenticacaoConfig.PoliticaGestorOng)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        grupo.MapPost("", CriarAsync)
            .WithName("CriarCampanha")
            .ProducesProblem(StatusCodes.Status400BadRequest);
        grupo.MapPut("/{id:guid}", EditarAsync)
            .WithName("EditarCampanha")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);
        grupo.MapGet("", ListarAsync)
            .WithName("ListarCampanhas")
            .ProducesProblem(StatusCodes.Status400BadRequest);
        grupo.MapGet("/{id:guid}", ObterAsync)
            .WithName("ObterCampanha")
            .ProducesProblem(StatusCodes.Status404NotFound);

        return app;
    }

    private static async Task<Created<CampanhaResponse>> CriarAsync(
        SalvarCampanhaRequest request,
        CriarCampanhaUseCase casoDeUso,
        RegistroDeCampanhas registro,
        ClaimsPrincipal gestor,
        CancellationToken ct)
    {
        var campanha = await casoDeUso.ExecuteAsync(request, ct);
        registro.Criada(campanha.Id, campanha.Status, gestor.FindFirstValue("sub"));
        return TypedResults.Created($"{Rota}/{campanha.Id}", campanha);
    }

    private static async Task<Ok<CampanhaResponse>> EditarAsync(
        Guid id,
        SalvarCampanhaRequest request,
        EditarCampanhaUseCase casoDeUso,
        RegistroDeCampanhas registro,
        ClaimsPrincipal gestor,
        CancellationToken ct)
    {
        var campanha = await casoDeUso.ExecuteAsync(id, request, ct);
        registro.Editada(campanha.Id, campanha.Status, gestor.FindFirstValue("sub"));
        return TypedResults.Ok(campanha);
    }

    private static async Task<Ok<PaginaResponse<CampanhaResponse>>> ListarAsync(
        int? pagina, int? tamanhoPagina, ListarCampanhasUseCase casoDeUso, CancellationToken ct) =>
        TypedResults.Ok(await casoDeUso.ExecuteAsync(pagina, tamanhoPagina, ct));

    private static async Task<Ok<CampanhaResponse>> ObterAsync(
        Guid id, ObterCampanhaUseCase casoDeUso, CancellationToken ct) =>
        TypedResults.Ok(await casoDeUso.ExecuteAsync(id, ct));
}
