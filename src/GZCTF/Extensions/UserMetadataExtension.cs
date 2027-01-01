using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Localization;

namespace GZCTF.Extensions;

public static class UserMetadataExtension
{
    private const long MillisecondsPerDay = 86_400_000L;
    private const long MaxJavaScriptTimestamp = 8_640_000_000_000_000L;

    extension(UserMetadataFieldType type)
    {
        public UserMetadataFieldValueType GetFieldValueType() =>
            type switch
            {
                UserMetadataFieldType.Number => UserMetadataFieldValueType.Number,
                UserMetadataFieldType.Boolean => UserMetadataFieldValueType.Boolean,
                UserMetadataFieldType.Text => UserMetadataFieldValueType.String,
                UserMetadataFieldType.TextArea => UserMetadataFieldValueType.String,
                UserMetadataFieldType.Email => UserMetadataFieldValueType.String,
                UserMetadataFieldType.Url => UserMetadataFieldValueType.String,
                UserMetadataFieldType.Phone => UserMetadataFieldValueType.String,
                UserMetadataFieldType.Select => UserMetadataFieldValueType.String,
                UserMetadataFieldType.Date => UserMetadataFieldValueType.DateTime,
                UserMetadataFieldType.MultiSelect => UserMetadataFieldValueType.StringArray,
                UserMetadataFieldType.DateTime => UserMetadataFieldValueType.DateTime,
                _ => throw new ArgumentOutOfRangeException(nameof(type), type, null)
            };
    }

    extension(UserMetadataField field)
    {
        public bool Validate(JsonDocument? value, IStringLocalizer<Program> localizer,
            [MaybeNullWhen(true)] out string error) =>
            ValidateValue(field, value, localizer, enforceRequired: true, out error);

        /// <summary>
        /// Validate a default value; empty values are valid even for required fields.
        /// </summary>
        public bool ValidateDefaultValue(JsonDocument? value, IStringLocalizer<Program> localizer,
            [MaybeNullWhen(true)] out string error) =>
            ValidateValue(field, value, localizer, enforceRequired: false, out error);
    }

    private static bool ValidateValue(UserMetadataField field, JsonDocument? value,
        IStringLocalizer<Program> localizer, bool enforceRequired,
        [MaybeNullWhen(true)] out string error)
    {
        error = null;
        var required = enforceRequired && field.Required;

        if (value is null or { RootElement.ValueKind: JsonValueKind.Null or JsonValueKind.Undefined })
        {
            if (!required)
                return true;

            error = localizer[nameof(Resources.Program.Model_FieldRequired)];
            return false;
        }

        var root = value.RootElement;

        switch (field.Type)
        {
            case UserMetadataFieldType.Text:
            case UserMetadataFieldType.TextArea:
            case UserMetadataFieldType.Email:
            case UserMetadataFieldType.Url:
            case UserMetadataFieldType.Phone:
                if (root.ValueKind != JsonValueKind.String)
                {
                    error = localizer[nameof(Resources.Program.Model_ValueMustBeString)];
                    return false;
                }

                string strVal = root.GetString() ?? "";

                if (required && string.IsNullOrWhiteSpace(strVal))
                {
                    error = localizer[nameof(Resources.Program.Model_FieldRequired)];
                    return false;
                }

                if (field.MaxLength.HasValue && strVal.Length > field.MaxLength.Value)
                {
                    error = localizer[nameof(Resources.Program.Model_ValueExceedsMaxLength), field.MaxLength.Value];
                    return false;
                }

                if (field.CompiledPattern is { } pattern)
                {
                    try
                    {
                        if (!pattern.IsMatch(strVal))
                        {
                            error = localizer[nameof(Resources.Program.Model_ValuePatternMismatch)];
                            return false;
                        }
                    }
                    catch (RegexMatchTimeoutException)
                    {
                        error = localizer[nameof(Resources.Program.Model_ValuePatternTimeout)];
                        return false;
                    }
                }

                break;

            case UserMetadataFieldType.Number:
                if (root.ValueKind != JsonValueKind.Number)
                {
                    error = localizer[nameof(Resources.Program.Model_ValueMustBeNumber)];
                    return false;
                }

                if (root.TryGetDouble(out double intVal))
                {
                    if (field.MinValue.HasValue && intVal < field.MinValue.Value)
                    {
                        error = localizer[nameof(Resources.Program.Model_ValueMustBeAtLeast), field.MinValue.Value];
                        return false;
                    }

                    if (field.MaxValue.HasValue && intVal > field.MaxValue.Value)
                    {
                        error = localizer[nameof(Resources.Program.Model_ValueMustBeAtMost), field.MaxValue.Value];
                        return false;
                    }
                }

                break;

            case UserMetadataFieldType.Boolean:
                if (root is not { ValueKind: JsonValueKind.True or JsonValueKind.False })
                {
                    error = localizer[nameof(Resources.Program.Model_ValueMustBeBoolean)];
                    return false;
                }

                break;

            case UserMetadataFieldType.Select:
                if (root.ValueKind != JsonValueKind.String)
                {
                    error = localizer[nameof(Resources.Program.Model_ValueMustBeString)];
                    return false;
                }

                string selected = root.GetString() ?? "";
                if (required && string.IsNullOrWhiteSpace(selected))
                {
                    error = localizer[nameof(Resources.Program.Model_FieldRequired)];
                    return false;
                }

                if (field.Options != null && !field.Options.Contains(selected))
                {
                    error = localizer[nameof(Resources.Program.Model_InvalidOptionSelected)];
                    return false;
                }

                break;

            case UserMetadataFieldType.MultiSelect:
                if (root.ValueKind != JsonValueKind.Array)
                {
                    error = localizer[nameof(Resources.Program.Model_ValueMustBeArray)];
                    return false;
                }

                var hasNonBlankValue = false;
                foreach (var item in root.EnumerateArray())
                {
                    if (item.ValueKind != JsonValueKind.String)
                    {
                        error = localizer[nameof(Resources.Program.Model_ArrayItemsMustBeStrings)];
                        return false;
                    }

                    string itemStr = item.GetString() ?? "";
                    if (!string.IsNullOrWhiteSpace(itemStr))
                        hasNonBlankValue = true;

                    if (field.Options == null || field.Options.Contains(itemStr))
                        continue;

                    error = localizer[nameof(Resources.Program.Model_InvalidOptionSelectedWithValue), itemStr];
                    return false;
                }

                if (required && !hasNonBlankValue)
                {
                    error = localizer[nameof(Resources.Program.Model_FieldRequired)];
                    return false;
                }

                break;

            case UserMetadataFieldType.DateTime:
                if (root.ValueKind != JsonValueKind.Number || !root.TryGetInt64(out long dateTimeValue) ||
                    dateTimeValue < -MaxJavaScriptTimestamp || dateTimeValue > MaxJavaScriptTimestamp)
                {
                    error = localizer[nameof(Resources.Program.Model_ValueMustBeDateTime)];
                    return false;
                }

                break;

            case UserMetadataFieldType.Date:
                // Date-only values must be UTC midnight timestamps.
                if (root.ValueKind != JsonValueKind.Number || !root.TryGetInt64(out long dateValue) ||
                    dateValue < -MaxJavaScriptTimestamp || dateValue > MaxJavaScriptTimestamp ||
                    dateValue % MillisecondsPerDay != 0)
                {
                    error = localizer[nameof(Resources.Program.Model_ValueMustBeDate)];
                    return false;
                }

                break;

            default:
                throw new ArgumentOutOfRangeException(nameof(field.Type));
        }

        return true;
    }

    extension(UserInfo user)
    {
        /// <summary>
        /// Update user metadata by user input
        /// </summary>
        /// <param name="metadata">The new metadata from user</param>
        /// <param name="localizer">String localizer for error messages</param>
        /// <param name="fieldDefs">Field definitions</param>
        /// <param name="errorResponse">Error response if validation fails</param>
        /// <returns>>True if update is successful, false otherwise</returns>
        internal bool UpdateUserMetadataByUser(MetadataStore metadata,
            IStringLocalizer<Program> localizer,
            Dictionary<string, UserMetadataField> fieldDefs,
            [MaybeNullWhen(true)] out string errorResponse)
        {
            var newMetadata = new MetadataStore();

            foreach ((var key, JsonDocument? value) in metadata)
            {
                if (!fieldDefs.TryGetValue(key, out var field) || field.Locked)
                    continue;

                if (!field.Validate(value, localizer, out var error))
                {
                    errorResponse = localizer[nameof(Resources.Program.Model_FieldValidationFailed),
                        field.DisplayName, error];
                    return false;
                }

                newMetadata[key] = value;
            }

            if (user.Metadata is not null)
            {
                foreach ((var key, JsonDocument? value) in user.Metadata)
                {
                    if (fieldDefs.TryGetValue(key, out var field) && field.Locked)
                        newMetadata[key] = value;
                }
            }

            // The store is replaced, so every editable required field must be present
            // in the final result; locked fields are left to privileged flows.
            foreach ((var key, var field) in fieldDefs)
            {
                if (!field.Required || field.Locked)
                    continue;

                newMetadata.TryGetValue(key, out var finalValue);
                if (!field.Validate(finalValue, localizer, out var error))
                {
                    errorResponse = localizer[nameof(Resources.Program.Model_FieldValidationFailed),
                        field.DisplayName, error];
                    return false;
                }
            }

            user.Metadata = newMetadata;
            errorResponse = null;
            return true;
        }

        /// <summary>
        /// Update user metadata by admin input
        /// </summary>
        /// <param name="metadata">The new metadata from user</param>
        /// <param name="localizer">String localizer for error messages</param>
        /// <param name="fieldDefs">Field definitions</param>
        /// <param name="errorResponse">Error response if validation fails</param>
        /// <returns>>True if update is successful, false otherwise</returns>
        internal bool UpdateUserMetadataByAdmin(MetadataStore metadata,
            IStringLocalizer<Program> localizer,
            Dictionary<string, UserMetadataField> fieldDefs,
            [MaybeNullWhen(true)] out string errorResponse)
        {
            var newMetadata = new MetadataStore();

            foreach ((var key, JsonDocument? value) in metadata)
            {
                if (!fieldDefs.TryGetValue(key, out var field))
                    continue;

                if (!field.Validate(value, localizer, out var error))
                {
                    errorResponse = localizer[nameof(Resources.Program.Model_FieldValidationFailed),
                        field.DisplayName, error];
                    return false;
                }

                newMetadata[key] = value;
            }

            if (user.Metadata is not null)
            {
                foreach ((var key, JsonDocument? value) in user.Metadata)
                {
                    if (!newMetadata.ContainsKey(key) && fieldDefs.ContainsKey(key))
                        newMetadata[key] = value;
                }
            }

            user.Metadata = newMetadata;
            errorResponse = null;
            return true;
        }
    }
}

public sealed record UserMetadataFieldValue(UserMetadataFieldValueType Type, JsonDocument? Value) : IDisposable
{
    public static readonly UserMetadataFieldValue Null = new(UserMetadataFieldValueType.Null, null);

    public override string ToString()
    {
        try
        {
            if (Value is null)
                return string.Empty;

            var root = Value.RootElement;
            return root.ValueKind switch
            {
                JsonValueKind.String => root.GetString() ?? string.Empty,
                JsonValueKind.Number => root.GetRawText(),
                JsonValueKind.True => "true",
                JsonValueKind.False => "false",
                JsonValueKind.Array => string.Join(", ",
                    root.EnumerateArray().Select(e => e.GetString() ?? string.Empty)),
                _ => string.Empty,
            };
        }
        catch (Exception)
        {
            return string.Empty;
        }
    }

    public void Dispose() => Value?.Dispose();
}
