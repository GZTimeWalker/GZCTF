namespace GZCTF.Models;

public static class Limits
{
    /// <summary>
    /// Maximum flag length
    /// </summary>
    public const int MaxFlagLength = 127;

    /// <summary>
    /// Maximum flag template length, leaving room for replacement
    /// </summary>
    public const int MaxFlagTemplateLength = 120;

    /// <summary>
    /// Maximum team name length
    /// </summary>
    public const int MaxTeamNameLength = 48;

    /// <summary>
    /// Maximum team bio length (for frontend display)
    /// </summary>
    public const int MaxTeamBioLength = 128;

    /// <summary>
    /// Maximum user data length (bio and real name)
    /// </summary>
    public const int MaxUserDataLength = 128;

    /// <summary>
    /// Maximum student number length
    /// </summary>
    public const int MaxStdNumberLength = 64;

    /// <summary>
    /// Minimum user name length
    /// </summary>
    public const int MinUserNameLength = 3;

    /// <summary>
    /// Maximum user name length
    /// </summary>
    public const int MaxUserNameLength = 32;

    /// <summary>
    /// Minimum password length
    /// </summary>
    public const int MinPasswordLength = 6;

    /// <summary>
    /// Maximum passkey display name length
    /// </summary>
    public const int MaxPasskeyNameLength = 100;

    /// <summary>
    /// Maximum serialized WebAuthn credential length
    /// </summary>
    public const int MaxPasskeyCredentialLength = 65536;

    /// <summary>
    /// File hash length
    /// </summary>
    public const int FileHashLength = 64;

    /// <summary>
    /// Game public/private key length
    /// </summary>
    public const int GameKeyLength = 63;

    /// <summary>
    /// Maximum team token length
    /// </summary>
    public const int MaxTeamTokenLength = 256;

    /// <summary>
    /// Invite token length
    /// </summary>
    public const int InviteTokenLength = 32;

    /// <summary>
    /// Maximum IP length
    /// </summary>
    public const int MaxIPLength = 40;

    /// <summary>
    /// Maximum post title length
    /// </summary>
    public const int MaxPostTitleLength = 100;

    /// <summary>
    /// Maximum log level length
    /// </summary>
    public const int MaxLogLevelLength = 15;

    /// <summary>
    /// Maximum logger source length
    /// </summary>
    public const int MaxLoggerLength = 250;

    /// <summary>
    /// Maximum log status length
    /// </summary>
    public const int MaxLogStatusLength = 10;

    /// <summary>
    /// Maximum division name length
    /// </summary>
    public const int MaxDivisionNameLength = 64;

    /// <summary>
    /// Maximum display name length
    /// </summary>
    public const int MaxDisplayNameLength = 80;

    /// <summary>
    /// Maximum user metadata key length
    /// </summary>
    public const int MaxUserMetadataKeyLength = 40;

    /// <summary>
    /// Maximum user metadata placeholder length
    /// </summary>
    public const int MaxUserMetadataPlaceholderLength = 200;

    /// <summary>
    /// Maximum regex pattern length
    /// </summary>
    public const int MaxRegexPatternLength = 400;
}
