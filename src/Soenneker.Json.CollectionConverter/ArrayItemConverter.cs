using System;
using System.Buffers;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;
using System.Text.Json;

namespace Soenneker.Json.CollectionConverter;

internal sealed class ArrayItemConverter<TItem> : CollectionItemConverterBase<TItem[], TItem>
{
    public ArrayItemConverter(JsonSerializerOptions options, JsonConverter converter) : base(options, converter) { }

    public override TItem[] Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartArray || !reader.Read())
            throw new JsonException();

        if (reader.TokenType == JsonTokenType.EndArray)
            return [];

        var contract = ItemContract;
        TItem first = JsonSerializer.Deserialize(ref reader, contract)!;
        if (!reader.Read())
            throw new JsonException("The collection JSON array was not terminated.");
        if (reader.TokenType == JsonTokenType.EndArray)
            return [first];

        TItem second = JsonSerializer.Deserialize(ref reader, contract)!;
        if (!reader.Read())
            throw new JsonException("The collection JSON array was not terminated.");

        if (reader.TokenType == JsonTokenType.EndArray)
            return [first, second];

        TItem[] buffer = ArrayPool<TItem>.Shared.Rent(16);
        try
        {
            buffer[0] = first;
            buffer[1] = second;
            int count = 2;
            do
            {
                if (reader.TokenType == JsonTokenType.EndArray)
                    return buffer.AsSpan(0, count).ToArray();

                if (count == buffer.Length)
                {
                    TItem[] larger = ArrayPool<TItem>.Shared.Rent(checked(count * 2));
                    buffer.CopyTo(larger, 0);
                    ArrayPool<TItem>.Shared.Return(buffer, RuntimeHelpers.IsReferenceOrContainsReferences<TItem>());
                    buffer = larger;
                }

                buffer[count++] = JsonSerializer.Deserialize(ref reader, contract)!;
            } while (reader.Read());

            throw new JsonException("The collection JSON array was not terminated.");
        }
        finally
        {
            ArrayPool<TItem>.Shared.Return(buffer, RuntimeHelpers.IsReferenceOrContainsReferences<TItem>());
        }
    }
}