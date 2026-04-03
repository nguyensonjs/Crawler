using System.Windows;
using Crawler.Services;
using Crawler.ViewModels;
using Crawler.Views;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Crawler;

public partial class App : Application
{
    private IHost? _host;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _host = Host.CreateDefaultBuilder(e.Args)
            .ConfigureServices((_, services) =>
            {
                services.AddSingleton<ISettingsService, SettingsService>();
                services.AddSingleton<IHistoryService, HistoryService>();
                services.AddSingleton<IThemeService, ThemeService>();
                services.AddSingleton<IExportService, ExportService>();
                services.AddHttpClient<ICrawlService, CrawlService>();
                services.AddSingleton<MainViewModel>();
                services.AddSingleton<MainWindow>();
            })
            .Build();

        await _host.StartAsync().ConfigureAwait(true);

        var themeService = _host.Services.GetRequiredService<IThemeService>();
        var settingsService = _host.Services.GetRequiredService<ISettingsService>();
        var viewModel = _host.Services.GetRequiredService<MainViewModel>();

        await viewModel.InitializeAsync().ConfigureAwait(true);
        themeService.ApplyTheme(settingsService.Load().Theme);

        var window = _host.Services.GetRequiredService<MainWindow>();
        MainWindow = window;
        window.Show();
    }

    protected override async void OnExit(ExitEventArgs e)
    {
        if (_host is not null)
        {
            await _host.StopAsync().ConfigureAwait(true);
            _host.Dispose();
        }

        base.OnExit(e);
    }
}
