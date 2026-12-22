using System;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Soenneker.Json.CollectionConverter;

internal sealed class CollectionConverterMetadata(Type? itemType, bool isArray, bool isSet)
{
    internal static readonly CollectionConverterMetadata Unsupported = new(null, false, false);

    internal Type? ItemType { get; } = itemType;
    internal bool IsArray { get; } = isArray;
    internal bool IsSet { get; } = isSet;

    // Only the static Create method is shared. Options and item converters come from each call.
    internal Func<JsonSerializerOptions, JsonConverter, JsonConverter>? Factory;
}
