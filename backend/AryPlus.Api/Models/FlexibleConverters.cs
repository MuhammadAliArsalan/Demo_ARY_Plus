using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AryPlus.Api.Models;

/// <summary>
/// Reads a JSON string, number, boolean or null into <c>string?</c>.
/// Upstream is loosely typed (e.g. <c>duration</c> is sometimes a number), so a strict string would break deserialization.
/// Objects and arrays are skipped and become null.
/// </summary>
public sealed class FlexibleStringConverter : JsonConverter<string?>
{
    public override bool HandleNull => true;

    public override string? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        switch (reader.TokenType)
        {
            case JsonTokenType.String:
                return reader.GetString();
            case JsonTokenType.Number:
                string rawNumber = System.Text.Encoding.UTF8.GetString(reader.ValueSpan);
                return rawNumber;
            case JsonTokenType.True:
                return "true";
            case JsonTokenType.False:
                return "false";
            case JsonTokenType.StartObject:
            case JsonTokenType.StartArray:
                reader.Skip();
                return null;
            default:
                return null;
        }
    }

    public override void Write(Utf8JsonWriter writer, string? value, JsonSerializerOptions options)
    {
        if (value is null)
        {
            writer.WriteNullValue();
            return;
        }
        writer.WriteStringValue(value);
    }
}

/// <summary>Reads true/false, "true"/"false", 1/0 or null into <c>bool?</c>.</summary>
public sealed class FlexibleBoolConverter : JsonConverter<bool?>
{
    public override bool HandleNull => true;

    public override bool? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        switch (reader.TokenType)
        {
            case JsonTokenType.True:
                return true;
            case JsonTokenType.False:
                return false;
            case JsonTokenType.Number:
                bool isNonZero = reader.TryGetInt64(out long number) && number != 0;
                return isNonZero;
            case JsonTokenType.String:
                string? text = reader.GetString();
                if (bool.TryParse(text, out bool parsed))
                {
                    return parsed;
                }
                return null;
            case JsonTokenType.StartObject:
            case JsonTokenType.StartArray:
                reader.Skip();
                return null;
            default:
                return null;
        }
    }

    public override void Write(Utf8JsonWriter writer, bool? value, JsonSerializerOptions options)
    {
        if (value is null)
        {
            writer.WriteNullValue();
            return;
        }
        writer.WriteBooleanValue(value.Value);
    }
}

/// <summary>Reads a number, numeric string or null into <c>int?</c>.</summary>
public sealed class FlexibleIntConverter : JsonConverter<int?>
{
    public override bool HandleNull => true;

    public override int? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        switch (reader.TokenType)
        {
            case JsonTokenType.Number:
                if (reader.TryGetInt32(out int intValue))
                {
                    return intValue;
                }
                if (reader.TryGetDouble(out double doubleValue))
                {
                    return (int)Math.Round(doubleValue);
                }
                return null;
            case JsonTokenType.String:
                string? text = reader.GetString();
                if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed))
                {
                    return parsed;
                }
                return null;
            case JsonTokenType.StartObject:
            case JsonTokenType.StartArray:
                reader.Skip();
                return null;
            default:
                return null;
        }
    }

    public override void Write(Utf8JsonWriter writer, int? value, JsonSerializerOptions options)
    {
        if (value is null)
        {
            writer.WriteNullValue();
            return;
        }
        writer.WriteNumberValue(value.Value);
    }
}
