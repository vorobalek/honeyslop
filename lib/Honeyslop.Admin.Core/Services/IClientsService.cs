using Honeyslop.Admin.Core.Contracts;
using Honeyslop.Data.Enums;
using Honeyslop.Reports.Contracts;

namespace Honeyslop.Admin.Core.Services;

public interface IClientsService
{
    const int PageSize = 50;

    Task<ClientsPageDto> GetPageAsync(ClientsQuery query, CancellationToken cancellationToken);
    Task<ClientDto?> GetAsync(string ip, CancellationToken cancellationToken);
    Task<ClientAbuseDto?> GetAbuseAsync(string ip, CancellationToken cancellationToken);
    Task<RequestLogArchive?> GetArchiveAsync(string ip, CancellationToken cancellationToken);
    Task<ReportRequestDto> ReportAsync(string ip, string? senderName, CancellationToken cancellationToken);
    Task<ClientDelayChangeDto> SetResponseDelayAsync(string ip, int? milliseconds, CancellationToken cancellationToken);
    Task<ClientDelaysChangeDto> ResetResponseDelaysAsync(CancellationToken cancellationToken);
    Task<ClientDelaysChangeDto> RelearnDelaysAsync(CancellationToken cancellationToken);
    Task<ClientNoiseChangeDto> SetNoiseAsync(string ip, NoiseTier? tier, CancellationToken cancellationToken);
    Task<ClientFavoriteChangeDto> SetFavoriteAsync(string ip, bool favorite, CancellationToken cancellationToken);
}