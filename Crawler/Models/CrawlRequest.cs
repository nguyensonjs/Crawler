namespace Crawler.Models;

public sealed class CrawlRequest
{
    public string StartUrl { get; set; } = string.Empty;

    public int MaxPages { get; set; } = 25;

    public int MaxDepth { get; set; } = 2;

    public int MaxConcurrency { get; set; } = 4;

    public int RetryCount { get; set; } = 2;

    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(20);
}
