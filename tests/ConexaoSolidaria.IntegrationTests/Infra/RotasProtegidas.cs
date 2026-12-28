using ConexaoSolidaria.API.Configuration;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;

namespace ConexaoSolidaria.IntegrationTests.Infra;

/// <summary>
/// Acrescenta, só nos testes, uma rota com a política real de gestor que responde 200 sem ir ao banco.
/// </summary>
public sealed class RotasProtegidas : IStartupFilter
{
    public const string Gestor = "/teste/gestor";

    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        next(app);
        app.UseEndpoints(rotas =>
            rotas.MapGet(Gestor, () => Results.Ok()).RequireAuthorization(AutenticacaoConfig.PoliticaGestorOng));
    };
}
