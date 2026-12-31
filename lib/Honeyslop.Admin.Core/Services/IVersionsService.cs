using Honeyslop.Admin.Core.Contracts;

namespace Honeyslop.Admin.Core.Services;

public interface IVersionsService
{
    Task<VersionsDto> GetAsync(CancellationToken cancellationToken);
}
