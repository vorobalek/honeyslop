using Honeyslop.Data.Enums;

namespace Honeyslop.Admin.Core.Extensions;

internal static class HoneytokenFieldsExtensions
{
    public static readonly HoneytokenFields[] Every =
    [
        .. Enum.GetValues<HoneytokenFields>().Where(x => x is not (HoneytokenFields.None or HoneytokenFields.All)),
    ];

    extension(HoneytokenFields fields)
    {
        public HoneytokenFields[] Split()
        {
            return [.. Every.Where(x => fields.HasFlag(x))];
        }
    }
}
