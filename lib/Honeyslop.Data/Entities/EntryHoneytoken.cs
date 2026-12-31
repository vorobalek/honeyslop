using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Honeyslop.Data.Entities;

[Table("entry_honeytoken", Schema = "public")]
[PrimaryKey(nameof(EntryId), nameof(HoneytokenId))]
[Index(nameof(HoneytokenId))]
public class EntryHoneytoken
{
    public long EntryId { get; set; }

    public long HoneytokenId { get; set; }
}
