using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using Crawler.Models;

namespace Crawler.Services;

public sealed class ExportService : IExportService
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public async Task ExportJsonAsync(IEnumerable<CrawlPageResult> pages, string filePath, CancellationToken cancellationToken = default)
    {
        var payload = JsonSerializer.Serialize(pages, JsonOptions);
        await File.WriteAllTextAsync(filePath, payload, cancellationToken).ConfigureAwait(false);
    }

    public async Task ExportCsvAsync(IEnumerable<CrawlPageResult> pages, string filePath, CancellationToken cancellationToken = default)
    {
        var builder = new StringBuilder();
        builder.AppendLine("Url,Title,Content,Images,Links,Depth,CrawledAt");

        foreach (var page in pages)
        {
            builder.Append(Escape(page.Url)).Append(',')
                .Append(Escape(page.Title)).Append(',')
                .Append(Escape(page.Content)).Append(',')
                .Append(Escape(string.Join(" | ", page.Images))).Append(',')
                .Append(Escape(string.Join(" | ", page.Links))).Append(',')
                .Append(page.Depth.ToString(CultureInfo.InvariantCulture)).Append(',')
                .Append(Escape(page.CrawledAt.ToString("O", CultureInfo.InvariantCulture)))
                .AppendLine();
        }

        await File.WriteAllTextAsync(filePath, builder.ToString(), cancellationToken).ConfigureAwait(false);
    }

    private static string Escape(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return "\"\"";
        }

        return $"\"{value.Replace("\"", "\"\"")}\"";
    }
}
