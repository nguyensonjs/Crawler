using System.Collections.ObjectModel;
using System.Windows;
using Crawler.Models;
using Crawler.Services;
using Microsoft.Win32;

namespace Crawler.ViewModels;

public sealed class MainViewModel : ViewModelBase
{
    private readonly ICrawlService _crawlService;
    private readonly IExportService _exportService;
    private readonly ISettingsService _settingsService;
    private readonly IHistoryService _historyService;
    private readonly IThemeService _themeService;
    private readonly ObservableCollection<CrawlPageResult> _results = [];
    private readonly ObservableCollection<CrawlLogEntry> _logs = [];
    private readonly ObservableCollection<CrawlJobRecord> _jobs = [];
    private readonly AsyncRelayCommand _startCrawlCommand;
    private readonly RelayCommand _cancelCrawlCommand;
    private readonly RelayCommand _exportJsonCommand;
    private readonly RelayCommand _exportCsvCommand;
    private readonly RelayCommand _clearResultsCommand;
    private readonly RelayCommand _toggleThemeCommand;
    private readonly RelayCommand _showDashboardCommand;
    private readonly RelayCommand _showJobsCommand;
    private readonly RelayCommand _showSettingsCommand;
    private CancellationTokenSource? _crawlCts;
    private string _startUrl = string.Empty;
    private int _maxPages = 25;
    private int _maxDepth = 2;
    private int _maxConcurrency = 4;
    private int _retryCount = 2;
    private bool _isBusy;
    private double _progressValue;
    private string _progressText = "Idle";
    private string _statusMessage = "Ready";
    private string? _errorMessage;
    private ShellSection _selectedSection = ShellSection.Dashboard;
    private AppTheme _currentTheme = AppTheme.Dark;
    private CrawlPageResult? _selectedResult;

    public MainViewModel(
        ICrawlService crawlService,
        IExportService exportService,
        ISettingsService settingsService,
        IHistoryService historyService,
        IThemeService themeService)
    {
        _crawlService = crawlService;
        _exportService = exportService;
        _settingsService = settingsService;
        _historyService = historyService;
        _themeService = themeService;

        _results.CollectionChanged += (_, _) => RefreshCommandState();
        _logs.CollectionChanged += (_, _) => RefreshCommandState();
        _jobs.CollectionChanged += (_, _) => RefreshCommandState();

        _startCrawlCommand = new AsyncRelayCommand(StartCrawlAsync, CanStartCrawl);
        _cancelCrawlCommand = new RelayCommand(CancelCrawl, () => IsBusy);
        _exportJsonCommand = new RelayCommand(ExportJson, () => Results.Count > 0 && !IsBusy);
        _exportCsvCommand = new RelayCommand(ExportCsv, () => Results.Count > 0 && !IsBusy);
        _clearResultsCommand = new RelayCommand(ClearResults, () => Results.Count > 0 && !IsBusy);
        _toggleThemeCommand = new RelayCommand(ToggleTheme);
        _showDashboardCommand = new RelayCommand(() => SelectedSection = ShellSection.Dashboard);
        _showJobsCommand = new RelayCommand(() => SelectedSection = ShellSection.CrawlJobs);
        _showSettingsCommand = new RelayCommand(() => SelectedSection = ShellSection.Settings);
    }

    public ObservableCollection<CrawlPageResult> Results => _results;

    public ObservableCollection<CrawlLogEntry> Logs => _logs;

    public ObservableCollection<CrawlJobRecord> Jobs => _jobs;

    public string StartUrl
    {
        get => _startUrl;
        set
        {
            if (SetProperty(ref _startUrl, value))
            {
                RefreshCommandState();
            }
        }
    }

    public int MaxPages
    {
        get => _maxPages;
        set
        {
            if (SetProperty(ref _maxPages, value))
            {
                RefreshCommandState();
            }
        }
    }

    public int MaxDepth
    {
        get => _maxDepth;
        set => SetProperty(ref _maxDepth, value);
    }

    public int MaxConcurrency
    {
        get => _maxConcurrency;
        set => SetProperty(ref _maxConcurrency, value);
    }

    public int RetryCount
    {
        get => _retryCount;
        set => SetProperty(ref _retryCount, value);
    }

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (SetProperty(ref _isBusy, value))
            {
                RefreshCommandState();
            }
        }
    }

    public double ProgressValue
    {
        get => _progressValue;
        private set => SetProperty(ref _progressValue, value);
    }

    public string ProgressText
    {
        get => _progressText;
        private set => SetProperty(ref _progressText, value);
    }

    public string StatusMessage
    {
        get => _statusMessage;
        private set => SetProperty(ref _statusMessage, value);
    }

    public string? ErrorMessage
    {
        get => _errorMessage;
        private set
        {
            if (SetProperty(ref _errorMessage, value))
            {
                RaisePropertyChanged(nameof(HasError));
            }
        }
    }

    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);

    public ShellSection SelectedSection
    {
        get => _selectedSection;
        set => SetProperty(ref _selectedSection, value);
    }

    public AppTheme CurrentTheme
    {
        get => _currentTheme;
        private set
        {
            if (SetProperty(ref _currentTheme, value))
            {
                RaisePropertyChanged(nameof(CurrentThemeText));
            }
        }
    }

    public string CurrentThemeText => CurrentTheme == AppTheme.Dark ? "Dark mode" : "Light mode";

    public CrawlPageResult? SelectedResult
    {
        get => _selectedResult;
        set => SetProperty(ref _selectedResult, value);
    }

    public AsyncRelayCommand StartCrawlCommand => _startCrawlCommand;

    public RelayCommand CancelCrawlCommand => _cancelCrawlCommand;

    public RelayCommand ExportJsonCommand => _exportJsonCommand;

    public RelayCommand ExportCsvCommand => _exportCsvCommand;

    public RelayCommand ClearResultsCommand => _clearResultsCommand;

    public RelayCommand ToggleThemeCommand => _toggleThemeCommand;

    public RelayCommand ShowDashboardCommand => _showDashboardCommand;

    public RelayCommand ShowJobsCommand => _showJobsCommand;

    public RelayCommand ShowSettingsCommand => _showSettingsCommand;

    public async Task InitializeAsync()
    {
        var settings = _settingsService.Load();
        StartUrl = settings.DefaultStartUrl;
        MaxPages = settings.DefaultMaxPages;
        MaxDepth = settings.DefaultMaxDepth;
        MaxConcurrency = settings.DefaultMaxConcurrency;
        RetryCount = settings.DefaultRetryCount;

        CurrentTheme = settings.Theme;
        SelectedSection = ShellSection.Dashboard;

        var history = await _historyService.LoadAsync().ConfigureAwait(true);
        _jobs.Clear();
        foreach (var job in history.OrderByDescending(job => job.StartedAt))
        {
            _jobs.Add(job);
        }

        RefreshCommandState();
    }

    private bool CanStartCrawl()
        => !IsBusy && !string.IsNullOrWhiteSpace(StartUrl);

    private async Task StartCrawlAsync()
    {
        if (IsBusy)
        {
            return;
        }

        ErrorMessage = null;
        SelectedSection = ShellSection.Dashboard;
        IsBusy = true;
        ProgressValue = 0;
        ProgressText = "Starting crawl...";
        StatusMessage = "Preparing job";
        Results.Clear();
        Logs.Clear();

        var crawlJob = new CrawlJobRecord
        {
            StartUrl = StartUrl.Trim(),
            StartedAt = DateTimeOffset.Now,
            Status = "Running"
        };
        _jobs.Insert(0, crawlJob);
        SelectedResult = null;
        _crawlCts = new CancellationTokenSource();

        try
        {
            await _settingsService.SaveAsync(new AppSettings
            {
                Theme = CurrentTheme,
                DefaultStartUrl = StartUrl,
                DefaultMaxPages = MaxPages,
                DefaultMaxDepth = MaxDepth,
                DefaultMaxConcurrency = MaxConcurrency,
                DefaultRetryCount = RetryCount
            }, _crawlCts.Token).ConfigureAwait(true);

            var progress = new Progress<CrawlProgressInfo>(info =>
            {
                ProgressValue = info.Percentage;
                ProgressText = $"{info.Completed}/{info.Total} pages";
                StatusMessage = info.StatusText;
            });

            var logProgress = new Progress<CrawlLogEntry>(entry =>
            {
                Logs.Insert(0, entry);
                if (Logs.Count > 200)
                {
                    Logs.RemoveAt(Logs.Count - 1);
                }
            });

            var crawlResult = await _crawlService.CrawlAsync(
                new CrawlRequest
                {
                    StartUrl = StartUrl.Trim(),
                    MaxPages = MaxPages,
                    MaxDepth = MaxDepth,
                    MaxConcurrency = MaxConcurrency,
                    RetryCount = RetryCount
                },
                progress,
                logProgress,
                _crawlCts.Token).ConfigureAwait(true);

            Results.Clear();
            foreach (var page in crawlResult.Pages)
            {
                Results.Add(page);
            }

            crawlJob.PagesCrawled = crawlResult.PagesCrawled;
            crawlJob.CompletedAt = DateTimeOffset.Now;
            crawlJob.Status = crawlResult.Errors.Count > 0 ? "Completed with warnings" : "Completed";
            crawlJob.ErrorMessage = crawlResult.Errors.FirstOrDefault();

            foreach (var error in crawlResult.Errors)
            {
                Logs.Insert(0, new CrawlLogEntry
                {
                    Level = "Error",
                    Message = error
                });
            }

            ProgressValue = 100;
            ProgressText = $"{crawlResult.PagesCrawled} pages crawled";
            StatusMessage = crawlJob.Status;
        }
        catch (OperationCanceledException)
        {
            crawlJob.CompletedAt = DateTimeOffset.Now;
            crawlJob.Status = "Cancelled";
            StatusMessage = "Crawl cancelled";
            Logs.Insert(0, new CrawlLogEntry
            {
                Level = "Warning",
                Message = "Crawl was cancelled by the user"
            });
        }
        catch (Exception ex)
        {
            crawlJob.CompletedAt = DateTimeOffset.Now;
            crawlJob.Status = "Failed";
            crawlJob.ErrorMessage = ex.Message;
            ErrorMessage = ex.Message;
            StatusMessage = "Crawl failed";
            Logs.Insert(0, new CrawlLogEntry
            {
                Level = "Error",
                Message = ex.Message
            });
        }
        finally
        {
            IsBusy = false;
            _crawlCts?.Dispose();
            _crawlCts = null;
            RefreshCommandState();
            await _historyService.SaveAsync(_jobs, CancellationToken.None).ConfigureAwait(true);
        }
    }

    private void CancelCrawl()
    {
        _crawlCts?.Cancel();
    }

    private async void ExportJson()
    {
        if (Results.Count == 0)
        {
            return;
        }

        var dialog = new SaveFileDialog
        {
            Title = "Export crawled pages as JSON",
            Filter = "JSON (*.json)|*.json",
            FileName = $"crawl-{DateTime.Now:yyyyMMdd-HHmmss}.json"
        };

        if (dialog.ShowDialog() != true)
        {
            return;
        }

        try
        {
            await _exportService.ExportJsonAsync(Results, dialog.FileName).ConfigureAwait(true);
            StatusMessage = $"Exported JSON to {dialog.FileName}";
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
            StatusMessage = "JSON export failed";
        }
    }

    private async void ExportCsv()
    {
        if (Results.Count == 0)
        {
            return;
        }

        var dialog = new SaveFileDialog
        {
            Title = "Export crawled pages as CSV",
            Filter = "CSV (*.csv)|*.csv",
            FileName = $"crawl-{DateTime.Now:yyyyMMdd-HHmmss}.csv"
        };

        if (dialog.ShowDialog() != true)
        {
            return;
        }

        try
        {
            await _exportService.ExportCsvAsync(Results, dialog.FileName).ConfigureAwait(true);
            StatusMessage = $"Exported CSV to {dialog.FileName}";
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
            StatusMessage = "CSV export failed";
        }
    }

    private void ClearResults()
    {
        Results.Clear();
        Logs.Clear();
        SelectedResult = null;
        ErrorMessage = null;
        StatusMessage = "Results cleared";
    }

    private void ToggleTheme()
    {
        CurrentTheme = CurrentTheme == AppTheme.Dark ? AppTheme.Light : AppTheme.Dark;
        _themeService.ApplyTheme(CurrentTheme);
        _ = _settingsService.SaveAsync(new AppSettings
        {
            Theme = CurrentTheme,
            DefaultStartUrl = StartUrl,
            DefaultMaxPages = MaxPages,
            DefaultMaxDepth = MaxDepth,
            DefaultMaxConcurrency = MaxConcurrency,
            DefaultRetryCount = RetryCount
        });
    }

    private void RefreshCommandState()
    {
        _startCrawlCommand.RaiseCanExecuteChanged();
        _cancelCrawlCommand.RaiseCanExecuteChanged();
        _exportJsonCommand.RaiseCanExecuteChanged();
        _exportCsvCommand.RaiseCanExecuteChanged();
        _clearResultsCommand.RaiseCanExecuteChanged();
    }
}
