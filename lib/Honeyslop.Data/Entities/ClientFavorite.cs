using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Honeyslop.Data.Entities;

[Table("client_favorite", Schema = "public")]
[PrimaryKey(nameof(ClientIp))]
public class ClientFavorite
{
    [MaxLength(Entry.ClientIpMaxLength)]
    public string ClientIp { get; set; } = null!;

    [MaxLength(Entry.ChangedByMaxLength)]
    public string? AddedBy { get; set; }

    public DateTimeOffset AddedAt { get; set; }
}
