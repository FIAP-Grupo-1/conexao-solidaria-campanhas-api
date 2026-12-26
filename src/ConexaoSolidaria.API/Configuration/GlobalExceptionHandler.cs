using ConexaoSolidaria.Domain.Compartilhado.Excecoes;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace ConexaoSolidaria.API.Configuration;

/// <summary>Traduz exceções em ProblemDetails. O título de cada status fica em <see cref="ErrosConfig"/>.</summary>
public sealed partial class GlobalExceptionHandler(
    IProblemDetailsService problemDetailsService,
    ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    private const string DetalheRequisicaoIlegivel =
        "A requisição não pôde ser lida. Verifique o formato dos dados enviados.";

    private const string DetalheErroInterno = "Ocorreu um erro inesperado ao processar a requisição.";

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var (status, detalhe) = Mapear(exception);

        if (status >= StatusCodes.Status500InternalServerError)
            LogErroNaoTratado(exception, httpContext.Request.Method, httpContext.Request.Path);

        httpContext.Response.StatusCode = status;
        await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = new ProblemDetails { Status = status, Detail = detalhe },
        });
        return true;
    }

    internal static (int Status, string? Detalhe) Mapear(Exception exception) => exception switch
    {
        ValidacaoException => (StatusCodes.Status400BadRequest, exception.Message),
        NaoAutenticadoException => (StatusCodes.Status401Unauthorized, exception.Message),
        NaoEncontradoException => (StatusCodes.Status404NotFound, exception.Message),
        ConflitoException => (StatusCodes.Status409Conflict, exception.Message),
        RegraNegocioException => (StatusCodes.Status422UnprocessableEntity, exception.Message),
        BadHttpRequestException erro => (erro.StatusCode, DetalheRequisicaoIlegivel),
        _ => (StatusCodes.Status500InternalServerError, DetalheErroInterno),
    };

    [LoggerMessage(EventId = 3000, Level = LogLevel.Error, Message = "Erro não tratado em {Metodo} {Caminho}")]
    private partial void LogErroNaoTratado(Exception exception, string metodo, string caminho);
}
