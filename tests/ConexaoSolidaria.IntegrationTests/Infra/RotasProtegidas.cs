using ConexaoSolidaria.API.Configuration;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;

namespace ConexaoSolidaria.IntegrationTests.Infra;

/// <summary>
/// Acrescenta, só nos testes, uma rota para cada política real. A de gestor serve aos testes sem banco; a de doador vale até
/// existir uma rota real de doador.
/// </summary>
public sealed class RotasProtegidas : IStartupFilter
{
    public const string Gestor = "/teste/gestor";
    public const string Doador = "/teste/doador";

    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        next(app);
        app.UseEndpoints(rotas =>
        {
            rotas.MapGet(Gestor, () => Results.Ok()).RequireAuthorization(AutenticacaoConfig.PoliticaGestorOng);
            rotas.MapGet(Doador, () => Results.Ok()).RequireAuthorization(AutenticacaoConfig.PoliticaDoador);
        });
    };
}
