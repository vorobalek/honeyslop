using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json.Serialization;
using Honeyslop.Data.Enums;
using Microsoft.EntityFrameworkCore;

namespace Honeyslop.Data.Entities;

[Table("request", Schema = "public")]
[PrimaryKey(nameof(Id))]
[Index(nameof(ReceivedAt))]
[Index(nameof(ClientIp), nameof(ReceivedAt))]
[Index(nameof(ClientIp), nameof(Id))]
[Index(nameof(EntryId))]
public class RequestRecord
{
    public const int HeadersMaxLength = 8192;
    public const int CookiesMaxLength = 8192;
    public const int BodyMaxLength = 65536;
    public const int ClientClosedRequest = 499;

    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public long Id { get; set; }

    public DateTimeOffset ReceivedAt { get; set; }

    [MaxLength(Entry.ClientIpMaxLength)]
    public string ClientIp { get; set; } = null!;

    [MaxLength(Entry.MethodMaxLength)]
    public string Method { get; set; } = null!;

    [MaxLength(Entry.HostMaxLength)]
    public string Host { get; set; } = null!;

    [MaxLength(Entry.TargetMaxLength)]
    public string Target { get; set; } = null!;

    [MaxLength(Entry.UserAgentMaxLength)]
    public string? UserAgent { get; set; }

    [MaxLength(HeadersMaxLength)]
    public string? Headers { get; set; }

    // In full, for operators only: Headers, which everyone sees, has just their names. Null in older requests.
    [JsonIgnore]
    [MaxLength(CookiesMaxLength)]
    public string? Cookies { get; set; }

    [MaxLength(BodyMaxLength)]
    public string? Body { get; set; }

    public RequestOutcome Outcome { get; set; }

    public int ResponseStatus { get; set; }

    // Whether anything was sent before the client left. Null when it stayed, and for older requests.
    public bool? ResponseStarted { get; set; }

    public NoiseTier? Noise { get; set; }

    public long? EntryId { get; set; }

    public int DurationMs { get; set; }

    [MaxLength(Entry.ClaimedByMaxLength)]
    public string? Instance { get; set; }
}
