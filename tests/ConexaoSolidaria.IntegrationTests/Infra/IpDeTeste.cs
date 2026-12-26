using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;

namespace ConexaoSolidaria.IntegrationTests.Infra;

/// <summary>Simula o IP da conexão, que é nulo no servidor de teste.</summary>
public sealed class IpDeTeste : IStartupFilter
{
    public const string Cabecalho = "X-Teste-Ip";

    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        app.Use((contexto, proximo) =>
        {
            if (IPAddress.TryParse(contexto.Request.Headers[Cabecalho], out var ip))
                contexto.Connection.RemoteIpAddress = ip;

            return proximo(contexto);
        });
        next(app);
    };
}
