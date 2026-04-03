namespace Crawler.Models;

public sealed class CrawlRunResult
{
    public List<CrawlPageResult> Pages { get; set; } = [];

    public List<string> Errors { get; set; } = [];

    public int PagesCrawled => Pages.Count;
}
