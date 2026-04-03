using Crawler.Models;

namespace Crawler.Services;

public interface ICrawlService
{
    Task<CrawlRunResult> CrawlAsync(
        CrawlRequest request,
        IProgress<CrawlProgressInfo>? progress = null,
        IProgress<CrawlLogEntry>? logs = null,
        CancellationToken cancellationToken = default);
}
