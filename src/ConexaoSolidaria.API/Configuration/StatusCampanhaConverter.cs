using System.Text.Json;
using System.Text.Json.Serialization;
using ConexaoSolidaria.Domain.Campanhas;
using ConexaoSolidaria.Domain.Campanhas.Excecoes;

namespace ConexaoSolidaria.API.Configuration;

/// <summary>
/// Lê só os três nomes exatos. O conversor genérico aceitaria número e nomes combinados, que não existem no domínio. Lança a
/// exceção do domínio porque uma <see cref="JsonException"/> cairia na mensagem genérica.
/// </summary>
internal sealed class StatusCampanhaConverter : JsonConverter<StatusCampanha>
{
    public override StatusCampanha Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var texto = reader.TokenType == JsonTokenType.String ? reader.GetString() : null;
        return texto switch
        {
            nameof(StatusCampanha.Ativa) => StatusCampanha.Ativa,
            nameof(StatusCampanha.Concluida) => StatusCampanha.Concluida,
            nameof(StatusCampanha.Cancelada) => StatusCampanha.Cancelada,
            _ => throw new StatusInvalidoException(),
        };
    }

    public override void Write(Utf8JsonWriter writer, StatusCampanha value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value.ToString());
}
