using System.Reflection;
using System.Runtime.Serialization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace LinkFab.Contracts.V1;

public static class ContractJson
{
    public static JsonSerializerOptions CreateSerializerOptions()
    {
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = false,
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        };
        options.Converters.Add(new WireEnumConverterFactory());
        return options;
    }
}

public sealed class WireEnumConverterFactory : JsonConverterFactory
{
    public override bool CanConvert(Type typeToConvert)
    {
        return typeToConvert.IsEnum;
    }

    public override JsonConverter CreateConverter(
        Type typeToConvert,
        JsonSerializerOptions options)
    {
        var converterType = typeof(WireEnumConverter<>).MakeGenericType(typeToConvert);
        return (JsonConverter)(Activator.CreateInstance(converterType)
            ?? throw new InvalidOperationException(
                $"Could not create a converter for {typeToConvert}."));
    }

    private sealed class WireEnumConverter<TEnum> : JsonConverter<TEnum>
        where TEnum : struct, Enum
    {
        private static readonly Dictionary<string, TEnum> FromWireName =
            Enum.GetValues<TEnum>().ToDictionary(
                GetWireName,
                value => value,
                StringComparer.Ordinal);

        private static readonly Dictionary<TEnum, string> ToWireName =
            Enum.GetValues<TEnum>().ToDictionary(
                value => value,
                GetWireName);

        public override TEnum Read(
            ref Utf8JsonReader reader,
            Type typeToConvert,
            JsonSerializerOptions options)
        {
            if (reader.TokenType != JsonTokenType.String)
            {
                throw new JsonException(
                    $"Expected a string value for {typeof(TEnum).Name}.");
            }

            var wireName = reader.GetString();
            if (wireName is null || !FromWireName.TryGetValue(wireName, out var value))
            {
                throw new JsonException(
                    $"Unknown {typeof(TEnum).Name} wire value '{wireName}'.");
            }

            return value;
        }

        public override void Write(
            Utf8JsonWriter writer,
            TEnum value,
            JsonSerializerOptions options)
        {
            if (!ToWireName.TryGetValue(value, out var wireName))
            {
                throw new JsonException(
                    $"Unknown {typeof(TEnum).Name} enum value '{value}'.");
            }

            writer.WriteStringValue(wireName);
        }

        private static string GetWireName(TEnum value)
        {
            var member = typeof(TEnum).GetMember(value.ToString()).Single();
            return member.GetCustomAttribute<EnumMemberAttribute>()?.Value
                ?? member.Name;
        }
    }
}
