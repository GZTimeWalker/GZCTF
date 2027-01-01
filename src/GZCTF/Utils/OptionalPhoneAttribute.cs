using System.ComponentModel.DataAnnotations;

namespace GZCTF.Utils;

/// <summary>
/// Phone number validation that accepts empty values, matching the stored representation
/// of users without a phone number while still validating non-empty input.
/// </summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Parameter)]
public sealed class OptionalPhoneAttribute : ValidationAttribute
{
    private static readonly PhoneAttribute PhoneValidator = new();

    public override bool IsValid(object? value)
        => (value is string text && string.IsNullOrWhiteSpace(text)) || PhoneValidator.IsValid(value);
}
