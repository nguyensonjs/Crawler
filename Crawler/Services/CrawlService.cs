using System.Collections.Concurrent;
using System.Net.Http;
using System.Text;
using Crawler.Models;
using HtmlAgilityPack;

namespace Crawler.Services;

public sealed class CrawlService : ICrawlService
{
    private readonly HttpClient _httpClient;

    public CrawlService(HttpClient httpClient)
    {
        _httpClient = httpClient;
        _httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("Crawler/1.0 (+WPF/.NET 8)");
    }

    public async Task<CrawlRunResult> CrawlAsync(
        CrawlRequest request,
        IProgress<CrawlProgressInfo>? progress = null,
        IProgress<CrawlLogEntry>? logs = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(request.StartUrl);

        var startUri = NormalizeUri(request.StartUrl);
        var pages = new ConcurrentBag<CrawlPageResult>();
        var errors = new ConcurrentBag<string>();
        var visited = new ConcurrentDictionary<string, byte>(StringComparer.OrdinalIgnoreCase);
        var queue = new ConcurrentQueue<(Uri Uri, int Depth)>();
        var pending = 0;
        var pagesAdded = 0;

        queue.Enqueue((startUri, 0));
        visited.TryAdd(Canonicalize(startUri), 0);
        pending = 1;

        var maxPages = Math.Max(1, request.MaxPages);
        var maxDepth = Math.Max(0, request.MaxDepth);
        var maxConcurrency = Math.Max(1, request.MaxConcurrency);
        var workers = Enumerable.Range(0, maxConcurrency)
            .Select(_ => WorkerAsync())
            .ToArray();

        progress?.Report(new CrawlProgressInfo
        {
            CurrentUrl = startUri.AbsoluteUri,
            Completed = 0,
            Queued = 1,
            Total = maxPages,
            Percentage = 0,
            StatusText = "Queued crawl job"
        });

        await Task.WhenAll(workers).ConfigureAwait(false);

        return new CrawlRunResult
        {
            Pages = pages.OrderBy(page => page.Depth).ThenBy(page => page.Url).ToList(),
            Errors = errors.ToList()
        };

        async Task WorkerAsync()
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                if (!queue.TryDequeue(out var item))
                {
                    if (Volatile.Read(ref pending) <= 0)
                    {
                        break;
                    }

                    await Task.Delay(75, cancellationToken).ConfigureAwait(false);
                    continue;
                }

                try
                {
                    progress?.Report(new CrawlProgressInfo
                    {
                        CurrentUrl = item.Uri.AbsoluteUri,
                        Completed = Volatile.Read(ref pagesAdded),
                        Queued = Math.Max(0, Volatile.Read(ref pending)),
                        Total = maxPages,
                        Percentage = Percent(Volatile.Read(ref pagesAdded), maxPages),
                        StatusText = $"Crawling {item.Uri.Host}"
                    });

                    logs?.Report(new CrawlLogEntry
                    {
                        Level = "Info",
                        Message = $"Fetching {item.Uri.AbsoluteUri}"
                    });

                    var document = await FetchDocumentAsync(item.Uri, request.RetryCount, request.Timeout, cancellationToken, logs)
                        .ConfigureAwait(false);

                    if (document is null)
                    {
                        continue;
                    }

                    var page = ExtractPage(document, item.Uri, item.Depth);
                    var countAfterAdd = Interlocked.Increment(ref pagesAdded);

                    if (countAfterAdd <= maxPages)
                    {
                        pages.Add(page);
                    }

                    logs?.Report(new CrawlLogEntry
                    {
                        Level = "Success",
                        Message = $"Captured {(string.IsNullOrWhiteSpace(page.Title) ? page.Url : page.Title)}"
                    });

                    if (item.Depth < maxDepth && countAfterAdd < maxPages)
                    {
                        foreach (var link in DiscoverLinks(document, item.Uri))
                        {
                            if (Volatile.Read(ref pagesAdded) >= maxPages)
                            {
                                break;
                            }

                            var canonical = Canonicalize(link);
                            if (!visited.TryAdd(canonical, 0))
                            {
                                continue;
                            }

                            queue.Enqueue((link, item.Depth + 1));
                            Interlocked.Increment(ref pending);
                        }
                    }
                }
                catch (OperationCanceledException)
                {
                    logs?.Report(new CrawlLogEntry
                    {
                        Level = "Warning",
                        Message = $"Crawl cancelled for {item.Uri.AbsoluteUri}"
                    });
                    throw;
                }
                catch (Exception ex)
                {
                    errors.Add($"{item.Uri.AbsoluteUri}: {ex.Message}");
                    logs?.Report(new CrawlLogEntry
                    {
                        Level = "Error",
                        Message = ex.Message
                    });
                }
                finally
                {
                    Interlocked.Decrement(ref pending);
                    var completed = Volatile.Read(ref pagesAdded);
                    progress?.Report(new CrawlProgressInfo
                    {
                        CurrentUrl = item.Uri.AbsoluteUri,
                        Completed = completed,
                        Queued = Math.Max(0, Volatile.Read(ref pending)),
                        Total = maxPages,
                        Percentage = Percent(completed, maxPages),
                        StatusText = $"Completed {completed} page(s)"
                    });
                }
            }
        }
    }

    private async Task<HtmlDocument?> FetchDocumentAsync(
        Uri uri,
        int retryCount,
        TimeSpan timeout,
        CancellationToken cancellationToken,
        IProgress<CrawlLogEntry>? logs)
    {
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(timeout);

        for (var attempt = 0; attempt <= retryCount; attempt++)
        {
            try
            {
                using var response = await _httpClient.GetAsync(uri, timeoutCts.Token).ConfigureAwait(false);
                response.EnsureSuccessStatusCode();
                var html = await response.Content.ReadAsStringAsync(timeoutCts.Token).ConfigureAwait(false);
                var document = new HtmlDocument();
                document.LoadHtml(html);
                return document;
            }
            catch (Exception ex) when (attempt < retryCount && ex is not OperationCanceledException)
            {
                logs?.Report(new CrawlLogEntry
                {
                    Level = "Warning",
                    Message = $"Retry {attempt + 1} for {uri.AbsoluteUri}: {ex.Message}"
                });

                await Task.Delay(TimeSpan.FromMilliseconds(250 * (attempt + 1)), cancellationToken).ConfigureAwait(false);
            }
        }

        return null;
    }

    private static CrawlPageResult ExtractPage(HtmlDocument document, Uri baseUri, int depth)
    {
        var title = HtmlEntity.DeEntitize(document.DocumentNode.SelectSingleNode("//title")?.InnerText ?? baseUri.AbsoluteUri);
        var text = HtmlEntity.DeEntitize(document.DocumentNode.SelectSingleNode("//body")?.InnerText ?? string.Empty);
        var content = NormalizeWhitespace(text);
        var images = document.DocumentNode.SelectNodes("//img[@src]")?
            .Select(node => ResolveUrl(baseUri, node.GetAttributeValue("src", string.Empty)))
            .Where(value => value is not null)
            .Select(value => value!.AbsoluteUri)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(25)
            .ToList() ?? new List<string>();

        var links = document.DocumentNode.SelectNodes("//a[@href]")?
            .Select(node => ResolveUrl(baseUri, node.GetAttributeValue("href", string.Empty)))
            .Where(value => value is not null)
            .Select(value => value!.AbsoluteUri)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(50)
            .ToList() ?? new List<string>();

        return new CrawlPageResult
        {
            Url = baseUri.AbsoluteUri,
            Title = NormalizeWhitespace(title),
            Content = content.Length > 4000 ? content[..4000] : content,
            Images = images,
            Links = links,
            Depth = depth,
            CrawledAt = DateTimeOffset.Now
        };
    }

    private static IEnumerable<Uri> DiscoverLinks(HtmlDocument document, Uri baseUri)
    {
        var nodes = document.DocumentNode.SelectNodes("//a[@href]")?.Cast<HtmlNode>()
            ?? Enumerable.Empty<HtmlNode>();

        foreach (var node in nodes)
        {
            var href = node.GetAttributeValue("href", string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(href))
            {
                continue;
            }

            if (href.StartsWith('#') || href.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase) || href.StartsWith("javascript:", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (!Uri.TryCreate(baseUri, href, out var absolute))
            {
                continue;
            }

            if (!IsSameSite(baseUri, absolute))
            {
                continue;
            }

            yield return RemoveFragment(absolute);
        }
    }

    private static Uri? ResolveUrl(Uri baseUri, string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        if (!Uri.TryCreate(baseUri, value, out var absolute))
        {
            return null;
        }

        return absolute;
    }

    private static bool IsSameSite(Uri left, Uri right)
        => string.Equals(left.Scheme, right.Scheme, StringComparison.OrdinalIgnoreCase)
           && string.Equals(left.Host, right.Host, StringComparison.OrdinalIgnoreCase)
           && left.Port == right.Port;

    private static Uri RemoveFragment(Uri uri)
    {
        var builder = new UriBuilder(uri) { Fragment = string.Empty };
        return builder.Uri;
    }

    private static Uri NormalizeUri(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            if (!Uri.TryCreate($"https://{url}", UriKind.Absolute, out uri))
            {
                throw new ArgumentException("The URL is not valid.", nameof(url));
            }
        }

        return uri;
    }

    private static string Canonicalize(Uri uri) => RemoveFragment(uri).AbsoluteUri;

    private static string NormalizeWhitespace(string value)
    {
        var builder = new StringBuilder(value.Length);
        var lastWasSpace = false;

        foreach (var ch in value)
        {
            if (char.IsWhiteSpace(ch))
            {
                if (!lastWasSpace)
                {
                    builder.Append(' ');
                    lastWasSpace = true;
                }
            }
            else
            {
                builder.Append(ch);
                lastWasSpace = false;
            }
        }

        return builder.ToString().Trim();
    }

    private static double Percent(int count, int maxPages)
        => maxPages <= 0 ? 0 : Math.Min(100, Math.Round((double)count / maxPages * 100, 1));
}
