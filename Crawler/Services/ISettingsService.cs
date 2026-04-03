using Crawler.Models;

namespace Crawler.Services;

public interface ISettingsService
{
    AppSettings Load();

    Task SaveAsync(AppSettings settings, CancellationToken cancellationToken = default);
}
