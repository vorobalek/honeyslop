using Honeyslop.Data.Entities;

namespace Honeyslop.Worker.Profiling;

public interface IRequestProfiler
{
    RequestProfile Profile(Entry entry);
}
