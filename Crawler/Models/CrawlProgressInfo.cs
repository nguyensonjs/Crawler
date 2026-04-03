namespace Crawler.Models;

public sealed class CrawlProgressInfo
{
    public string? CurrentUrl { get; set; }

    public int Completed { get; set; }

    public int Queued { get; set; }

    public int Total { get; set; }

    public double Percentage { get; set; }

    public string StatusText { get; set; } = string.Empty;
}
