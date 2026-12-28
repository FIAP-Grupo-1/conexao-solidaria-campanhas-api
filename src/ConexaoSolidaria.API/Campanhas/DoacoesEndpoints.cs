using System.Security.Claims;
using ConexaoSolidaria.API.Configuration;
using ConexaoSolidaria.Application.Campanhas.RegistrarDoacao;
using Microsoft.AspNetCore.Http.HttpResults;

namespace ConexaoSolidaria.API.Campanhas;

public static class DoacoesEndpoints
{
    public static WebApplication MapDoacoesEndpoints(this WebApplication app)
    {
        // Sem limite de requisições: por IP, no Kubernetes, um doador bloquearia os outros.
        app.MapGroup("/api/v1/doacoes")
            .WithTags("Doações")
            .RequireAuthorization(AutenticacaoConfig.PoliticaDoador)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .MapPost("", RegistrarAsync)
            .WithName("RegistrarDoacao")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        return app;
    }

    // 202: o total só muda quando o Worker processar o evento.
    private static async Task<Accepted<DoacaoResponse>> RegistrarAsync(
        RegistrarDoacaoRequest request,
        RegistrarDoacaoUseCase casoDeUso,
        RegistroDeDoacoes registro,
        ClaimsPrincipal doador,
        HttpContext contexto,
        CancellationToken ct)
    {
        // O token é assinado pela API, que sempre põe o id do usuário no sub.
        var doadorId = Guid.Parse(doador.FindFirstValue("sub")!);
        var correlationId = (string)contexto.Items[CorrelationIdMiddleware.ItemKey]!;

        var doacao = await casoDeUso.ExecuteAsync(request, doadorId, correlationId, ct);
        registro.Aceita(doacao.Id, doacao.IdCampanha, doadorId);
        return TypedResults.Accepted((string?)null, doacao);
    }
}
