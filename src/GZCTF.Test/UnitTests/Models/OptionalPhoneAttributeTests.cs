using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using GZCTF.Models.Request.Account;
using GZCTF.Models.Request.Admin;
using GZCTF.Utils;
using Xunit;

namespace GZCTF.Test.UnitTests.Models;

public class OptionalPhoneAttributeTests
{
    [Theory]
    [InlineData(null, true)]
    [InlineData("", true)]
    [InlineData("   ", true)]
    [InlineData("+86 138 0000 0000", true)]
    [InlineData("not-a-phone", false)]
    public void OptionalPhone_Validates(string? value, bool expected)
    {
        var attribute = new OptionalPhoneAttribute();
        Assert.Equal(expected, attribute.IsValid(value));
    }

    [Fact]
    public void Models_AllowEmptyPhone()
    {
        var adminModel = new AdminUserInfoModel { Phone = "" };
        var adminResults = new List<ValidationResult>();
        Assert.True(Validator.TryValidateObject(adminModel, new ValidationContext(adminModel), adminResults, true));

        var profileModel = new ProfileUpdateModel { Phone = "" };
        var profileResults = new List<ValidationResult>();
        Assert.True(
            Validator.TryValidateObject(profileModel, new ValidationContext(profileModel), profileResults, true)
        );
    }

    [Fact]
    public void Models_RejectMalformedPhone()
    {
        var adminModel = new AdminUserInfoModel { Phone = "not-a-phone" };
        var adminResults = new List<ValidationResult>();
        Assert.False(Validator.TryValidateObject(adminModel, new ValidationContext(adminModel), adminResults, true));

        var profileModel = new ProfileUpdateModel { Phone = "not-a-phone" };
        var profileResults = new List<ValidationResult>();
        Assert.False(
            Validator.TryValidateObject(profileModel, new ValidationContext(profileModel), profileResults, true)
        );
    }
}
