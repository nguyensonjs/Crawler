using Crawler.Models;

namespace Crawler.Services;

public interface IExportService
{
    Task ExportJsonAsync(IEnumerable<CrawlPageResult> pages, string filePath, CancellationToken cancellationToken = default);

    Task ExportCsvAsync(IEnumerable<CrawlPageResult> pages, string filePath, CancellationToken cancellationToken = default);
}
