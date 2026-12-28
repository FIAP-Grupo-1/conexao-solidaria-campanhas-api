namespace ConexaoSolidaria.API.Configuration;

public static class ErrosConfig
{
    private const string DetalheMuitasRequisicoes =
        "Muitas requisições em pouco tempo. Aguarde os segundos indicados no cabeçalho Retry-After e tente de novo.";

    public static IServiceCollection AddErros(this IServiceCollection services)
    {
        // Corpo malformado segue o mesmo caminho das demais falhas em todos os ambientes.
        services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = true);
        services.AddExceptionHandler<GlobalExceptionHandler>();
        services.AddProblemDetails(options => options.CustomizeProblemDetails = Personalizar);
        services.AddSingleton<IProblemDetailsWriter, ProblemDetailsJsonWriter>();
        return services;
    }

    private static void Personalizar(ProblemDetailsContext context)
    {
        var problema = context.ProblemDetails;
        problema.Title = ObterTitulo(problema.Status) ?? problema.Title;
        if (problema.Status == StatusCodes.Status429TooManyRequests)
            problema.Detail ??= DetalheMuitasRequisicoes;

        problema.Extensions["correlationId"] = context.HttpContext.Items[CorrelationIdMiddleware.ItemKey];
    }

    // Status fora da lista mantém o título padrão do ASP.NET.
    private static string? ObterTitulo(int? status) => status switch
    {
        StatusCodes.Status400BadRequest => "Requisição inválida",
        StatusCodes.Status401Unauthorized => "Não autenticado",
        StatusCodes.Status403Forbidden => "Acesso negado",
        StatusCodes.Status404NotFound => "Recurso não encontrado",
        StatusCodes.Status409Conflict => "Conflito",
        StatusCodes.Status422UnprocessableEntity => "Regra de negócio violada",
        StatusCodes.Status429TooManyRequests => "Muitas requisições",
        StatusCodes.Status500InternalServerError => "Erro interno",
        _ => null,
    };
}
