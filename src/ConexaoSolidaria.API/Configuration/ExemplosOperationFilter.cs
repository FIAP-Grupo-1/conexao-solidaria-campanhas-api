using System.Text.Json.Nodes;
using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace ConexaoSolidaria.API.Configuration;

/// <summary>Preenche o corpo de exemplo de cada operação. Dados fictícios.</summary>
internal sealed class ExemplosOperationFilter : IOperationFilter
{
    private const string Email = "maria@example.com";
    private const string Senha = "exemplo de senha";

    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        // O exemplo fica no conteúdo, não no schema: OpenApiSchema.Example está obsoleto.
        if (MontarExemplo(operation.OperationId) is { } exemplo
            && operation.RequestBody?.Content is { } conteudos
            && conteudos.TryGetValue("application/json", out var conteudo)
            && conteudo is OpenApiMediaType json)
        {
            json.Example = exemplo;
        }
    }

    private static JsonObject? MontarExemplo(string? operacao) => operacao switch
    {
        "CadastrarDoador" => new JsonObject
        {
            ["nomeCompleto"] = "Maria Exemplo",
            ["email"] = Email,
            ["cpf"] = "529.982.247-25",
            ["senha"] = Senha,
        },
        "Login" => new JsonObject { ["email"] = Email, ["senha"] = Senha },
        _ => null,
    };
}
