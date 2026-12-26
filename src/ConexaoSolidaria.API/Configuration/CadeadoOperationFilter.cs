using Microsoft.AspNetCore.Authorization;
using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace ConexaoSolidaria.API.Configuration;

/// <summary>Mostra o cadeado só nas operações que exigem token.</summary>
internal sealed class CadeadoOperationFilter : IOperationFilter
{
    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        var metadados = context.ApiDescription.ActionDescriptor.EndpointMetadata;
        if (!metadados.OfType<IAuthorizeData>().Any() || metadados.OfType<IAllowAnonymous>().Any())
            return;

        operation.Security =
        [
            new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference(SwaggerConfig.EsquemaBearer, context.Document)] = [],
            },
        ];
    }
}
