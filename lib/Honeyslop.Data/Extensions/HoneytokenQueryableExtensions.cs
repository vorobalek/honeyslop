using Honeyslop.Data.Entities;

namespace Honeyslop.Data.Extensions;

internal static class HoneytokenQueryableExtensions
{
    extension(IQueryable<RequestHoneytoken> found)
    {
        public IQueryable<RequestHoneytoken> LookedFor(IQueryable<Honeytoken> honeytokens)
        {
            return found.Where(x => honeytokens.Any(y => y.Id == x.HoneytokenId && (y.Fields & x.Found) != 0));
        }
    }
}
