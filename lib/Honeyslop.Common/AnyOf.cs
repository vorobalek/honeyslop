using System.Collections;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Honeyslop.Common;

// The values a filter lets through. In JSON they are text with commas between them, and a list is read as well.
// Without a value it is read as null: nothing chosen filters nothing.
[JsonConverter(typeof(AnyOfConverterFactory))]
public sealed class AnyOf<T>(params T[] values) : IReadOnlyCollection<T>, IEquatable<AnyOf<T>>
    where T : struct, Enum
{
    private readonly T[] _values = [.. values.Distinct().Order()];

    public int Count => _values.Length;

    public static implicit operator AnyOf<T>(T value)
    {
        return new AnyOf<T>(value);
    }

    public IEnumerator<T> GetEnumerator()
    {
        return _values.AsEnumerable().GetEnumerator();
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }

    public bool Equals(AnyOf<T>? other)
    {
        return other is not null && _values.SequenceEqual(other._values);
    }

    public override bool Equals(object? obj)
    {
        return Equals(obj as AnyOf<T>);
    }

    public override int GetHashCode()
    {
        return _values.Aggregate(0, HashCode.Combine);
    }

    public override string ToString()
    {
        return string.Join(',', _values);
    }
}

public sealed class AnyOfConverterFactory : JsonConverterFactory
{
    public override bool CanConvert(Type typeToConvert)
    {
        return typeToConvert.IsGenericType && typeToConvert.GetGenericTypeDefinition() == typeof(AnyOf<>);
    }

    public override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options)
    {
        return (JsonConverter)
            Activator.CreateInstance(typeof(Converter<>).MakeGenericType(typeToConvert.GetGenericArguments()))!;
    }

    private sealed class Converter<T> : JsonConverter<AnyOf<T>>
        where T : struct, Enum
    {
        public override AnyOf<T>? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            var values = new List<T>();
            if (reader.TokenType == JsonTokenType.StartArray)
                while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
                    values.AddRange(Parse(ref reader));
            else
                values.AddRange(Parse(ref reader));
            return values.Count > 0 ? new AnyOf<T>([.. values]) : null;
        }

        public override void Write(Utf8JsonWriter writer, AnyOf<T> value, JsonSerializerOptions options)
        {
            writer.WriteStringValue(value.ToString());
        }

        private static T[] Parse(ref Utf8JsonReader reader)
        {
            return reader.TokenType == JsonTokenType.String
                ?
                [
                    .. reader
                        .GetString()!
                        .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                        .Select(Parse),
                ]
                : throw new JsonException();
        }

        private static T Parse(string name)
        {
            return Enum.TryParse<T>(name, true, out var value) && Enum.IsDefined(value) && char.IsLetter(name[0])
                ? value
                : throw new JsonException();
        }
    }
}
