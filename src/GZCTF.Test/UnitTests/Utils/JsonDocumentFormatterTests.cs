using System;
using System.Text.Json;
using GZCTF.Models.Data;
using GZCTF.Utils;
using MemoryPack;
using Xunit;

namespace GZCTF.Test.UnitTests.Utils;

public class JsonDocumentFormatterTests
{
    [Fact]
    public void SerializeAndDeserialize_RoundTripsJsonDocument()
    {
        var field = new UserMetadataField
        {
            Key = "field",
            DisplayName = "Field",
            DefaultValue = JsonSerializer.SerializeToDocument("hello")
        };

        var bytes = MemoryPackSerializer.Serialize(field);
        var restored = MemoryPackSerializer.Deserialize<UserMetadataField>(bytes);

        Assert.NotNull(restored?.DefaultValue);
        Assert.Equal("hello", restored!.DefaultValue!.RootElement.GetString());
    }

    [Fact]
    public void SerializeAndDeserialize_RoundTripsNullValue()
    {
        var field = new UserMetadataField
        {
            Key = "field",
            DisplayName = "Field",
            DefaultValue = null
        };

        var bytes = MemoryPackSerializer.Serialize(field);
        var restored = MemoryPackSerializer.Deserialize<UserMetadataField>(bytes);

        Assert.NotNull(restored);
        Assert.Null(restored.DefaultValue);
    }

    [Fact]
    public void Deserialize_EmptyOrInvalidJson_ReturnsNull()
    {
        Assert.Null(DeserializeRaw(string.Empty));
        Assert.Null(DeserializeRaw("not-json"));
    }

    [Fact]
    public void Deserialize_ValidObject_ParsesDocument()
    {
        var value = DeserializeRaw("{\"a\":1}");

        Assert.NotNull(value);
        Assert.Equal(JsonValueKind.Object, value.RootElement.ValueKind);
        Assert.Equal(1, value.RootElement.GetProperty("a").GetInt32());
    }

    private static JsonDocument? DeserializeRaw(string raw)
    {
        var bytes = MemoryPackSerializer.Serialize<string?>(raw);
        var reader = new MemoryPackReader(bytes.AsSpan(), null!);
        var formatter = new JsonDocumentFormatter();
        JsonDocument? value = null;
        formatter.Deserialize(ref reader, ref value);
        reader.Dispose();
        return value;
    }
}
