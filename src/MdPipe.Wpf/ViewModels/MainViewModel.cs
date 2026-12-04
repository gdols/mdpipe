using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using MdPipe.Core.Exceptions;
using MdPipe.Core.Interfaces;
using MdPipe.Core.Models;
using MdPipe.Core.Services;
using MdPipe.Infrastructure.Logging;
using MdPipe.Wpf.Mvvm;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using MdPipe.Wpf.Resources;
using MdPipe.Wpf.Services;

namespace MdPipe.Wpf.ViewModels;

public sealed class MainViewModel : ObservableObject, IUpdateHost
{
    private readonly SetupOrchestrator _setupOrchestrator;
    private readonly IMarkItDownConverter _converter;
    private readonly IPythonEnvironmentManager _environmentManager;

    private bool _isBusy;
    private bool _isReady;
    private bool _isConverting;
    private bool _isScanning;
    private string _statusMessage = Strings.Starting;
    private string? _outputFolder;
    private CancellationTokenSource? _convertCts;
    private CancellationTokenSource? _scanCts;
    private int _activeScans;
    private string _statusBeforeScan = string.Empty;
    private readonly UserSettings _settings;
    private readonly InputResolver _inputResolver;
    private readonly FormatCatalogProvider _formats;
    private readonly IDialogService _dialogs;
    private readonly string? _runningVersion;
    private readonly ILogger _logger;
    private bool _includeEverything;

    public MainViewModel(
        SetupOrchestrator setupOrchestrator,
        IMarkItDownConverter converter,
        IPythonEnvironmentManager environmentManager,
        InputResolver inputResolver,
        FormatCatalogProvider formats,
        IDialogService dialogs,
        AppUpdateService updates,
        IAppUpdateInstaller updateInstaller,
        UserSettings settings,
        string? runningVersion = null,
        ILogger<MainViewModel>? logger = null)
    {
        _logger = logger ?? NullLogger<MainViewModel>.Instance;
        _setupOrchestrator = setupOrchestrator;
        _converter = converter;
        _environmentManager = environmentManager;
        _inputResolver = inputResolver;
        _formats = formats;
        _dialogs = dialogs;
        _settings = settings;
        _runningVersion = runningVersion;

        Files.CollectionChanged += (_, _) => CommandManagerRefresh();

        ConvertCommand = new RelayCommand(async () => await ConvertAllAsync(), () => CanConvert);
        ClearCommand = new RelayCommand(() => Files.Clear(), () => Files.Count > 0 && !IsBusy);
        OpenOutputFolderCommand = new RelayCommand(OpenOutputFolder, () => HasConvertedFiles);
        ChooseOutputFolderCommand = new RelayCommand(ChooseOutputFolder, () => !IsBusy);
        ReinstallCommand = new RelayCommand(async () => await ReinstallAsync(), () => !IsBusy);
        // One button for both waits: whichever of the two is running is the one the user is staring at.
        CancelCommand = new RelayCommand(
            () =>
            {
                _convertCts?.Cancel();
                _scanCts?.Cancel();
            },
            () => CanCancel);
        UpdateNotice = new UpdateNoticeViewModel(updates, updateInstaller, dialogs, this, runningVersion);
        AddWebAddressCommand = new RelayCommand(AddWebAddress, () => ShowWebAddress);
        _setupOrchestrator.LookForUpdates = settings.CheckForUpdates;

        if (!string.IsNullOrEmpty(_settings.OutputFolder) && Directory.Exists(_settings.OutputFolder))
            _outputFolder = _settings.OutputFolder;

        // A first install has nothing new to point at, so only an update lights up What's new.
        if (_settings.NewsSeenFor is null && !_settings.RanBefore && runningVersion is not null)
        {
            _settings.NewsSeenFor = runningVersion;
            _settings.Save();
        }
    }

    /// <summary>This version's What's new hasn't been opened yet.</summary>
    public bool HasUnseenNews => _runningVersion is not null && _settings.NewsSeenFor != _runningVersion;

    public void MarkNewsSeen()
    {
        if (!HasUnseenNews) return;

        _settings.NewsSeenFor = _runningVersion;
        _settings.Save();
        OnPropertyChanged(nameof(HasUnseenNews));
    }

    public ObservableCollection<FileItemViewModel> Files { get; } = [];

    public RelayCommand ConvertCommand { get; }
    public RelayCommand ClearCommand { get; }
    public RelayCommand OpenOutputFolderCommand { get; }
    public RelayCommand ChooseOutputFolderCommand { get; }
    public RelayCommand ReinstallCommand { get; }
    public RelayCommand CancelCommand { get; }
    public RelayCommand AddWebAddressCommand { get; }

    // --- Private or connected -------------------------------------------------------------------

    /// <summary>Anything in Options that uses the network is on.</summary>
    public bool IsConnected => !_settings.ToWorkerOptions().IsPrivate;

    /// <summary>The label next to the status: "Private", or what is connected and to what.</summary>
    public string ModeText
    {
        get
        {
            var options = _settings.ToWorkerOptions();
            if (options.IsPrivate) return Strings.ModePrivate;

            var names = new List<string>();
            if (options.Web) names.Add(Strings.FeatureWeb);
            names.Add(options.Images switch
            {
                ImageReader.Ollama => Strings.FeatureOllama,
                ImageReader.OpenAi => Strings.FeatureOpenAi,
                ImageReader.Azure => Strings.FeatureAzure,
                _ => ""
            });
            return string.Format(Strings.ModeConnected, string.Join(", ", names.Where(n => n.Length > 0)));
        }
    }

    public string ModeTip => IsConnected ? Strings.ModeConnectedTip : Strings.ModePrivateTip;

    public bool ShowWebAddress => IsConnected && _settings.Web;

    private string _webAddress = string.Empty;
    private string? _webAddressError;

    public string WebAddress
    {
        get => _webAddress;
        set
        {
            if (SetProperty(ref _webAddress, value)) WebAddressError = null;
        }
    }

    public string? WebAddressError
    {
        get => _webAddressError;
        private set => SetProperty(ref _webAddressError, value);
    }

    private void AddWebAddress()
    {
        var address = WebAddress.Trim();
        if (!WorkerOptions.IsWebAddress(address))
        {
            WebAddressError = Strings.NotAWebAddress;
            return;
        }

        if (!Files.Any(f => f.SourcePath.Equals(address, StringComparison.OrdinalIgnoreCase)))
            Files.Add(new FileItemViewModel(address));
        WebAddress = string.Empty;
        CommandManagerRefresh();
    }

    /// <summary>Extensions a folder scan picks up because something in Options can read them.</summary>
    private IEnumerable<string> ReadableExtras =>
        _settings.ToWorkerOptions().Images == ImageReader.None
            ? []
            : [".png", ".jpg", ".jpeg", ".gif", ".bmp", ".tif", ".tiff", ".webp"];

    public OptionsViewModel CreateOptions() => new(_settings);

    /// <summary>
    /// Saves what the Options window says and downloads whatever the options turned on need. The
    /// options stay saved if the download fails; saving again retries it.
    /// </summary>
    public async Task SaveOptionsAsync(OptionsViewModel options)
    {
        if (!options.TryApplyTo(_settings)) return;

        _settings.Save();
        _setupOrchestrator.LookForUpdates = _settings.CheckForUpdates;
        foreach (var name in new[] { nameof(IsConnected), nameof(ModeText), nameof(ModeTip), nameof(ShowWebAddress) })
            OnPropertyChanged(name);
        CommandManagerRefresh();

        await InstallWhatOptionsNeedAsync(quiet: false);
    }

    /// <param name="partOfSetup">Called from the start-up job, which is already busy and owns the
    /// busy state.</param>
    private async Task InstallWhatOptionsNeedAsync(bool quiet, bool partOfSetup = false)
    {
        var features = _settings.ToWorkerOptions().RequiredFeatures;
        if (features.Count == 0 || !IsReady || (IsBusy && !partOfSetup))
        {
            if (!quiet && !IsBusy) SetStatus(() => Strings.OptionsSaved);
            return;
        }

        if (!partOfSetup) IsBusy = true;
        var statusBefore = _statusAgain;
        try
        {
            var missing = await _environmentManager.MissingFeaturesAsync(features);
            if (missing.Count > 0)
            {
                SetStatus(() => Strings.InstallingFeatures);
                var version = await _environmentManager.GetInstalledVersionAsync() ?? "";
                await _environmentManager.InstallFeaturesAsync(missing, version);
            }

            if (!quiet) SetStatus(() => Strings.OptionsSaved);
            else if (missing.Count > 0 && statusBefore is not null) SetStatus(statusBefore);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Installing what the options need failed.");
            SetStatus(() => Strings.FeaturesFailedTitle);
            _dialogs.ShowMessage(string.Format(Strings.FeaturesFailedBody, ex.Message) + LogHint,
                Strings.FeaturesFailedTitle, DialogKind.Warning);
        }
        finally
        {
            if (!partOfSetup) IsBusy = false;
        }
    }

    /// <summary>The bar offering a newer MdPipe, which looks after itself.</summary>
    public UpdateNoticeViewModel UpdateNotice { get; }

    public bool IsConverting
    {
        get => _isConverting;
        private set
        {
            if (SetProperty(ref _isConverting, value))
            {
                OnPropertyChanged(nameof(CanCancel));
                CommandManagerRefresh();
            }
        }
    }

    /// <summary>A folder is being walked, which on a network share can outlast the conversion.</summary>
    public bool IsScanning
    {
        get => _isScanning;
        private set
        {
            if (SetProperty(ref _isScanning, value))
            {
                OnPropertyChanged(nameof(CanCancel));
                CommandManagerRefresh();
            }
        }
    }

    public bool CanCancel => IsConverting || IsScanning;

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (SetProperty(ref _isBusy, value))
            {
                OnPropertyChanged(nameof(CanConvert));
                OnPropertyChanged(nameof(ShowReinstall));
                OnPropertyChanged(nameof(CanSwitchLanguage));
                CommandManagerRefresh();
            }
        }
    }

    public bool IsReady
    {
        get => _isReady;
        private set
        {
            if (SetProperty(ref _isReady, value))
            {
                OnPropertyChanged(nameof(CanConvert));
                OnPropertyChanged(nameof(ShowReinstall));
            }
        }
    }

    public string StatusMessage
    {
        get => _statusMessage;
        private set
        {
            SetProperty(ref _statusMessage, value);
            _statusAgain = null;
        }
    }

    /// <summary>
    /// How to write the current status again, so it follows a change of language. Null when the text
    /// came from somewhere that can't be asked twice, like a line of setup progress.
    /// </summary>
    private Func<string>? _statusAgain = () => Strings.Starting;

    private void SetStatus(Func<string> text)
    {
        StatusMessage = text();
        _statusAgain = text;
    }

    /// <summary>Switching rebuilds the window, which is not something to do halfway through a job.</summary>
    public bool CanSwitchLanguage => !IsBusy;

    /// <summary>
    /// Shows the interface in the other language from now on, whatever Windows is set to. The window
    /// rebuilds itself to pick up its labels; this rewrites the status, the one text already written.
    /// </summary>
    public void SetLanguage(string code)
    {
        _settings.Language = code;
        _settings.Save();
        InterfaceLanguage.Apply(code);
        if (_statusAgain is { } again) SetStatus(again);
    }

    public string? OutputFolder
    {
        get => _outputFolder;
        set
        {
            if (SetProperty(ref _outputFolder, value))
            {
                OnPropertyChanged(nameof(OutputFolderDisplay));
                _settings.OutputFolder = value;
                _settings.Save();
            }
        }
    }

    /// <summary>
    /// Try every file instead of only the known formats. Off by default, or scanning an ordinary
    /// folder would fill the list with .exe and .dll.
    /// </summary>
    public bool IncludeEverything
    {
        get => _includeEverything;
        set => SetProperty(ref _includeEverything, value);
    }

    /// <summary>What the installed engine says it can read, for the formats window.</summary>
    public FormatCatalog Formats => _formats.Get();

    public string OutputFolderDisplay => string.IsNullOrEmpty(OutputFolder)
        ? Strings.NextToEachOriginal
        : OutputFolder;

    /// <summary>Only when something is left to convert, or pressing it again reports "0 converted".</summary>
    public bool CanConvert => IsReady && !IsBusy && Files.Any(f => f.Status is FileStatus.Pending or FileStatus.Error);

    public bool ShowReinstall => !IsReady && !IsBusy;

    private bool HasConvertedFiles => Files.Any(f => f.IsDone);

    public Task InitializeAsync() => PrepareEnvironmentAsync(forceReinstall: false);

    private async Task ReinstallAsync()
    {
        SetStatus(() => Strings.Reinstalling);
        await PrepareEnvironmentAsync(forceReinstall: true);
    }

    /// <summary>
    /// Gets the engine ready, and either way works out whether to mention a newer MdPipe. Somebody
    /// looking at a failed start is the person most likely to be helped by hearing a newer version
    /// exists, so no path here leaves without deciding.
    /// </summary>
    private async Task PrepareEnvironmentAsync(bool forceReinstall)
    {
        AppRelease? announced = null;
        var runFinished = false;

        IsBusy = true;
        try
        {
            var progress = new Progress<string>(msg => StatusMessage = msg);
            var result = await Task.Run(() => _setupOrchestrator.RunAsync(forceReinstall, progress));

            IsReady = true;
            SetStatus(() => string.Format(Strings.ReadyWithVersion, result.Version));

            // Came back with the setup, so it cost nothing extra and works the same offline.
            announced = result.App;

            // A new engine, or options saved while offline: whatever is turned on gets what it needs.
            await InstallWhatOptionsNeedAsync(quiet: true, partOfSetup: true);
            runFinished = true;
        }
        catch (PythonNotFoundException ex)
        {
            _logger.LogWarning(ex, "No usable Python and none could be set up.");
            IsReady = false;
            SetStatus(() => Strings.PythonMissingStatus);
            _dialogs.ShowMessage(Strings.PythonMissingBody, Strings.PythonMissingTitle, DialogKind.Warning);
        }
        catch (PythonEnvironmentException ex)
        {
            _logger.LogError(ex, "Setting up the environment failed.");
            if (!await UsableEnvironmentSurvivedAsync())
            {
                IsReady = false;
                SetStatus(() => Strings.SetupUnfinishedStatus);
                _dialogs.ShowMessage(
                    string.Format(Strings.SetupUnfinishedBody, ex.Message) + LogHint,
                    Strings.SetupUnfinishedTitle, DialogKind.Warning);
            }
        }
        catch (MdPipeException ex)
        {
            _logger.LogError(ex, "Preparing MarkItDown failed.");
            if (!await UsableEnvironmentSurvivedAsync())
            {
                IsReady = false;
                SetStatus(() => Strings.PrepareFailedStatus);
                _dialogs.ShowMessage(ex.Message + LogHint, Strings.PrepareFailedTitle, DialogKind.Error);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Setup failed unexpectedly.");
            if (!await UsableEnvironmentSurvivedAsync())
            {
                IsReady = false;
                SetStatus(() => Strings.SetupFailedStatus);
                _dialogs.ShowMessage(
                    string.Format(Strings.SetupFailedBody, ex.Message) + LogHint,
                    Strings.SetupUnfinishedTitle, DialogKind.Error);
            }
        }
        finally
        {
            IsBusy = false;
        }

        // One request, only on a path that was already going slowly. None at all on the happy one.
        if (!runFinished) announced = await LatestReleaseOrNothingAsync();

        UpdateNotice.Consider(announced, mightBeTheFix: !IsReady);
    }

    /// <summary>
    /// Reached when something has already gone wrong, so it must not throw on top of it. Losing the
    /// answer costs the notice, which is where we were anyway.
    /// </summary>
    private async Task<AppRelease?> LatestReleaseOrNothingAsync()
    {
        try
        {
            return await _setupOrchestrator.LatestReleaseAsync();
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>
    /// Setup failed. Before saying so, ask the engine on disk whether it works anyway: refusing to
    /// convert because a version check timed out is the wrong trade.
    /// </summary>
    /// <returns>True when the app ended up usable after all.</returns>
    private async Task<bool> UsableEnvironmentSurvivedAsync()
    {
        try
        {
            var envInfo = await _environmentManager.GetEnvironmentInfoAsync();
            if (!envInfo.IsReady || envInfo.InstalledMarkItDownVersion is null) return false;

            IsReady = true;
            var version = envInfo.InstalledMarkItDownVersion;
            SetStatus(() => string.Format(Strings.ReadyWithVersion, version));
            return true;
        }
        catch (Exception)
        {
            // The recovery attempt itself failing just means there is nothing to recover.
            return false;
        }
    }

    /// <summary>
    /// Expands what was dropped and adds the documents to the list. The walk runs off the UI thread,
    /// or a big folder on a network share freezes the window. Only a conversion blocks this: the
    /// first run spends minutes downloading Python and a drop during it should still land.
    /// </summary>
    public async Task AddFilesAsync(IEnumerable<string> paths)
    {
        if (IsConverting) return;

        // A drop during another scan joins it and shares its cancellation. A drop with nothing
        // running starts a fresh token, so cancelling once doesn't poison the next one.
        if (_activeScans == 0)
        {
            _scanCts?.Dispose();
            _scanCts = new CancellationTokenSource();
            _statusBeforeScan = StatusMessage;
        }

        var token = _scanCts!.Token;
        _activeScans++;
        IsScanning = true;

        InputResolution resolution;
        try
        {
            var progress = new Progress<int>(found =>
                StatusMessage = found == 0 ? Strings.Scanning : Count(found, Strings.ScanningFoundOne, Strings.ScanningFound));

            resolution = await Task.Run(
                () => _inputResolver.Resolve(paths, recursive: true, IncludeEverything, progress, token, ReadableExtras), token);
        }
        catch (OperationCanceledException)
        {
            // Cancelled before the walk even started. Resolve itself returns partial results instead
            // of throwing, so this only covers the race at the very beginning.
            resolution = new InputResolution([], [], [], Cancelled: true);
        }
        finally
        {
            if (--_activeScans == 0)
            {
                IsScanning = false;
                _scanCts?.Dispose();
                _scanCts = null;
            }
        }

        // Built after the walk, not before: two folders dropped together scan at the same time, and
        // the second has to see what the first added.
        var existing = Files.Select(f => f.SourcePath).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var added = 0;

        foreach (var file in resolution.Files)
        {
            if (!existing.Add(file)) continue;
            Files.Add(new FileItemViewModel(file));
            added++;
        }

        var before = _statusBeforeScan;
        SetStatus(() => Summarize(resolution, added, before));
    }

    /// <summary>
    /// What the status bar says once a scan finishes. Anything worth knowing wins; otherwise the
    /// previous message comes back, since "Ready" beats a count that stopped moving.
    /// </summary>
    private static string Summarize(InputResolution resolution, int added, string previous)
    {
        if (resolution.Cancelled)
            return Count(added, Strings.ScanCancelledOne, Strings.ScanCancelled);

        // A partial list looks exactly like a complete one, so folders we couldn't open must be said.
        if (resolution.Unreadable.Count > 0)
            return resolution.Unreadable.Count == 1
                ? Strings.SkippedFolderOne
                : string.Format(Strings.SkippedFolderMany, resolution.Unreadable.Count);

        return previous;
    }

    private async Task ConvertAllAsync()
    {
        var pending = Files.Where(f => f.Status is FileStatus.Pending or FileStatus.Error).ToList();
        if (pending.Count == 0) return;

        // Destinations first: the batch goes to the worker in one go, which is what lets one Python
        // process handle all of them instead of paying the two-second import per file. It is also the
        // moment to notice a .md that is already there, which may well be someone's own notes.
        // A web page has no folder of its own: it is planned as if it were a file in the output
        // folder, or in Documents when each Markdown goes next to its original.
        var webFolder = OutputFolder ?? Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        var sources = pending
            .Select(f => f.IsWeb ? Path.Combine(webFolder, WebAddresses.FileNameFor(f.SourcePath) + ".html") : f.SourcePath)
            .ToList();
        var plan = OutputPathResolver.Plan(sources, OutputFolder);
        var alreadyThere = plan.Count(p => File.Exists(p.FullPath));
        if (alreadyThere > 0)
        {
            switch (_dialogs.AskOverwrite(alreadyThere))
            {
                case OverwriteChoice.Cancel:
                    return;
                case OverwriteChoice.KeepBoth:
                    plan = OutputPathResolver.Plan(sources, OutputFolder, keepExisting: true);
                    break;
            }
        }

        IsBusy = true;
        IsConverting = true;
        SetStatus(() => Strings.ConvertingFiles);
        _convertCts = new CancellationTokenSource();
        var cancelled = false;

        try
        {
            var token = _convertCts.Token;
            var converted = 0;
            var skipped = 0;
            var renamed = 0;

            var requests = new List<ConversionRequest>(pending.Count);
            for (var i = 0; i < pending.Count; i++)
            {
                pending[i].ErrorMessage = null;
                if (plan[i].Renamed) renamed++;
                var file = pending[i];
                requests.Add(ConversionRequest.FromFile(file.SourcePath, plan[i].FullPath,
                    new Progress<ConversionProgress>(p => file.Pages = p)));
            }

            var index = 0;
            if (pending.Count > 0) pending[0].Status = FileStatus.Converting;

            try
            {
                await foreach (var result in _converter.ConvertManyAsync(requests, token))
                {
                    var file = pending[index];
                    index++;

                    if (result.Success)
                    {
                        file.OutputPath = result.OutputPath;
                        file.Status = FileStatus.Done;
                        converted++;
                    }
                    else if (result.Skipped)
                    {
                        file.ErrorMessage = result.ErrorMessage;
                        file.Status = FileStatus.Skipped;
                        skipped++;
                    }
                    else
                    {
                        file.ErrorMessage = result.ErrorMessage;
                        file.Status = FileStatus.Error;
                    }

                    if (index < pending.Count) pending[index].Status = FileStatus.Converting;
                }
            }
            catch (OperationCanceledException)
            {
                cancelled = true;
            }
            catch (Exception ex)
            {
                // Whatever went wrong belongs to the file that was in flight, not to the whole list.
                if (index < pending.Count)
                {
                    pending[index].ErrorMessage = ex.Message;
                    pending[index].Status = FileStatus.Error;
                    index++;
                }
            }

            // Anything still marked as converting never got its turn.
            for (var i = index; i < pending.Count; i++)
                if (pending[i].Status == FileStatus.Converting)
                    pending[i].Status = FileStatus.Pending;

            var total = pending.Count;
            SetStatus(() => (cancelled
                ? Count(converted, Strings.CancelledCountOne, Strings.CancelledCount)
                : converted == total
                    ? Count(converted, Strings.DoneCountOne, Strings.DoneCount)
                    : converted + skipped == total
                        ? string.Format(Strings.DoneWithSkipped, converted, skipped)
                        : string.Format(Strings.FinishedWithWarnings, converted, total))
                + (renamed > 0 ? Count(renamed, Strings.RenamedNoteOne, Strings.RenamedNote) : ""));
        }
        finally
        {
            _convertCts.Dispose();
            _convertCts = null;
            IsConverting = false;
            IsBusy = false;
        }
    }

    // --- IUpdateHost: the little the notice needs from the window it sits in ---

    void IUpdateHost.SetBusy(bool busy) => IsBusy = busy;

    void IUpdateHost.Report(string status) => StatusMessage = status;

    private void ChooseOutputFolder()
    {
        if (_dialogs.PickFolder(Strings.ChooseOutputTitle) is { } folder)
            OutputFolder = folder;
    }

    private void OpenOutputFolder()
    {
        var firstDone = Files.FirstOrDefault(f => f.IsDone && f.OutputPath is not null);
        var folder = firstDone?.OutputPath is { } p
            ? Path.GetDirectoryName(p)
            : OutputFolder;

        if (!string.IsNullOrEmpty(folder))
            _dialogs.OpenFolder(folder);
    }

    /// <summary>Where to find the details, added to every dialog about something going wrong.</summary>
    private static string LogHint => string.Format(Strings.LogHint, FileLoggerProvider.DefaultPath);

    /// <summary>Picks the singular or the plural sentence. Both languages use the singular for one only.</summary>
    private static string Count(int n, string one, string many) => n == 1 ? one : string.Format(many, n);

    private static void CommandManagerRefresh() =>
        Application.Current?.Dispatcher.Invoke(System.Windows.Input.CommandManager.InvalidateRequerySuggested);
}
