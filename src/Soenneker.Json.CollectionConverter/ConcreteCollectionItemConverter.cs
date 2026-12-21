using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;
using System.Text.Json;

namespace Soenneker.Json.CollectionConverter;

internal sealed class ConcreteCollectionItemConverter<TCollection, TEnumerable, TItem> :
    CollectionItemConverterBase<TEnumerable, TItem>
    where TCollection : ICollection<TItem>, TEnumerable, new()
    where TEnumerable : IEnumerable<TItem>
{
    public ConcreteCollectionItemConverter(JsonSerializerOptions options, JsonConverter converter) : base(options, converter) { }

    public static JsonConverter Create(JsonSerializerOptions options, JsonConverter converter) =>
        new ConcreteCollectionItemConverter<TCollection, TEnumerable, TItem>(options, converter);

    public override TEnumerable Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (typeof(TCollection) == typeof(List<TItem>))
            return (TEnumerable)(object)ReadBuffered<List<TItem>>(ref reader, static items => [.. items]);

        return BaseRead<TCollection>(ref reader);
    }
}
