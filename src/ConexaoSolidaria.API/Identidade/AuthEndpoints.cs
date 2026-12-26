using ConexaoSolidaria.API.Configuration;
using ConexaoSolidaria.Application.Identidade.Login;
using Microsoft.AspNetCore.Http.HttpResults;

namespace ConexaoSolidaria.API.Identidade;

public static class AuthEndpoints
{
    public static WebApplication MapAuthEndpoints(this WebApplication app)
    {
        app.MapGroup("/api/v1/auth")
            .WithTags("Autenticação")
            .MapPost("/login", EntrarAsync)
            .WithName("Login")
            .AllowAnonymous()
            .RequireRateLimiting(LimiteDeRequisicoesConfig.Politica)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);

        return app;
    }

    private static async Task<Ok<LoginResponse>> EntrarAsync(
        LoginRequest request, LoginUseCase casoDeUso, CancellationToken ct) =>
        TypedResults.Ok(await casoDeUso.ExecuteAsync(request, ct));
}
