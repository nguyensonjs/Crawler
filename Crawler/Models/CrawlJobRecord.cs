using Crawler.ViewModels;

namespace Crawler.Models;

public sealed class CrawlJobRecord : ViewModelBase
{
    private Guid _id = Guid.NewGuid();
    private string _startUrl = string.Empty;
    private DateTimeOffset _startedAt = DateTimeOffset.Now;
    private DateTimeOffset? _completedAt;
    private int _pagesCrawled;
    private string _status = "Queued";
    private string? _errorMessage;

    public Guid Id
    {
        get => _id;
        set => SetProperty(ref _id, value);
    }

    public string StartUrl
    {
        get => _startUrl;
        set => SetProperty(ref _startUrl, value);
    }

    public DateTimeOffset StartedAt
    {
        get => _startedAt;
        set => SetProperty(ref _startedAt, value);
    }

    public DateTimeOffset? CompletedAt
    {
        get => _completedAt;
        set => SetProperty(ref _completedAt, value);
    }

    public int PagesCrawled
    {
        get => _pagesCrawled;
        set => SetProperty(ref _pagesCrawled, value);
    }

    public string Status
    {
        get => _status;
        set => SetProperty(ref _status, value);
    }

    public string? ErrorMessage
    {
        get => _errorMessage;
        set => SetProperty(ref _errorMessage, value);
    }
}
