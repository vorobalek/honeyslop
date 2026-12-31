using System.ComponentModel.DataAnnotations.Schema;
using Honeyslop.Data.Enums;
using Microsoft.EntityFrameworkCore;

namespace Honeyslop.Data.Entities;

[Table("request_honeytoken", Schema = "public")]
[PrimaryKey(nameof(RequestId), nameof(HoneytokenId))]
[Index(nameof(HoneytokenId), nameof(RequestId))]
public class RequestHoneytoken
{
    public long RequestId { get; set; }

    public long HoneytokenId { get; set; }

    // Everywhere it was found, the fields the honeytoken is not looked for in included: they may be turned on later, when cookies are long gone.
    public HoneytokenFields Found { get; set; }
}
