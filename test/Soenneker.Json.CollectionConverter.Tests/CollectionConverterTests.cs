using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using AwesomeAssertions;
using Soenneker.Enums.DeployEnvironment;

namespace Soenneker.Json.CollectionConverter.Tests;

public class CollectionConverterTests
{
    [Test]
    public void Should_convert_with_systemtextjson()
    {
        var testClass = new TestClass
        {
            Environments = [DeployEnvironment.Local]
        };

        string result = System.Text.Json.JsonSerializer.Serialize(testClass);
    }

    [Test]
    public void Converter_factories_do_not_share_item_converter_instances()
    {
        var firstOptions = new JsonSerializerOptions();
        firstOptions.Converters.Add(new CollectionConverter<InstanceIntConverter>());

        var secondOptions = new JsonSerializerOptions();
        secondOptions.Converters.Add(new CollectionConverter<InstanceIntConverter>());

        string first = System.Text.Json.JsonSerializer.Serialize(new[] { 10 }, firstOptions);
        string second = System.Text.Json.JsonSerializer.Serialize(new[] { 10 }, secondOptions);

        first.Should().NotBe(second);
    }

    [Test]
    public void Queue_and_stack_preserve_json_enumeration_order()
    {
        var options = new JsonSerializerOptions();
        options.Converters.Add(new CollectionConverter<InstanceIntConverter>());
        JsonSerializer.Deserialize<Queue<int>>("[1,2,3]", options)!.Should().Equal(1, 2, 3);
        JsonSerializer.Deserialize<Stack<int>>("[1,2,3]", options)!.Should().Equal(1, 2, 3);
    }

    [Test]
    public void Arrays_handle_empty_single_and_growing_buffers()
    {
        var options = new JsonSerializerOptions();
        options.Converters.Add(new CollectionConverter<InstanceIntConverter>());
        foreach (int count in new[] { 0, 1, 2, 16, 17, 257 })
        {
            int[] expected = new int[count];
            for (int i = 0; i < count; i++)
                expected[i] = i;

            JsonSerializer.Deserialize<int[]>(JsonSerializer.Serialize(expected), options)!.Should().Equal(expected);
        }
    }

    [Test]
    public void Same_converter_reuses_item_metadata_across_reads_and_writes()
    {
        int resolutions = 0;
        var resolver = new System.Text.Json.Serialization.Metadata.DefaultJsonTypeInfoResolver();
        resolver.Modifiers.Add(info =>
        {
            if (info.Type == typeof(int))
                Interlocked.Increment(ref resolutions);
        });
        var options = new JsonSerializerOptions { TypeInfoResolver = resolver };
        options.Converters.Add(new CollectionConverter<InstanceIntConverter>());

        int[] items = JsonSerializer.Deserialize<int[]>("[1,2,3]", options)!;
        items.Should().Equal(1, 2, 3);
        _ = JsonSerializer.Serialize(items, options);
        resolutions.Should().Be(1);
    }

    private sealed class InstanceIntConverter : System.Text.Json.Serialization.JsonConverter<int>
    {
        private static int _nextId;
        private readonly int _id = Interlocked.Increment(ref _nextId);

        public override int Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => reader.GetInt32();

        public override void Write(Utf8JsonWriter writer, int value, JsonSerializerOptions options) => writer.WriteNumberValue(_id);
    }
}
