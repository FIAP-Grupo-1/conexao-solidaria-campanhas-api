using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;

namespace ConexaoSolidaria.IntegrationTests.Infra;

/// <summary>Acrescenta, só nos testes, uma rota que lança exceção inesperada.</summary>
public sealed class RotasDeErro : IStartupFilter
{
    public const string Rota = "/teste/erro";
    public const string MensagemInterna = "detalhe interno que nao pode vazar";

    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        next(app);
        app.Map(Rota, ramo => ramo.Run(_ => throw new InvalidOperationException(MensagemInterna)));
    };
}
