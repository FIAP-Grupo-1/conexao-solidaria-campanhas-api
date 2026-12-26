using System.Text;
using Microsoft.Net.Http.Headers;

namespace ConexaoSolidaria.API.Configuration;

/// <summary>
/// Recusa com 415 o <c>charset</c> que o .NET não sabe ler. Sem isto, a leitura do corpo lança
/// <see cref="InvalidOperationException"/>, que o tratador de exceções trata como erro do servidor.
/// </summary>
public static class CharsetMiddleware
{
    public static IApplicationBuilder UseCharsetConhecido(this IApplicationBuilder app) =>
        app.Use((context, proximo) =>
        {
            if (TemCharsetDesconhecido(context.Request.ContentType))
            {
                context.Response.StatusCode = StatusCodes.Status415UnsupportedMediaType;
                return Task.CompletedTask;
            }

            return proximo(context);
        });

    private static bool TemCharsetDesconhecido(string? tipoDeConteudo)
    {
        if (!MediaTypeHeaderValue.TryParse(tipoDeConteudo, out var tipo) || !tipo.Charset.HasValue)
            return false;

        try
        {
            _ = Encoding.GetEncoding(tipo.Charset.Value);
            return false;
        }
        // NotSupportedException é o caso do utf-7, que o .NET desativa.
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException)
        {
            return true;
        }
    }
}
