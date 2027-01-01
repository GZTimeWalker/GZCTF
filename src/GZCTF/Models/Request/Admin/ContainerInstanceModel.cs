namespace GZCTF.Models.Request.Admin;

/// <summary>
/// Container instance information (Admin)
/// </summary>
public class ContainerInstanceModel
{
    /// <summary>
    /// Team
    /// </summary>
    public TeamModel? Team { get; set; }

    /// <summary>
    /// Challenge
    /// </summary>
    public ChallengeModel? Challenge { get; set; }

    /// <summary>
    /// Container image
    /// </summary>
    public string Image { get; set; } = string.Empty;

    /// <summary>
    /// Container database ID
    /// </summary>
    public Guid ContainerGuid { get; set; }

    /// <summary>
    /// Container ID
    /// </summary>
    public string ContainerId { get; set; } = string.Empty;

    /// <summary>
    /// Container creation time
    /// </summary>
    public DateTimeOffset StartedAt { get; set; } = DateTimeOffset.UtcNow;

    /// <summary>
    /// Expected container stop time
    /// </summary>
    public DateTimeOffset ExpectStopAt { get; set; } = DateTimeOffset.UtcNow + TimeSpan.FromHours(2);

    /// <summary>
    /// Access host
    /// </summary>
    public string Host { get; set; } = string.Empty;

    /// <summary>
    /// Access port
    /// </summary>
    public int Port { get; set; }

    internal static ContainerInstanceModel FromContainer(Container container)
    {
        var team = container.GameInstance?.Participation.Team;
        var chal = container.GameInstance?.Challenge;

        var model = new ContainerInstanceModel
        {
            Image = container.Image,
            ContainerGuid = container.Id,
            ContainerId = container.ContainerId,
            StartedAt = container.StartedAt,
            ExpectStopAt = container.ExpectStopAt,
            // fall back to the container IP when no public entry is configured
            Host = string.IsNullOrEmpty(container.PublicHost) ? container.IP : container.PublicHost,
            Port = container.PublicPort ?? container.Port
        };

        if (team is not null && chal is not null)
        {
            model.Team = TeamModel.FromTeam(team);
            model.Challenge = ChallengeModel.FromChallenge(chal);
        }

        return model;
    }
}
