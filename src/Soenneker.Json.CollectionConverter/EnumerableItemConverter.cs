using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;
using System.Text.Json;

namespace Soenneker.Json.CollectionConverter;

internal sealed class EnumerableItemConverter<TEnumerable, TItem> : CollectionItemConverterBase<TEnumerable, TItem>
    where TEnumerable : IEnumerable<TItem>
{
    public EnumerableItemConverter(JsonSerializerOptions options, JsonConverter converter) : base(options, converter) { }

    public static JsonConverter Create(JsonSerializerOptions options, JsonConverter converter) =>
        new EnumerableItemConverter<TEnumerable, TItem>(options, converter);

    public override TEnumerable Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (typeof(TEnumerable) == typeof(Queue<TItem>))
            return ReadBuffered(ref reader, static items =>
            {
                var queue = new Queue<TItem>(items.Length);
                foreach (TItem item in items)
                    queue.Enqueue(item);
                return (TEnumerable)(object)queue;
            });

        if (typeof(TEnumerable) == typeof(Stack<TItem>))
            return ReadBuffered(ref reader, static items =>
            {
                var stack = new Stack<TItem>(items.Length);
                for (int i = items.Length - 1; i >= 0; i--)
                    stack.Push(items[i]);
                return (TEnumerable)(object)stack;
            });

        throw new NotSupportedException($"Deserialization is not implemented for type {typeof(TEnumerable)}");
    }
}