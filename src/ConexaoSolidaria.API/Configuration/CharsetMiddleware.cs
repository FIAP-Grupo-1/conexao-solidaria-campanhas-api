using System.Text;
using Microsoft.Net.Http.Headers;

namespace ConexaoSolidaria.API.Configuration;

/// <summary>
/// Recusa com 415 o <c>charset</c> que o .NET não sabe ler. Sem isto, a leitura do corpo lança
/// <see cref="InvalidOperationException"/>, que o tratador de exceções trata como erro do servidor.
/// O nome entre aspas é válido no HTTP, mas o ASP.NET não o reconhece: as aspas saem antes.
/// </summary>
public static class CharsetMiddleware
{
    public static IApplicationBuilder UseCharsetConhecido(this IApplicationBuilder app) =>
        app.Use((context, proximo) =>
        {
            TirarAspasDoCharset(context.Request);
            if (TemCharsetDesconhecido(context.Request.ContentType))
            {
                context.Response.StatusCode = StatusCodes.Status415UnsupportedMediaType;
                return Task.CompletedTask;
            }

            return proximo(context);
        });

    private static void TirarAspasDoCharset(HttpRequest requisicao)
    {
        if (MediaTypeHeaderValue.TryParse(requisicao.ContentType, out var tipo)
            && tipo.Charset.StartsWith("\"", StringComparison.Ordinal))
        {
            try
            {
                tipo.Charset = HeaderUtilities.RemoveQuotes(tipo.Charset);
                requisicao.ContentType = tipo.ToString();
            }
            // O texto sem as aspas não é um valor de cabeçalho válido: continua com elas e leva 415.
            catch (FormatException)
            {
            }
        }
    }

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
