using System.Text.Json;
using System.Text.Json.Serialization;

namespace HelpDesk.API.Common;

public sealed class StrictStringEnumConverter<TEnum> : JsonConverter<TEnum>
    where TEnum : struct, Enum
{
    private static readonly string[] EnumNames = Enum.GetNames<TEnum>();

    public override TEnum Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.String)
            throw new JsonException($"Expected a string value for {typeof(TEnum).Name}.");

        string? value = reader.GetString();

        string? matchingName = EnumNames.FirstOrDefault(name =>
            string.Equals(name, value, StringComparison.OrdinalIgnoreCase));

        return matchingName is null
            ? throw new JsonException($"Invalid {typeof(TEnum).Name} value: {value}")
            : Enum.Parse<TEnum>(matchingName);
    }

    public override void Write(
        Utf8JsonWriter writer,
        TEnum value,
        JsonSerializerOptions options)
    {
        writer.WriteStringValue(value.ToString());
    }
}
