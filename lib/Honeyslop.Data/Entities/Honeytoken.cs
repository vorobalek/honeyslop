using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Honeyslop.Data.Enums;
using Microsoft.EntityFrameworkCore;

namespace Honeyslop.Data.Entities;

[Table("honeytoken", Schema = "public")]
[PrimaryKey(nameof(Id))]
[Index(nameof(ValueHash), IsUnique = true)]
public class Honeytoken
{
    public const int ValueMinLength = 4;
    public const int ValueMaxLength = 4096;

    // Of those made for a generation.
    public const int AutoValueMaxLength = 64;
    public const string CreatedAutomatically = "Auto-Honeytokens";

    // Everything is still to be searched.
    public const long NothingSearched = long.MaxValue;

    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public long Id { get; set; }

    [MaxLength(ValueMaxLength)]
    public string Value { get; set; } = null!;

    // Values are too long for a unique index.
    public byte[] ValueHash { get; set; } = null!;

    public HoneytokenFields Fields { get; set; }

    [MaxLength(Entry.ChangedByMaxLength)]
    public string? CreatedBy { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    // The worker searches the requests logged before the honeytoken, newest first: those below this id are left, null once done.
    public long? SearchBelowId { get; set; }

    // The same for the entries.
    public long? SearchEntriesBelowId { get; set; }
}
