using System;
using System.Collections.Generic;
using System.Text.Json;
using GZCTF.Extensions;
using GZCTF.Models.Data;
using GZCTF.Utils;
using Xunit;

namespace GZCTF.Test.UnitTests.Models;

public class UserMetadataFieldValueTests
{
    private static JsonDocument Doc(string json) => JsonDocument.Parse(json);

    private static void AssertFieldValue(UserMetadataFieldType type, string json,
        UserMetadataFieldValueType expectedType, string expectedValue)
    {
        var field = new UserMetadataField { Key = "field", Type = type };
        var value = field.GetFieldValue(new SortedDictionary<string, JsonDocument?>
        {
            ["field"] = Doc(json)
        });
        using (value)
        {
            Assert.Equal(expectedType, value.Type);
            Assert.Equal(expectedValue, value.ToString());
        }
    }

    [Fact]
    public void GetFieldValue_MapsAllFieldTypes()
    {
        foreach (var type in new[]
                 {
                     UserMetadataFieldType.Text,
                     UserMetadataFieldType.TextArea,
                     UserMetadataFieldType.Email,
                     UserMetadataFieldType.Url,
                     UserMetadataFieldType.Phone,
                     UserMetadataFieldType.Select
                 })
            AssertFieldValue(type, "\"value\"", UserMetadataFieldValueType.String, "value");

        AssertFieldValue(UserMetadataFieldType.Number, "42", UserMetadataFieldValueType.Number, "42");
        AssertFieldValue(UserMetadataFieldType.Boolean, "true", UserMetadataFieldValueType.Boolean, "true");
        AssertFieldValue(UserMetadataFieldType.Boolean, "false", UserMetadataFieldValueType.Boolean, "false");
        AssertFieldValue(UserMetadataFieldType.MultiSelect, "[\"a\",\"b\"]",
            UserMetadataFieldValueType.StringArray, "a, b");
        AssertFieldValue(UserMetadataFieldType.MultiSelect, "[\"a\",null]",
            UserMetadataFieldValueType.StringArray, "a, ");
        AssertFieldValue(UserMetadataFieldType.Date, "1704067200000",
            UserMetadataFieldValueType.DateTime, "1704067200000");
        AssertFieldValue(UserMetadataFieldType.DateTime, "1704067200000",
            UserMetadataFieldValueType.DateTime, "1704067200000");
    }

    [Fact]
    public void GetFieldValue_ReturnsNullForMissingOrMismatchedValues()
    {
        var textField = new UserMetadataField { Key = "field", Type = UserMetadataFieldType.Text };
        Assert.Equal(UserMetadataFieldValueType.Null, textField.GetFieldValue(null).Type);
        Assert.Equal(UserMetadataFieldValueType.Null,
            textField.GetFieldValue(new SortedDictionary<string, JsonDocument?>()).Type);
        Assert.Equal(UserMetadataFieldValueType.Null,
            textField.GetFieldValue(new SortedDictionary<string, JsonDocument?> { ["field"] = null }).Type);

        var wrongText = textField.GetFieldValue(new SortedDictionary<string, JsonDocument?>
        {
            ["field"] = Doc("42")
        });
        Assert.Equal(UserMetadataFieldValueType.Null, wrongText.Type);

        var boolField = new UserMetadataField { Key = "field", Type = UserMetadataFieldType.Boolean };
        var wrongBool = boolField.GetFieldValue(new SortedDictionary<string, JsonDocument?>
        {
            ["field"] = Doc("\"true\"")
        });
        Assert.Equal(UserMetadataFieldValueType.Null, wrongBool.Type);

        var arrayField = new UserMetadataField { Key = "field", Type = UserMetadataFieldType.MultiSelect };
        var wrongArray = arrayField.GetFieldValue(new SortedDictionary<string, JsonDocument?>
        {
            ["field"] = Doc("\"value\"")
        });
        Assert.Equal(UserMetadataFieldValueType.Null, wrongArray.Type);
    }

    [Fact]
    public void ToString_HandlesAllJsonKindsAndDisposedDocuments()
    {
        Assert.Equal(string.Empty, UserMetadataFieldValue.Null.ToString());

        using var objectDoc = Doc("{\"a\":1}");
        var objectValue = new UserMetadataFieldValue(UserMetadataFieldValueType.String, objectDoc);
        Assert.Equal(string.Empty, objectValue.ToString());

        var disposedDoc = Doc("\"x\"");
        disposedDoc.Dispose();
        var disposedValue = new UserMetadataFieldValue(UserMetadataFieldValueType.String, disposedDoc);
        Assert.Equal(string.Empty, disposedValue.ToString());
    }

    [Fact]
    public void Dispose_ReleasesJsonDocuments()
    {
        var fieldDoc = Doc("\"x\"");
        var field = new UserMetadataField { Key = "field", DisplayName = "Field", DefaultValue = fieldDoc };
        field.Dispose();
        Assert.Throws<ObjectDisposedException>(() => _ = fieldDoc.RootElement.ValueKind);

        var valueDoc = Doc("\"x\"");
        var value = new UserMetadataFieldValue(UserMetadataFieldValueType.String, valueDoc);
        value.Dispose();
        Assert.Throws<ObjectDisposedException>(() => _ = valueDoc.RootElement.ValueKind);

        var emptyField = new UserMetadataField { Key = "field", DisplayName = "Field", DefaultValue = null };
        emptyField.Dispose();

        UserMetadataFieldValue.Null.Dispose();
    }

    [Fact]
    public void UnsupportedFieldType_Throws()
    {
        var invalidType = (UserMetadataFieldType)byte.MaxValue;
        var field = new UserMetadataField { Key = "field", Type = invalidType };

        Assert.Throws<ArgumentOutOfRangeException>(() => invalidType.GetFieldValueType());

        using var doc = Doc("\"value\"");
        Assert.Throws<ArgumentOutOfRangeException>(() => field.Validate(doc, Server.StaticLocalizer, out _));
    }
}
