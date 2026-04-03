using System.Text.Json;
using System.IO;
using Crawler.Models;

namespace Crawler.Services;

public sealed class HistoryService : IHistoryService
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private readonly string _filePath;

    public HistoryService()
    {
        var folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "Crawler");

        Directory.CreateDirectory(folder);
        _filePath = Path.Combine(folder, "history.json");
    }

    public async Task<IReadOnlyList<CrawlJobRecord>> LoadAsync(CancellationToken cancellationToken = default)
    {
        if (!File.Exists(_filePath))
        {
            return [];
        }

        try
        {
            var json = await File.ReadAllTextAsync(_filePath, cancellationToken).ConfigureAwait(false);
            return JsonSerializer.Deserialize<List<CrawlJobRecord>>(json, JsonOptions) ?? new List<CrawlJobRecord>();
        }
        catch
        {
            return new List<CrawlJobRecord>();
        }
    }

    public async Task SaveAsync(IEnumerable<CrawlJobRecord> jobs, CancellationToken cancellationToken = default)
    {
        var json = JsonSerializer.Serialize(jobs, JsonOptions);
        await File.WriteAllTextAsync(_filePath, json, cancellationToken).ConfigureAwait(false);
    }
}
