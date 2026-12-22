using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System;
using System.Collections;
using System.Collections.Generic;
using Soenneker.Extensions.Type;

namespace Soenneker.Json.CollectionConverter;

internal static class CollectionConverterUtils
{
    // The value may refer back to its key through a closed delegate. A weak table lets collectible types unload.
    private static readonly ConditionalWeakTable<Type, CollectionConverterMetadata> _metadata = new();

    [RequiresUnreferencedCode("Runtime collection discovery requires preserved interfaces.")]
    internal static CollectionConverterMetadata? GetMetadata(Type? type)
    {
        if (type is null)
            return null;

        if (_metadata.TryGetValue(type, out var cached))
            return cached;

        if (type == typeof(string) || type.IsPrimitive)
            return null;

        // Custom Type implementations can expose mutable interface information.
        if (type.GetType() != typeof(object).GetType())
            return Discover(type);

        return _metadata.GetValue(type, Discover);
    }

    [RequiresUnreferencedCode("Runtime collection discovery requires preserved interfaces.")]
    private static CollectionConverterMetadata Discover(Type type)
    {
        if (typeof(IDictionary).IsAssignableFrom(type))
            return CollectionConverterMetadata.Unsupported;

        // Handle arrays directly
        if (type.IsArray)
            return type.GetArrayRank() == 1 ? new CollectionConverterMetadata(type.GetElementType(), true, false) : CollectionConverterMetadata.Unsupported;

        if (type.IsConstructedGenericType)
        {
            Type definition = type.GetGenericTypeDefinition();
            if (definition == typeof(List<>) || definition == typeof(IList<>) || definition == typeof(ICollection<>) ||
                definition == typeof(IEnumerable<>) || definition == typeof(IReadOnlyList<>) || definition == typeof(IReadOnlyCollection<>) ||
                definition == typeof(Queue<>) || definition == typeof(Stack<>))
                return new CollectionConverterMetadata(type.GenericTypeArguments[0], false, false);
            if (definition == typeof(HashSet<>) || definition == typeof(ISet<>))
                return new CollectionConverterMetadata(type.GenericTypeArguments[0], false, true);
        }

        Type? itemType = null;
        var isSet = false;

        // Cache frequently used generic types
        Type iSetType = typeof(ISet<>);
        Type iEnumerableType = typeof(IEnumerable<>);
        Type iDictionaryType = typeof(IDictionary<,>);

        // Iterate over interfaces and the type itself
        foreach (Type iType in type.GetInterfacesAndSelf())
        {
            if (!iType.IsGenericType)
                continue;

            Type genericTypeDef = iType.GetGenericTypeDefinition();

            // Check if the type is a Set
            if (genericTypeDef == iSetType)
            {
                isSet = true;
            }
            // Check if the type is an IEnumerable<>
            else if (genericTypeDef == iEnumerableType)
            {
                Type thisItemType = iType.GetGenericArguments()[0];

                // Ensure only one enumerable type is supported
                if (itemType != null && itemType != thisItemType)
                    return CollectionConverterMetadata.Unsupported;

                itemType = thisItemType;
            }
            // Check if the type is a Dictionary
            else if (genericTypeDef == iDictionaryType)
            {
                return CollectionConverterMetadata.Unsupported;
            }

            // Short-circuit if both itemType and isSet are determined
            if (itemType != null && isSet)
                break;
        }

        return itemType is null ? CollectionConverterMetadata.Unsupported : new CollectionConverterMetadata(itemType, false, isSet);
    }
}