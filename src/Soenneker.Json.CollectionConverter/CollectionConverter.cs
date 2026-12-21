using System.Diagnostics.CodeAnalysis;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Soenneker.Json.CollectionConverter;

/// <summary>
/// A System.Text.Json converter for (de)serializing collections
/// </summary>
public sealed class CollectionConverter<TItemConverter> : JsonConverterFactory where TItemConverter : JsonConverter, new()
{
    private readonly TItemConverter _itemConverter = new();
    private readonly Func<Type, bool> _canConvert;
    private readonly Func<Type, JsonSerializerOptions, JsonConverter?> _createConverter;

    /// <summary>Creates a reflection-based factory. Use explicit closed converter registrations when trimming.</summary>
    [RequiresUnreferencedCode("Runtime collection discovery requires constructors, factory methods and interfaces. Use the registered-factories constructor.")]
    [RequiresDynamicCode("Runtime collection discovery constructs generic converters. Use the registered-factories constructor.")]
    public CollectionConverter()
    {
        _converterFactories = new(concurrencyLevel: 1, capacity: 4);
        _canConvert = CanConvertViaReflection;
        _createConverter = CreateConverterViaReflection;
    }

    /// <summary>Creates a factory from explicitly registered, statically closed converter factories.</summary>
    public CollectionConverter(IReadOnlyDictionary<Type, Func<JsonSerializerOptions, JsonConverter>> factories)
    {
        ArgumentNullException.ThrowIfNull(factories);
        var registrations = new Dictionary<Type, Func<JsonSerializerOptions, JsonConverter>>(factories);
        _canConvert = registrations.ContainsKey;
        _createConverter = (type, options) => registrations.TryGetValue(type, out var factory) ? factory(options) : null;
    }


    private delegate JsonConverter ConverterFactory(JsonSerializerOptions options, JsonConverter itemConverter);

    private readonly ConcurrentDictionary<Type, ConverterFactory>? _converterFactories;

    /// <summary>
    /// Determines whether the type is a supported collection whose item type is handled by <typeparamref name="TItemConverter"/>.
    /// </summary>
    /// <param name="typeToConvert">The type to convert.</param>
    /// <returns><see langword="true"/> when this factory can create a converter for the collection; otherwise, <see langword="false"/>.</returns>
    public override bool CanConvert(Type? typeToConvert) => typeToConvert is not null && _canConvert(typeToConvert);

    [RequiresUnreferencedCode("Runtime collection discovery requires preserved interfaces.")]
    private bool CanConvertViaReflection(Type? typeToConvert)
    {
        if (typeToConvert == null)
            return false;

        (Type? itemType, _, _) = CollectionConverterUtils.GetItemType(typeToConvert);
        return itemType != null && _itemConverter.CanConvert(itemType);
    }

    /// <summary>
    /// Creates a collection converter that applies <typeparamref name="TItemConverter"/> to every item.
    /// </summary>
    /// <param name="typeToConvert">The type to convert.</param>
    /// <param name="options">The options.</param>
    /// <returns>The collection converter, or <see langword="null"/> when the type is unsupported.</returns>
    public override JsonConverter? CreateConverter(Type typeToConvert, JsonSerializerOptions options) => _createConverter(typeToConvert, options);

    [RequiresUnreferencedCode("Runtime collection discovery requires preserved constructors, factory methods and interfaces.")]
    [RequiresDynamicCode("Runtime collection discovery constructs generic converters.")]
    private JsonConverter? CreateConverterViaReflection(Type typeToConvert, JsonSerializerOptions options)
    {
        if (typeToConvert == null)
            return null;

        // Check cache first
        if (_converterFactories!.TryGetValue(typeToConvert, out ConverterFactory? factory))
        {
            return factory(options, _itemConverter);
        }

        // Get item type details
        (Type? itemType, bool isArray, bool isSet) = CollectionConverterUtils.GetItemType(typeToConvert);

        if (itemType == null)
            return null;

        ConverterFactory? factoryMethod = null;

        if (isArray)
        {
            factoryMethod = CreateFactory(
                typeof(ArrayItemConverter<>).MakeGenericType(itemType)
            );
        }
        else if (!typeToConvert.IsAbstract && !typeToConvert.IsInterface &&
                 typeToConvert.GetConstructor(Type.EmptyTypes) != null &&
                 typeof(ICollection<>).MakeGenericType(itemType).IsAssignableFrom(typeToConvert))
        {
            factoryMethod = CreateFactory(
                typeof(ConcreteCollectionItemConverter<,,>).MakeGenericType(typeToConvert, typeToConvert, itemType)
            );
        }
        else if (isSet)
        {
            Type setType = typeof(HashSet<>).MakeGenericType(itemType);
            if (typeToConvert.IsAssignableFrom(setType))
            {
                factoryMethod = CreateFactory(
                    typeof(ConcreteCollectionItemConverter<,,>).MakeGenericType(setType, typeToConvert, itemType)
                );
            }
        }
        else
        {
            Type listType = typeof(List<>).MakeGenericType(itemType);
            if (typeToConvert.IsAssignableFrom(listType))
            {
                factoryMethod = CreateFactory(
                    typeof(ConcreteCollectionItemConverter<,,>).MakeGenericType(listType, typeToConvert, itemType)
                );
            }
        }

        // Queue, stack and write-only enumerable types
        if (factoryMethod == null)
        {
            factoryMethod = CreateFactory(
                typeof(EnumerableItemConverter<,>).MakeGenericType(typeToConvert, itemType)
            );
        }

        // Cache and return the converter
        _converterFactories[typeToConvert] = factoryMethod;
        return factoryMethod(options, _itemConverter);
    }

    [RequiresUnreferencedCode("Runtime converter creation requires preserved factory methods.")]
    private static ConverterFactory CreateFactory([DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicMethods)] Type converterType)
    {
        MethodInfo method = converterType.GetMethod(nameof(ArrayItemConverter<object>.Create), BindingFlags.Public | BindingFlags.Static)!;
        return method.CreateDelegate<ConverterFactory>();
    }
}
