using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using GZCTF.Extensions;
using GZCTF.Models.Data;
using GZCTF.Utils;
using Microsoft.Extensions.Localization;
using Xunit;

namespace GZCTF.Test.UnitTests.Models;

public class UserMetadataFieldValidationTests
{
    private readonly IStringLocalizer<Program> _localizer = Server.StaticLocalizer;

    [Fact]
    public void Validate_RequiredField_NullValue_ReturnsFalse()
    {
        var field = new UserMetadataField { Key = "test", Required = true, Type = UserMetadataFieldType.Text };
        var value = JsonSerializer.Deserialize<JsonDocument>("null");

        var result = field.Validate(value, _localizer, out var error);

        Assert.False(result);
        Assert.Equal("Field is required", error);
    }

    [Fact]
    public void Validate_RequiredField_EmptyString_ReturnsFalse()
    {
        var field = new UserMetadataField { Key = "test", Required = true, Type = UserMetadataFieldType.Text };
        var value = JsonSerializer.Deserialize<JsonDocument>("\"\"");

        var result = field.Validate(value, _localizer, out var error);

        Assert.False(result);
        Assert.Equal("Field is required", error);
    }

    [Fact]
    public void Validate_TextField_MaxLength_ReturnsFalse()
    {
        var field = new UserMetadataField { Key = "test", Type = UserMetadataFieldType.Text, MaxLength = 5 };
        var value = JsonSerializer.Deserialize<JsonDocument>("\"123456\"");

        var result = field.Validate(value, _localizer, out var error);

        Assert.False(result);
        Assert.Equal("Value exceeds maximum length of 5", error);
    }

    [Fact]
    public void Validate_TextField_Pattern_ReturnsFalse()
    {
        var field = new UserMetadataField { Key = "test", Type = UserMetadataFieldType.Text, Pattern = "^[0-9]+$" };
        var value = JsonSerializer.Deserialize<JsonDocument>("\"abc\"");

        var result = field.Validate(value, _localizer, out var error);

        Assert.False(result);
        Assert.Equal("Value does not match the required pattern", error);
    }

    [Fact]
    public void Validate_NumberField_MinValue_ReturnsFalse()
    {
        var field = new UserMetadataField { Key = "test", Type = UserMetadataFieldType.Number, MinValue = 10 };
        var value = JsonSerializer.Deserialize<JsonDocument>("5");

        var result = field.Validate(value, _localizer, out var error);

        Assert.False(result);
        Assert.Equal("Value must be at least 10", error);
    }

    [Fact]
    public void Validate_NumberField_MaxValue_ReturnsFalse()
    {
        var field = new UserMetadataField { Key = "test", Type = UserMetadataFieldType.Number, MaxValue = 10 };
        var value = JsonSerializer.Deserialize<JsonDocument>("15");

        var result = field.Validate(value, _localizer, out var error);

        Assert.False(result);
        Assert.Equal("Value must be at most 10", error);
    }

    [Fact]
    public void Validate_SelectField_InvalidOption_ReturnsFalse()
    {
        var field = new UserMetadataField { Key = "test", Type = UserMetadataFieldType.Select, Options = ["A", "B"] };
        var value = JsonSerializer.Deserialize<JsonDocument>("\"C\"");

        var result = field.Validate(value, _localizer, out var error);

        Assert.False(result);
        Assert.Equal("Invalid option selected", error);
    }

    [Fact]
    public void Validate_MultiSelectField_InvalidOption_ReturnsFalse()
    {
        var field = new UserMetadataField
        {
            Key = "test",
            Type = UserMetadataFieldType.MultiSelect,
            Options = ["A", "B"]
        };
        var value = JsonSerializer.Deserialize<JsonDocument>("[\"A\", \"C\"]");

        var result = field.Validate(value, _localizer, out var error);

        Assert.False(result);
        Assert.Equal("Invalid option selected: C", error);
    }

    [Fact]
    public void Validate_ValidInput_ReturnsTrue()
    {
        var field = new UserMetadataField { Key = "test", Type = UserMetadataFieldType.Text, Required = true };
        var value = JsonSerializer.Deserialize<JsonDocument>("\"valid\"");

        var result = field.Validate(value, _localizer, out var error);

        Assert.True(result);
        Assert.Null(error);
    }

    [Fact]
    public void Validate_OptionalLiteralNull_ReturnsTrue()
    {
        var field = new UserMetadataField { Key = "test", Type = UserMetadataFieldType.Text };

        var result = field.Validate(null, _localizer, out var error);

        Assert.True(result);
        Assert.Null(error);
    }

    [Fact]
    public void Validate_JsonNullDocument_RespectsRequiredFlag()
    {
        using var value = JsonDocument.Parse("null");
        var optional = new UserMetadataField { Key = "test", Type = UserMetadataFieldType.Text };
        var required = new UserMetadataField { Key = "test", Type = UserMetadataFieldType.Text, Required = true };

        Assert.True(optional.Validate(value, _localizer, out var optionalError));
        Assert.Null(optionalError);

        Assert.False(required.Validate(value, _localizer, out var requiredError));
        Assert.NotNull(requiredError);
    }

    [Fact]
    public void Validate_RequiredMultiSelect_EmptyArray_ReturnsFalse()
    {
        var field = new UserMetadataField
        {
            Key = "test",
            Type = UserMetadataFieldType.MultiSelect,
            Required = true,
            Options = ["A", "B"]
        };
        using var value = JsonDocument.Parse("[]");

        var result = field.Validate(value, _localizer, out var error);

        Assert.False(result);
        Assert.Equal("Field is required", error);
    }

    [Fact]
    public void Validate_OptionalMultiSelect_EmptyArray_ReturnsTrue()
    {
        var field = new UserMetadataField
        {
            Key = "test",
            Type = UserMetadataFieldType.MultiSelect,
            Options = ["A", "B"]
        };
        using var value = JsonDocument.Parse("[]");

        Assert.True(field.Validate(value, _localizer, out var error));
        Assert.Null(error);
    }

    [Fact]
    public void Validate_PathologicalPattern_TimesOut_ReturnsFalse()
    {
        var field = new UserMetadataField
        {
            Key = "test",
            Type = UserMetadataFieldType.Text,
            Pattern = "^(a+)+$"
        };
        using var value = JsonSerializer.SerializeToDocument(new string('a', 40) + "!");

        var result = field.Validate(value, _localizer, out var error);

        Assert.False(result);
        Assert.Equal("Value validation timed out", error);
    }

    [Fact]
    public void ValidateDefaultValue_RequiredField_EmptyDefault_ReturnsTrue()
    {
        var textField = new UserMetadataField
        {
            Key = "test",
            Type = UserMetadataFieldType.Text,
            Required = true,
            MaxLength = 5
        };
        var multiSelectField = new UserMetadataField
        {
            Key = "test",
            Type = UserMetadataFieldType.MultiSelect,
            Required = true,
            Options = ["A", "B"]
        };
        using var emptyString = JsonDocument.Parse("\"\"");
        using var emptyArray = JsonDocument.Parse("[]");

        Assert.True(textField.ValidateDefaultValue(null, _localizer, out var nullError));
        Assert.Null(nullError);
        Assert.True(textField.ValidateDefaultValue(emptyString, _localizer, out var textError));
        Assert.Null(textError);
        Assert.True(multiSelectField.ValidateDefaultValue(emptyArray, _localizer, out var multiError));
        Assert.Null(multiError);
    }

    [Fact]
    public void ValidateDefaultValue_ViolatesConstraints_ReturnsFalse()
    {
        using var wrongType = JsonDocument.Parse("123");
        using var longValue = JsonDocument.Parse("\"abcde\"");
        using var patternValue = JsonDocument.Parse("\"ABC\"");
        using var lowNumber = JsonDocument.Parse("0");
        using var badOption = JsonDocument.Parse("\"C\"");

        var textField = new UserMetadataField
        {
            Key = "test",
            Type = UserMetadataFieldType.Text,
            MaxLength = 3,
            Pattern = "^[a-z]+$"
        };
        Assert.False(textField.ValidateDefaultValue(wrongType, _localizer, out var typeError));
        Assert.Equal("Value must be a string", typeError);
        Assert.False(textField.ValidateDefaultValue(longValue, _localizer, out var lengthError));
        Assert.Equal("Value exceeds maximum length of 3", lengthError);
        Assert.False(textField.ValidateDefaultValue(patternValue, _localizer, out var patternError));
        Assert.Equal("Value does not match the required pattern", patternError);

        var numberField = new UserMetadataField
        {
            Key = "test",
            Type = UserMetadataFieldType.Number,
            MinValue = 1,
            MaxValue = 5
        };
        Assert.False(numberField.ValidateDefaultValue(lowNumber, _localizer, out var rangeError));
        Assert.Equal("Value must be at least 1", rangeError);

        var selectField = new UserMetadataField
        {
            Key = "test",
            Type = UserMetadataFieldType.Select,
            Options = ["A", "B"]
        };
        Assert.False(selectField.ValidateDefaultValue(badOption, _localizer, out var optionError));
        Assert.Equal("Invalid option selected", optionError);

        var validField = new UserMetadataField
        {
            Key = "test",
            Type = UserMetadataFieldType.Text,
            MaxLength = 3,
            Pattern = "^[a-z]+$"
        };
        using var validValue = JsonDocument.Parse("\"abc\"");
        Assert.True(validField.ValidateDefaultValue(validValue, _localizer, out var validError));
        Assert.Null(validError);
    }

    [Fact]
    public void Validate_DateField_UtcMidnight_ReturnsTrue()
    {
        var field = new UserMetadataField { Key = "test", Type = UserMetadataFieldType.Date };
        using var value = JsonSerializer.SerializeToDocument(1704067200000L);

        Assert.True(field.Validate(value, _localizer, out var error));
        Assert.Null(error);
    }

    [Fact]
    public void Validate_DateField_NonMidnight_ReturnsFalse()
    {
        var field = new UserMetadataField { Key = "test", Type = UserMetadataFieldType.Date };
        using var value = JsonSerializer.SerializeToDocument(1767283200000L);

        Assert.False(field.Validate(value, _localizer, out var error));
        Assert.Equal("Value must be a date at UTC midnight", error);
    }

    [Fact]
    public void Validate_DateField_NonIntegerNumber_ReturnsFalse()
    {
        var field = new UserMetadataField { Key = "test", Type = UserMetadataFieldType.Date };
        using var value = JsonDocument.Parse("1.5");

        Assert.False(field.Validate(value, _localizer, out var error));
        Assert.Equal("Value must be a date at UTC midnight", error);
    }

    [Fact]
    public void Validate_DateTimeField_AcceptsArbitraryTimestamp()
    {
        var field = new UserMetadataField { Key = "test", Type = UserMetadataFieldType.DateTime };
        using var value = JsonSerializer.SerializeToDocument(1767283200000L);

        Assert.True(field.Validate(value, _localizer, out var error));
        Assert.Null(error);
    }

    [Fact]
    public void Validate_TimestampsOutsideJavaScriptRange_ReturnFalse()
    {
        var dateField = new UserMetadataField { Key = "test", Type = UserMetadataFieldType.Date };
        var dateTimeField = new UserMetadataField { Key = "test", Type = UserMetadataFieldType.DateTime };
        using var dateOutOfRange = JsonSerializer.SerializeToDocument(8640000086400000L);
        using var dateTimeOutOfRange = JsonDocument.Parse("8640000000000001");
        using var dateTimeNegativeOutOfRange = JsonDocument.Parse("-8640000000000001");

        Assert.False(dateField.Validate(dateOutOfRange, _localizer, out var dateError));
        Assert.Equal("Value must be a date at UTC midnight", dateError);
        Assert.False(dateTimeField.Validate(dateTimeOutOfRange, _localizer, out var dateTimeError));
        Assert.Equal("Value must be a valid datetime", dateTimeError);
        Assert.False(dateTimeField.Validate(dateTimeNegativeOutOfRange, _localizer, out var negativeError));
        Assert.Equal("Value must be a valid datetime", negativeError);
    }

    [Fact]
    public void Validate_RequiredSelect_BlankSelection_ReturnsFalse()
    {
        var field = new UserMetadataField
        {
            Key = "test",
            Type = UserMetadataFieldType.Select,
            Required = true,
            Options = ["", "A"]
        };
        using var empty = JsonSerializer.SerializeToDocument("");
        using var whitespace = JsonSerializer.SerializeToDocument(" ");
        using var valid = JsonSerializer.SerializeToDocument("A");

        Assert.False(field.Validate(empty, _localizer, out var emptyError));
        Assert.Equal("Field is required", emptyError);
        Assert.False(field.Validate(whitespace, _localizer, out var whitespaceError));
        Assert.Equal("Field is required", whitespaceError);
        Assert.True(field.Validate(valid, _localizer, out var validError));
        Assert.Null(validError);
    }

    [Fact]
    public void Validate_RequiredMultiSelect_BlankSelections_ReturnsFalse()
    {
        var field = new UserMetadataField
        {
            Key = "test",
            Type = UserMetadataFieldType.MultiSelect,
            Required = true,
            Options = ["", " ", "A"]
        };
        using var emptyItem = JsonSerializer.SerializeToDocument(new[] { "" });
        using var whitespaceItem = JsonSerializer.SerializeToDocument(new[] { " " });
        using var blankItems = JsonSerializer.SerializeToDocument(new[] { "", " " });
        using var valid = JsonSerializer.SerializeToDocument(new[] { "", "A" });

        Assert.False(field.Validate(emptyItem, _localizer, out var emptyError));
        Assert.Equal("Field is required", emptyError);
        Assert.False(field.Validate(whitespaceItem, _localizer, out var whitespaceError));
        Assert.Equal("Field is required", whitespaceError);
        Assert.False(field.Validate(blankItems, _localizer, out var blankError));
        Assert.Equal("Field is required", blankError);
        Assert.True(field.Validate(valid, _localizer, out var validError));
        Assert.Null(validError);
    }

    [Fact]
    public void ValidateDefaultValue_DateField_RequiresUtcMidnight()
    {
        var dateField = new UserMetadataField
        {
            Key = "test",
            Type = UserMetadataFieldType.Date,
            Required = true
        };
        var dateTimeField = new UserMetadataField
        {
            Key = "test",
            Type = UserMetadataFieldType.DateTime,
            Required = true
        };
        using var midnight = JsonSerializer.SerializeToDocument(1704067200000L);
        using var nonMidnight = JsonSerializer.SerializeToDocument(1767283200000L);

        Assert.True(dateField.ValidateDefaultValue(null, _localizer, out var nullError));
        Assert.Null(nullError);
        Assert.True(dateField.ValidateDefaultValue(midnight, _localizer, out var midnightError));
        Assert.Null(midnightError);
        Assert.False(dateField.ValidateDefaultValue(nonMidnight, _localizer, out var nonMidnightError));
        Assert.Equal("Value must be a date at UTC midnight", nonMidnightError);
        Assert.True(dateTimeField.ValidateDefaultValue(nonMidnight, _localizer, out var dateTimeError));
        Assert.Null(dateTimeError);
    }

    [Theory]
    [InlineData("realName")]
    [InlineData("stdNumber")]
    [InlineData("bio")]
    [InlineData("email")]
    [InlineData("phone")]
    [InlineData("department-1_x")]
    public void KeyValidation_AllowsSeededAndRouteSafeKeys(string key)
    {
        var field = new UserMetadataField { Key = key, DisplayName = "Field" };
        var results = new List<ValidationResult>();

        Assert.True(Validator.TryValidateObject(field, new ValidationContext(field), results,
            validateAllProperties: true));
        Assert.Empty(results);
    }

    [Theory]
    [InlineData("bad key")]
    [InlineData("bad/key")]
    [InlineData("bad.key")]
    [InlineData("用户字段")]
    [InlineData("bad\nkey")]
    [InlineData("")]
    public void KeyValidation_RejectsNonRouteSafeKeys(string key)
    {
        var field = new UserMetadataField { Key = key, DisplayName = "Field" };
        var results = new List<ValidationResult>();

        Assert.False(Validator.TryValidateObject(field, new ValidationContext(field), results,
            validateAllProperties: true));
        Assert.NotEmpty(results);
    }

    [Fact]
    public void KeyValidation_InvalidKey_UsesLocalizedMessage()
    {
        var field = new UserMetadataField { Key = "bad key", DisplayName = "Field" };
        var results = new List<ValidationResult>();

        Validator.TryValidateObject(field, new ValidationContext(field), results, validateAllProperties: true);

        Assert.Contains(results, result =>
            result.ErrorMessage == "Field key may only contain letters, digits, underscores and hyphens");
    }
}
