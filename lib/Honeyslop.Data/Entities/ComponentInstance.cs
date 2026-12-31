using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Honeyslop.Data.Enums;
using Microsoft.EntityFrameworkCore;

namespace Honeyslop.Data.Entities;

[Table("component_instance", Schema = "public")]
[PrimaryKey(nameof(Component), nameof(Name))]
public class ComponentInstance
{
    public const int NameMaxLength = 256;
    public const int CommitMaxLength = 64;

    public ComponentKind Component { get; set; }

    [MaxLength(NameMaxLength)]
    public string Name { get; set; } = null!;

    [MaxLength(CommitMaxLength)]
    public string? Commit { get; set; }

    public DateTimeOffset StartedAt { get; set; }

    public DateTimeOffset SeenAt { get; set; }
}
