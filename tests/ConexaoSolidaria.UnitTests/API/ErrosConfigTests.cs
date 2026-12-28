using System.Text.Json;
using ConexaoSolidaria.API.Configuration;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace ConexaoSolidaria.UnitTests.API;

public sealed class ErrosConfigTests
{
    public static TheoryData<string?> Accepts => new()
    {
        null, "*/*", "application/json", "text/html", "text/plain", "application/xml",
    };

    [Theory]
    [MemberData(nameof(Accepts))]
    public async Task TryWriteAsync_QuandoQualquerAccept_DeveEscreverProblemDetailsComCorrelationId(string? accept)
    {
        await using var provedor = MontarProvedor();
        var contexto = MontarContexto(provedor, accept);
        contexto.Response.StatusCode = StatusCodes.Status404NotFound;

        var escreveu = await provedor.GetRequiredService<IProblemDetailsService>().TryWriteAsync(
            new ProblemDetailsContext
            {
                HttpContext = contexto,
                ProblemDetails = { Status = StatusCodes.Status404NotFound, Detail = "detalhe do erro" },
            });

        escreveu.ShouldBeTrue();
        contexto.Response.ContentType.ShouldNotBeNull().ShouldStartWith("application/problem+json");
        using var corpo = LerCorpo(contexto);
        corpo.RootElement.GetProperty("status").GetInt32().ShouldBe(404);
        corpo.RootElement.GetProperty("title").GetString().ShouldBe("Recurso não encontrado");
        corpo.RootElement.GetProperty("type").GetString().ShouldNotBeNullOrEmpty();
        corpo.RootElement.GetProperty("detail").GetString().ShouldBe("detalhe do erro");
        corpo.RootElement.GetProperty("correlationId").GetString().ShouldBe("correlacao-de-teste");
    }

    [Theory]
    [InlineData(StatusCodes.Status401Unauthorized, "Não autenticado", null)]
    [InlineData(StatusCodes.Status403Forbidden, "Acesso negado", null)]
    [InlineData(
        StatusCodes.Status429TooManyRequests,
        "Muitas requisições",
        "Muitas requisições em pouco tempo. Aguarde os segundos indicados no cabeçalho Retry-After e tente de novo.")]
    public async Task TryWriteAsync_QuandoStatusDeAcesso_DeveUsarOTituloEODetalheDoCatalogo(
        int status, string titulo, string? detalhe)
    {
        await using var provedor = MontarProvedor();
        var contexto = MontarContexto(provedor, accept: null);
        contexto.Response.StatusCode = status;

        await provedor.GetRequiredService<IProblemDetailsService>().TryWriteAsync(
            new ProblemDetailsContext { HttpContext = contexto, ProblemDetails = { Status = status } });

        using var corpo = LerCorpo(contexto);
        corpo.RootElement.GetProperty("title").GetString().ShouldBe(titulo);
        (corpo.RootElement.TryGetProperty("detail", out var valor) ? valor.GetString() : null).ShouldBe(detalhe);
    }

    private static ServiceProvider MontarProvedor()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddErros();
        return services.BuildServiceProvider();
    }

    private static DefaultHttpContext MontarContexto(IServiceProvider provedor, string? accept)
    {
        var contexto = new DefaultHttpContext { RequestServices = provedor };
        contexto.Request.Headers.Accept = accept;
        contexto.Response.Body = new MemoryStream();
        contexto.Items[CorrelationIdMiddleware.ItemKey] = "correlacao-de-teste";
        return contexto;
    }

    private static JsonDocument LerCorpo(HttpContext contexto)
    {
        contexto.Response.Body.Position = 0;
        return JsonDocument.Parse(contexto.Response.Body);
    }
}
