using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ConexaoSolidaria.Application.Campanhas.Eventos;

/// <summary>Única forma de escrever e ler o corpo do evento: garante 2 casas em <c>valor</c> e UTC com Z em <c>ocorridoEm</c>.</summary>
public static class DoacaoRecebidaSerializer
{
    private static readonly JsonSerializerOptions Opcoes = CriarOpcoes();

    public static byte[] Serializar(DoacaoRecebidaEvent evento) =>
        JsonSerializer.SerializeToUtf8Bytes(evento, Opcoes);

    public static DoacaoRecebidaEvent Desserializar(ReadOnlySpan<byte> json) =>
        JsonSerializer.Deserialize<DoacaoRecebidaEvent>(json, Opcoes)
        ?? throw new JsonException("O corpo do evento não pode ser nulo.");

    private static JsonSerializerOptions CriarOpcoes()
    {
        var opcoes = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            RespectRequiredConstructorParameters = true,
        };
        opcoes.Converters.Add(new ValorConverter());
        opcoes.Converters.Add(new HorarioUtcConverter());
        opcoes.MakeReadOnly(populateMissingResolver: true);
        return opcoes;
    }

    private sealed class ValorConverter : JsonConverter<decimal>
    {
        public override decimal Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            reader.GetDecimal();

        public override void Write(Utf8JsonWriter writer, decimal value, JsonSerializerOptions options)
        {
            if (decimal.Round(value, 2) != value)
                throw new JsonException("O valor da doação deve ter no máximo 2 casas decimais.");

            writer.WriteRawValue(value.ToString("F2", CultureInfo.InvariantCulture));
        }
    }

    private sealed class HorarioUtcConverter : JsonConverter<DateTimeOffset>
    {
        private const string Formato = "yyyy-MM-dd'T'HH:mm:ss.fff'Z'";

        public override DateTimeOffset Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            reader.GetDateTimeOffset();

        public override void Write(Utf8JsonWriter writer, DateTimeOffset value, JsonSerializerOptions options) =>
            writer.WriteStringValue(value.UtcDateTime.ToString(Formato, CultureInfo.InvariantCulture));
    }
}
