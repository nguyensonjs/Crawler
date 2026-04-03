using Crawler.Models;

namespace Crawler.Services;

public interface IHistoryService
{
    Task<IReadOnlyList<CrawlJobRecord>> LoadAsync(CancellationToken cancellationToken = default);

    Task SaveAsync(IEnumerable<CrawlJobRecord> jobs, CancellationToken cancellationToken = default);
}
