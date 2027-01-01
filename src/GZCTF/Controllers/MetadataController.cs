using GZCTF.Extensions;
using GZCTF.Middlewares;
using GZCTF.Repositories.Interface;
using GZCTF.Utils;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;

namespace GZCTF.Controllers;

/// <summary>
/// User metadata field management APIs
/// </summary>
[Route("api/admin/[controller]")]
[ApiController]
[RequireAdmin]
public class MetadataController(IUserMetadataFieldRepository metadataRepository, IStringLocalizer<Program> localizer)
    : ControllerBase
{
    /// <summary>
    /// Get all metadata fields
    /// </summary>
    /// <param name="token"></param>
    /// <returns></returns>
    [HttpGet]
    [ProducesResponseType(typeof(UserMetadataField[]), StatusCodes.Status200OK)]
    public async Task<IEnumerable<UserMetadataField>> Get(CancellationToken token)
    {
        var fields = await metadataRepository.GetAllAsync(token);
        return fields.Values;
    }

    /// <summary>
    /// Create a new metadata field
    /// </summary>
    /// <param name="field"></param>
    /// <param name="token"></param>
    /// <returns></returns>
    [HttpPost]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(RequestResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create([FromBody] UserMetadataField field, CancellationToken token)
    {
        if (await metadataRepository.GetByKeyAsync(field.Key, token) != null)
            return BadRequest(new RequestResponse(localizer[nameof(Resources.Program.Model_FieldKeyAlreadyExists)]));

        // Only built-in fields may bind to account attributes.
        field.Source = UserMetadataFieldSource.Custom;

        if (ValidateFieldDefinition(field) is { } error)
            return error;

        await metadataRepository.CreateAsync(field, token);
        return Ok();
    }

    /// <summary>
    /// Update a metadata field
    /// </summary>
    /// <param name="key"></param>
    /// <param name="field"></param>
    /// <param name="token"></param>
    /// <returns></returns>
    [HttpPut("{key}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(RequestResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(string key, [FromBody] UserMetadataField field, CancellationToken token)
    {
        if (key != field.Key)
            return BadRequest(new RequestResponse(localizer[nameof(Resources.Program.Model_KeyMismatch)]));

        var existing = await metadataRepository.GetByKeyAsync(key, token);
        if (existing == null)
            return NotFound();

        // Source is immutable after creation.
        field.Source = existing.Source;

        if (existing.Source != UserMetadataFieldSource.Custom)
        {
            // Built-in fields are bound to fixed account attributes. Only display
            // settings (name, order, visibility) may be changed by administrators.
            field.Type = existing.Type;
            field.Required = existing.Required;
            field.Locked = existing.Locked;
            field.DefaultValue = existing.DefaultValue;
            field.MaxLength = existing.MaxLength;
            field.MinValue = existing.MinValue;
            field.MaxValue = existing.MaxValue;
            field.Options = existing.Options;
            field.Pattern = existing.Pattern;
        }

        if (ValidateFieldDefinition(field) is { } error)
            return error;

        await metadataRepository.UpdateAsync(field, token);
        return Ok();
    }

    /// <summary>
    /// Delete a metadata field
    /// </summary>
    /// <param name="key"></param>
    /// <param name="token"></param>
    /// <returns></returns>
    [HttpDelete("{key}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(RequestResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Delete(string key, CancellationToken token)
    {
        var existing = await metadataRepository.GetByKeyAsync(key, token);
        if (existing is { Source: not UserMetadataFieldSource.Custom })
            return BadRequest(new RequestResponse(localizer[nameof(Resources.Program.Model_BuiltinFieldNotDeletable)]));

        await metadataRepository.DeleteAsync(key, token);
        return Ok();
    }

    private IActionResult? ValidateFieldDefinition(UserMetadataField field)
    {
        if (field.Type == UserMetadataFieldType.Number &&
            field.MinValue.HasValue && field.MaxValue.HasValue &&
            field.MinValue.Value > field.MaxValue.Value)
            return BadRequest(new RequestResponse(localizer[nameof(Resources.Program.Model_FieldRangeInvalid)]));

        if (field.Type is UserMetadataFieldType.Select or UserMetadataFieldType.MultiSelect &&
            (field.Options is not { } options || !options.Any(option => !string.IsNullOrWhiteSpace(option))))
            return BadRequest(new RequestResponse(localizer[nameof(Resources.Program.Model_FieldOptionsRequired)]));

        if (!string.IsNullOrWhiteSpace(field.Pattern) && RegexHelper.GetCompiledRegex(field.Pattern) is null)
            return BadRequest(new RequestResponse(localizer[nameof(Resources.Program.Model_FieldPatternInvalid)]));

        if (field.DefaultValue is not null &&
            !field.ValidateDefaultValue(field.DefaultValue, localizer, out var error))
            return BadRequest(new RequestResponse(
                localizer[nameof(Resources.Program.Model_FieldDefaultValueInvalid), error]));

        return null;
    }
}
