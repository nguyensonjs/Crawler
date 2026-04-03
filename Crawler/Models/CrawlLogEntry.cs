namespace Crawler.Models;

public sealed class CrawlLogEntry
{
    public DateTimeOffset Timestamp { get; set; } = DateTimeOffset.Now;

    public string Level { get; set; } = "Info";

    public string Message { get; set; } = string.Empty;
}
