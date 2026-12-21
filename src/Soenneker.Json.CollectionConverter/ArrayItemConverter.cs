using System;
using System.Text.Json.Serialization;
using System.Text.Json;

namespace Soenneker.Json.CollectionConverter;

internal sealed class ArrayItemConverter<TItem> : CollectionItemConverterBase<TItem[], TItem>
{
    public ArrayItemConverter(JsonSerializerOptions options, JsonConverter converter) : base(options, converter) { }

    public static JsonConverter Create(JsonSerializerOptions options, JsonConverter converter) =>
        new ArrayItemConverter<TItem>(options, converter);

    public override TItem[] Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        ReadBuffered(ref reader, static items => items.ToArray());
}
