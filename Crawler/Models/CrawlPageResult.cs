namespace Crawler.Models;

public sealed class CrawlPageResult
{
    public string Url { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    public string Content { get; set; } = string.Empty;

    public List<string> Images { get; set; } = [];

    public List<string> Links { get; set; } = [];

    public int Depth { get; set; }

    public DateTimeOffset CrawledAt { get; set; } = DateTimeOffset.Now;
}
