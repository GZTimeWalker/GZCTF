using System.ComponentModel.DataAnnotations;
using System.Net;
using Microsoft.EntityFrameworkCore;

namespace GZCTF.Models.Data;

[Index(nameof(TimeUtc))]
public class LogModel
{
    [Key]
    public int Id { get; set; }

    [Required]
    public DateTimeOffset TimeUtc { get; set; }

    [Required]
    [MaxLength(Limits.MaxLogLevelLength)]
    public string Level { get; set; } = string.Empty;

    [Required]
    [MaxLength(Limits.MaxLoggerLength)]
    public string Logger { get; set; } = string.Empty;

    public TaskStatus? Status { get; set; }

    public IPAddress? RemoteIP { get; set; }

    [MaxLength(Limits.MaxUserNameLength)]
    public string? UserName { get; set; }

    public string Message { get; set; } = string.Empty;

    public string? Exception { get; set; }
}
