using System.Text.Json.Serialization;

namespace ConexaoSolidaria.API.Configuration;

public static class JsonConfig
{
    public static IServiceCollection AddJsonConfig(this IServiceCollection services) =>
        services.ConfigureHttpJsonOptions(options =>
        {
            var conversores = options.SerializerOptions.Converters;

            // Vale o primeiro que aceita o tipo: depois do genérico, o do status nunca seria usado.
            conversores.Add(new StatusCampanhaConverter());
            conversores.Add(new JsonStringEnumConverter());
            conversores.Add(new DataComFusoConverter());
        });
}
