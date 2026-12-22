using System;
using System.Buffers;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace Soenneker.Json.CollectionConverter;

internal abstract class CollectionItemConverterBase<TEnumerable, TItem> : JsonConverter<TEnumerable>
    where TEnumerable : IEnumerable<TItem>
{
    private readonly Lazy<JsonTypeInfo<TItem>> _itemContract;
    private JsonSerializerOptions? _options;
    private JsonConverter? _converter;

    protected CollectionItemConverterBase(JsonSerializerOptions options, JsonConverter converter)
    {
        ArgumentNullException.ThrowIfNull(options);
        // Snapshot mutable settings now. Frozen settings can wait until the first item.
        if (options.IsReadOnly)
        {
            _options = options;
            _converter = converter;
        }
        else
        {
            _options = WithConverter(options, converter);
        }

        _itemContract = new Lazy<JsonTypeInfo<TItem>>(ResolveItemContract);
    }

    private JsonTypeInfo<TItem> ResolveItemContract()
    {
        // Lazy publishes the result or exception. Release the inputs once initialization starts.
        JsonSerializerOptions options = _options!;
        JsonConverter? converter = _converter;
        _options = null;
        _converter = null;
        return (converter is null ? options : WithConverter(options, converter)).GetTypeInfo<TItem>();
    }

    private static JsonSerializerOptions WithConverter(JsonSerializerOptions options, JsonConverter converter)
    {
        var copy = new JsonSerializerOptions(options);
        copy.Converters.Insert(0, converter);
        return copy;
    }

    protected JsonTypeInfo<TItem> ItemContract => _itemContract.Value;

    protected TResult ReadBuffered<TResult>(ref Utf8JsonReader reader, Func<ReadOnlySpan<TItem>, TResult> create)
    {
        if (reader.TokenType != JsonTokenType.StartArray || !reader.Read())
            throw new JsonException();

        if (reader.TokenType == JsonTokenType.EndArray)
            return create([]);

        var contract = ItemContract;
        TItem first = JsonSerializer.Deserialize(ref reader, contract)!;
        if (!reader.Read())
            throw new JsonException("The collection JSON array was not terminated.");
        if (reader.TokenType == JsonTokenType.EndArray)
            return create([first]);

        TItem second = JsonSerializer.Deserialize(ref reader, contract)!;
        if (!reader.Read())
            throw new JsonException("The collection JSON array was not terminated.");

        if (reader.TokenType == JsonTokenType.EndArray)
            return create([first, second]);

        TItem third = JsonSerializer.Deserialize(ref reader, contract)!;
        if (!reader.Read())
            throw new JsonException("The collection JSON array was not terminated.");
        if (reader.TokenType == JsonTokenType.EndArray)
            return create([first, second, third]);

        TItem[] buffer = ArrayPool<TItem>.Shared.Rent(16);
        try
        {
            buffer[0] = first;
            buffer[1] = second;
            buffer[2] = third;
            int count = 3;
            do
            {
                if (reader.TokenType == JsonTokenType.EndArray)
                    return create(buffer.AsSpan(0, count));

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

    protected TCollection BaseRead<TCollection>(ref Utf8JsonReader reader) where TCollection : ICollection<TItem>, new()
    {
        if (reader.TokenType != JsonTokenType.StartArray)
            throw new JsonException();

        var list = new TCollection();

        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.EndArray)
                return list;

            list.Add(JsonSerializer.Deserialize(ref reader, _itemContract.Value)!);
        }

        throw new JsonException("The collection JSON array was not terminated.");
    }

    public override void Write(Utf8JsonWriter writer, TEnumerable value, JsonSerializerOptions options)
    {
        writer.WriteStartArray();

        if (value is TItem[] array)
        {
            foreach (TItem item in array)
                JsonSerializer.Serialize(writer, item, ItemContract);
        }
        else if (value is List<TItem> list && list.GetType() == typeof(List<TItem>))
        {
            foreach (TItem item in list)
                JsonSerializer.Serialize(writer, item, ItemContract);
        }
        else if (value is HashSet<TItem> set && set.GetType() == typeof(HashSet<TItem>))
        {
            foreach (TItem item in set)
                JsonSerializer.Serialize(writer, item, ItemContract);
        }
        else if (value is Queue<TItem> queue && queue.GetType() == typeof(Queue<TItem>))
        {
            foreach (TItem item in queue)
                JsonSerializer.Serialize(writer, item, ItemContract);
        }
        else if (value is Stack<TItem> stack && stack.GetType() == typeof(Stack<TItem>))
        {
            foreach (TItem item in stack)
                JsonSerializer.Serialize(writer, item, ItemContract);
        }
        else
        {
            foreach (TItem item in value)
                JsonSerializer.Serialize(writer, item, ItemContract);
        }

        writer.WriteEndArray();
    }
}