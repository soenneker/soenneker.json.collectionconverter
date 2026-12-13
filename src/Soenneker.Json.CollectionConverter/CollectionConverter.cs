using System.Diagnostics.CodeAnalysis;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq.Expressions;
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
    [RequiresUnreferencedCode("Runtime collection discovery requires constructors and interfaces. Use the registered-factories constructor.")]
    [RequiresDynamicCode("Runtime collection discovery constructs generic converters. Use the registered-factories constructor.")]
    public CollectionConverter()
    {
        _converterFactories = new();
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


    // Cache compiled factory methods for converters
    private readonly ConcurrentDictionary<Type, Func<JsonSerializerOptions, JsonConverter>>? _converterFactories;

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

    [RequiresUnreferencedCode("Runtime collection discovery requires preserved constructors and interfaces.")]
    [RequiresDynamicCode("Runtime collection discovery constructs generic converters.")]
    private JsonConverter? CreateConverterViaReflection(Type typeToConvert, JsonSerializerOptions options)
    {
        if (typeToConvert == null)
            return null;

        // Check cache first
        if (_converterFactories!.TryGetValue(typeToConvert, out Func<JsonSerializerOptions, JsonConverter>? factory))
        {
            return factory(options);
        }

        // Get item type details
        (Type? itemType, bool isArray, bool isSet) = CollectionConverterUtils.GetItemType(typeToConvert);

        if (itemType == null)
            return null;

        Func<JsonSerializerOptions, JsonConverter>? factoryMethod = null;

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

        // Fallback for non-deserializable types
        if (factoryMethod == null)
        {
            factoryMethod = CreateFactory(
                typeof(EnumerableItemConverter<,>).MakeGenericType(typeToConvert, itemType)
            );
        }

        if (factoryMethod == null)
            return null;

        // Cache and return the converter
        _converterFactories[typeToConvert] = factoryMethod;
        return factoryMethod(options);
    }

    [RequiresUnreferencedCode("Runtime converter creation requires preserved constructors.")]
    private Func<JsonSerializerOptions, JsonConverter> CreateFactory(Type converterType)
    {
        // Get the constructor with parameters (JsonSerializerOptions, TItemConverter)
        ConstructorInfo? constructor = converterType.GetConstructor([typeof(JsonSerializerOptions), typeof(TItemConverter)]);
        if (constructor == null)
            throw new InvalidOperationException($"No matching constructor found for {converterType}");

        // Parameters for the lambda
        ParameterExpression optionsParam = Expression.Parameter(typeof(JsonSerializerOptions), "options");
        ConstantExpression itemConverterConstant = Expression.Constant(_itemConverter, typeof(TItemConverter));

        // Constructor call
        NewExpression newExpression = Expression.New(constructor, optionsParam, itemConverterConstant);

        // Compile the expression tree into a delegate
        return Expression.Lambda<Func<JsonSerializerOptions, JsonConverter>>(newExpression, optionsParam).Compile();
    }
}
