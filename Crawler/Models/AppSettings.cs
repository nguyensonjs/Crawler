namespace Crawler.Models;

public sealed class AppSettings
{
    public AppTheme Theme { get; set; } = AppTheme.Dark;

    public int DefaultMaxPages { get; set; } = 25;

    public int DefaultMaxDepth { get; set; } = 2;

    public int DefaultMaxConcurrency { get; set; } = 4;

    public int DefaultRetryCount { get; set; } = 2;

    public string DefaultStartUrl { get; set; } = "https://learn.microsoft.com/en-us/dotnet/";
}
