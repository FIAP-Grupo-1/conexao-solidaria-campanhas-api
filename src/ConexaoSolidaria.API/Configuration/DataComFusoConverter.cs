using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace ConexaoSolidaria.API.Configuration;

/// <summary>
/// Exige o fuso na entrada e devolve sempre em UTC. Sem isto, a data sem fuso seria lida no fuso da máquina e mudaria de
/// sentido conforme o servidor.
/// </summary>
internal sealed partial class DataComFusoConverter : JsonConverter<DateTimeOffset>
{
    // O ponto e a fração somem quando a fração é zero.
    private const string FormatoDeSaida = "yyyy-MM-dd'T'HH:mm:ss.FFFFFFF'Z'";

    public override DateTimeOffset Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.TokenType == JsonTokenType.String
        && TerminaComFuso().IsMatch(reader.GetString()!)
        && reader.TryGetDateTimeOffset(out var data)
            ? data
            : throw new DataSemFusoException();

    public override void Write(Utf8JsonWriter writer, DateTimeOffset value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value.UtcDateTime.ToString(FormatoDeSaida, CultureInfo.InvariantCulture));

    // Ancorada no primeiro T: sem a âncora, cada T do texto era um novo ponto de partida e o custo ficava quadrático.
    [GeneratedRegex(@"\A[^T]*T.*(Z|[+-][0-9]{2}:[0-9]{2})\z", RegexOptions.CultureInvariant)]
    private static partial Regex TerminaComFuso();
}
