using System.Globalization;
using ConexaoSolidaria.Application.Campanhas;
using ConexaoSolidaria.Application.Campanhas.RegistrarDoacao;
using ConexaoSolidaria.Application.Identidade.CadastrarDoador;
using ConexaoSolidaria.Domain.Campanhas;
using ConexaoSolidaria.Domain.Identidade;
using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace ConexaoSolidaria.API.Configuration;

/// <summary>Mostra no Swagger as regras do corpo, com os limites do domínio. Quem valida é o domínio.</summary>
internal sealed class RegrasSchemaFilter : ISchemaFilter
{
    public void Apply(IOpenApiSchema schema, SchemaFilterContext context)
    {
        // Schema com nome entra nas propriedades como referência; o filtro passa por ele separado, já como OpenApiSchema.
        if (schema is not OpenApiSchema objeto || objeto.Properties is not { } campos)
            return;

        // Campo a mais no corpo é aceito e ignorado.
        objeto.AdditionalPropertiesAllowed = true;

        if (context.Type == typeof(CadastrarDoadorRequest))
        {
            ExigirTodos(objeto, campos);
            Limitar(campos, "nomeCompleto", NomeCompleto.TamanhoMinimo, NomeCompleto.TamanhoMaximo);
            Limitar(campos, "email", null, Email.TamanhoMaximo);
            Limitar(campos, "cpf", Cpf.TamanhoSemMascara, Cpf.TamanhoComMascara);
            Limitar(campos, "senha", PoliticaDeSenha.MinimoDeCaracteres, PoliticaDeSenha.MaximoDeBytes);
        }
        else if (context.Type == typeof(SalvarCampanhaRequest))
        {
            ExigirTodos(objeto, campos);
            Limitar(campos, "titulo", Campanha.TituloMinimo, Campanha.TituloMaximo);
            Limitar(campos, "descricao", Campanha.DescricaoMinima, Campanha.DescricaoMaxima);
            Limitar(campos, "metaFinanceira", Campanha.MetaMinima, Campanha.MetaMaxima);
        }
        else if (context.Type == typeof(RegistrarDoacaoRequest))
        {
            ExigirTodos(objeto, campos);
            Limitar(campos, "valorDoacao", ValorDaDoacao.Minimo, ValorDaDoacao.Maximo);
        }
    }

    // Os campos são anuláveis no C# só para a ausência virar 400 do domínio: nulo também é recusado.
    private static void ExigirTodos(OpenApiSchema objeto, IDictionary<string, IOpenApiSchema> campos)
    {
        objeto.Required = new HashSet<string>(campos.Keys);
        foreach (var campo in campos.Values.OfType<OpenApiSchema>())
            campo.Type &= ~JsonSchemaType.Null;
    }

    private static void Limitar(IDictionary<string, IOpenApiSchema> campos, string nome, int? minimo, int maximo)
    {
        var campo = (OpenApiSchema)campos[nome];
        campo.MinLength = minimo;
        campo.MaxLength = maximo;
    }

    private static void Limitar(
        IDictionary<string, IOpenApiSchema> campos, string nome, decimal minimo, decimal maximo)
    {
        var campo = (OpenApiSchema)campos[nome];
        campo.Minimum = minimo.ToString(CultureInfo.InvariantCulture);
        campo.Maximum = maximo.ToString(CultureInfo.InvariantCulture);
    }
}
