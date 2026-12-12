using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;
using System.Text.Json;

namespace Soenneker.Json.CollectionConverter;

internal sealed class EnumerableItemConverter<TEnumerable, TItem> : CollectionItemConverterBase<TEnumerable, TItem>
    where TEnumerable : IEnumerable<TItem>
{
    public EnumerableItemConverter(JsonSerializerOptions options, JsonConverter converter) : base(options, converter) { }

    public override TEnumerable Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (typeof(TEnumerable) == typeof(Queue<TItem>))
            return (TEnumerable)(object)new Queue<TItem>(BaseRead<List<TItem>>(ref reader));

        if (typeof(TEnumerable) == typeof(Stack<TItem>))
        {
            List<TItem> items = BaseRead<List<TItem>>(ref reader);
            items.Reverse();
            return (TEnumerable)(object)new Stack<TItem>(items);
        }

        throw new NotSupportedException($"Deserialization is not implemented for type {typeof(TEnumerable)}");
    }
}