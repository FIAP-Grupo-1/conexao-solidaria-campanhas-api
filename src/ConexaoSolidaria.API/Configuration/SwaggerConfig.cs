using Microsoft.OpenApi;

namespace ConexaoSolidaria.API.Configuration;

public static class SwaggerConfig
{
    public static IServiceCollection AddSwaggerConfig(this IServiceCollection services)
    {
        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen(options => options.SwaggerDoc("v1", new OpenApiInfo
        {
            Title = "Conexão Solidária — API de Campanhas",
            Version = "v1",
        }));

        return services;
    }

    /// <summary>Ligado por <c>Swagger__Enabled</c>, não pelo ambiente: a demonstração roda fora de Development.</summary>
    public static WebApplication UseSwaggerConfig(this WebApplication app)
    {
        if (!app.Configuration.GetValue<bool>("Swagger:Enabled"))
            return app;

        app.UseSwagger();
        app.UseSwaggerUI(options =>
            options.SwaggerEndpoint("/swagger/v1/swagger.json", "Conexão Solidária — API de Campanhas v1"));

        return app;
    }
}
