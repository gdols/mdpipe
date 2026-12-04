using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using System.Windows.Controls;
using System.Windows.Documents;
using FluentAssertions;
using MdPipe.Core.Exceptions;
using MdPipe.Core.Interfaces;
using MdPipe.Core.Models;
using MdPipe.Core.Services;
using MdPipe.Wpf.Services;
using MdPipe.Wpf.ViewModels;
using Microsoft.Extensions.Logging.Abstractions;

namespace MdPipe.Wpf.Tests;

/// <summary>
/// Builds the real windows and lets their bindings resolve. Written after shipping a release that
/// could not open: Run.Text is one of the few dependency properties WPF binds two-way by default,
/// so pointing it at a get-only property throws the moment the window is laid out, and every other
/// test passed because none of them touched the XAML. These assert that the window opens, nothing
/// about how it looks.
/// </summary>
[Collection("ui-strings")]
public sealed class WindowBindingTests : IDisposable
{
    private readonly string _dir = Path.Combine(
        Path.GetTempPath(), "mdpipe-binding-tests", Guid.NewGuid().ToString("N"));

    public WindowBindingTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch (Exception) { }
    }

    [Fact]
    public async Task TheMainWindowOpensWithAnUpdateWaiting()
    {
        // The state that broke: the update bar visible, so its bindings actually get evaluated.
        // With the bar hidden the faulty binding was never reached and everything looked fine.
        var viewModel = await BuildViewModelAsync(announcing: "9.9.9");

        OnUiThread(() => ForceLayout(new MainWindow { DataContext = viewModel }));
    }

    [Fact]
    public async Task TheMainWindowOpensWithNothingToReport()
    {
        var viewModel = await BuildViewModelAsync(announcing: null);

        OnUiThread(() => ForceLayout(new MainWindow { DataContext = viewModel }));
    }

    [Fact]
    public async Task AfterAFailedStart_TheUpdateLinkCanBeClicked()
    {
        // On this path the notice only arrives after a network call, once the window has settled,
        // and WPF only re-asks a command whether it can run when something tells it to. The link
        // showed up greyed out and the first click did nothing, on exactly the screen it was for.
        var viewModel = BuildViewModel(announcing: "9.9.9", brokenEnvironment: true, slowManifest: true);
        Hyperlink? link = null;

        OnUiThread(() =>
        {
            var window = new MainWindow { DataContext = viewModel };
            ForceLayout(window);
            link = FindHyperlink(window, "UpdateNotice.InstallCommand");
        });

        await UiThread.InvokeAsync(viewModel.InitializeAsync).Task.Unwrap();
        UiThread.Invoke(() => { }, DispatcherPriority.SystemIdle);

        viewModel.UpdateNotice.HasNotice.Should().BeTrue();
        link.Should().NotBeNull();
        UiThread.Invoke(() => link!.IsEnabled).Should().BeTrue("the link is the whole point of the bar");
    }

    /// <summary>Finds a hyperlink by the binding path of its command, which is what the XAML names.</summary>
    private static Hyperlink? FindHyperlink(DependencyObject root, string commandPath)
    {
        foreach (var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
        {
            if (child is Hyperlink link &&
                link.GetBindingExpression(Hyperlink.CommandProperty)?.ParentBinding.Path.Path == commandPath)
                return link;

            if (FindHyperlink(child, commandPath) is { } found) return found;
        }

        return null;
    }

    [Fact]
    public async Task TheDropZoneCanBeReachedWithTheKeyboard()
    {
        // It only reacted to the mouse: no Tab stop, no Enter, and nothing for a screen reader to say.
        var viewModel = await BuildViewModelAsync(announcing: null);

        OnUiThread(() =>
        {
            var window = new MainWindow { DataContext = viewModel };
            ForceLayout(window);
            var zone = (UIElement)window.FindName("DropZone");

            zone.Focusable.Should().BeTrue();
            System.Windows.Input.KeyboardNavigation.GetIsTabStop(zone).Should().BeTrue();
            System.Windows.Automation.AutomationProperties.GetName(zone).Should().NotBeNullOrWhiteSpace();
        });
    }

    [Fact]
    public void TheAboutWindowOpens()
    {
        OnUiThread(() => ForceLayout(new AboutWindow()));
    }

    public static TheoryData<string> EveryLanguage => [.. InterfaceLanguage.Available.Select(l => l.Code)];

    [Theory]
    [MemberData(nameof(EveryLanguage))]
    public async Task EveryWindowOpensInEveryLanguage(string code)
    {
        var previous = MdPipe.Wpf.Resources.Strings.Culture;
        MdPipe.Wpf.Resources.Strings.Culture = new System.Globalization.CultureInfo(code);
        try
        {
            var viewModel = await BuildViewModelAsync(announcing: "9.9.9");
            var settings = UserSettings.Load(Path.Combine(_dir, "settings.json"));
            settings.Connected = true;
            settings.Web = true;
            settings.Images = MdPipe.Core.Models.ImageReader.OpenAi;

            OnUiThread(() =>
            {
                ForceLayout(new MainWindow { DataContext = viewModel });
                ForceLayout(new OptionsWindow(new OptionsViewModel(settings)));
                ForceLayout(new WhatsNewWindow());
                ForceLayout(new AboutWindow());
            });
        }
        finally
        {
            MdPipe.Wpf.Resources.Strings.Culture = previous;
        }
    }

    [Theory]
    [InlineData("en")]
    [InlineData("es")]
    public void TheWhatsNewWindowOpens(string culture)
    {
        var previous = MdPipe.Wpf.Resources.Strings.Culture;
        MdPipe.Wpf.Resources.Strings.Culture = new System.Globalization.CultureInfo(culture);
        try
        {
            OnUiThread(() => ForceLayout(new WhatsNewWindow()));
        }
        finally
        {
            MdPipe.Wpf.Resources.Strings.Culture = previous;
        }
    }

    [Theory]
    [InlineData("en", false)]
    [InlineData("es", true)]
    public void TheOptionsWindowOpens(string culture, bool connected)
    {
        var previous = MdPipe.Wpf.Resources.Strings.Culture;
        MdPipe.Wpf.Resources.Strings.Culture = new System.Globalization.CultureInfo(culture);
        try
        {
            var settings = UserSettings.Load(Path.Combine(_dir, "settings.json"));
            settings.Connected = connected;
            settings.Web = connected;
            settings.Images = connected ? MdPipe.Core.Models.ImageReader.OpenAi : MdPipe.Core.Models.ImageReader.None;
            OnUiThread(() => ForceLayout(new OptionsWindow(new OptionsViewModel(settings))));
        }
        finally
        {
            MdPipe.Wpf.Resources.Strings.Culture = previous;
        }
    }

    [Fact]
    public void TheFormatsWindowOpens()
    {
        var catalog = new FormatCatalog("0.1.7", [".pdf", ".docx"], [], IsBaseline: false);
        OnUiThread(() => ForceLayout(new FormatsWindow(catalog)));
    }

    /// <summary>
    /// Lays the window out without putting it on screen, which is what makes every binding
    /// evaluate. Showing it would need a message loop and would leave windows around in CI.
    /// </summary>
    private static void ForceLayout(Window window)
    {
        window.Measure(new Size(1024, 768));
        window.Arrange(new Rect(0, 0, 1024, 768));
        window.UpdateLayout();
    }

    /// <summary>
    /// Builds a view model in the state the window should be laid out in.
    /// </summary>
    /// <remarks>
    /// Deliberately not on the interface thread. Preparing the environment awaits, and its
    /// continuation wants the thread it started on, so blocking that thread while waiting for it
    /// deadlocks. The view model has no thread affinity of its own until a binding attaches.
    /// </remarks>
    private async Task<MainViewModel> BuildViewModelAsync(string? announcing)
    {
        var viewModel = BuildViewModel(announcing);

        // The bar only appears once the environment check has run, so wait for it here rather than
        // laying out a window whose interesting half is still hidden.
        await viewModel.InitializeAsync();
        return viewModel;
    }

    private MainViewModel BuildViewModel(string? announcing, bool brokenEnvironment = false, bool slowManifest = false)
    {
        var manifest = new StubManifest(announcing is null
            ? null
            : new AppRelease(announcing, "https://example.invalid/r", DownloadUrl: "https://example.invalid/e"),
            slowManifest);

        var formats = new FormatCatalogProvider(Path.Combine(_dir, "no-catalog.json"));
        var environment = new StubEnvironment(brokenEnvironment);

        return new MainViewModel(
            new SetupOrchestrator(manifest, manifest, environment, new VersionGateService(),
                NullLogger<SetupOrchestrator>.Instance),
            new StubConverter(),
            environment,
            new InputResolver(formats),
            formats,
            new StubDialogs(),
            new AppUpdateService(new VersionGateService()),
            new StubInstaller(),
            UserSettings.Load(Path.Combine(_dir, "settings.json")),
            "0.1.0");
    }

    /// <summary>
    /// Runs the action on the one interface thread these tests share.
    /// </summary>
    /// <remarks>
    /// One thread for the whole run, not one per test. WPF allows a single Application per process
    /// and refuses to have its ResourceAssembly set twice, so standing a fresh one up each time
    /// fails on the second test. Any exception is carried back so the test fails with the real
    /// reason rather than a timeout.
    /// </remarks>
    private static void OnUiThread(Action action)
    {
        Exception? failure = null;
        _dispatcherFailure = null;
        lock (BindingProblems) BindingProblems.Clear();

        UiThread.Invoke(() =>
        {
            try { action(); }
            catch (Exception ex) { failure = ex; }
        });

        // Layout finishes on the dispatcher queue, after Invoke has already returned, so a binding
        // that cannot be established surfaces later and on that thread. Draining the queue at the
        // lowest priority waits for all of it; without this the check runs too early and a broken
        // binding passes, and without the handler the whole test host goes down instead of one
        // test failing with a reason.
        UiThread.Invoke(() => { }, DispatcherPriority.SystemIdle);

        if (failure is null && _dispatcherFailure is not null) failure = _dispatcherFailure;

        if (failure is not null) throw failure;

        // A binding whose path does not exist is the quiet half of this. WPF does not throw for it,
        // it writes a line and carries on showing nothing, so a mistyped property would sail through
        // a test that only watches for exceptions. Renaming one is exactly the sort of change that
        // makes that happen.
        lock (BindingProblems) BindingProblems.Should().BeEmpty("every binding in the window should resolve");
    }

    private static Exception? _dispatcherFailure;

    private static readonly List<string> BindingProblems = [];

    /// <summary>Collects what WPF says about bindings it could not resolve.</summary>
    private sealed class BindingListener : TraceListener
    {
        public override void Write(string? message) { }

        public override void WriteLine(string? message)
        {
            if (message is { Length: > 0 }) lock (BindingProblems) BindingProblems.Add(message);
        }
    }

    private static Dispatcher UiThread => UiThreadHolder.Value;

    private static readonly Lazy<Dispatcher> UiThreadHolder = new(() =>
    {
        var ready = new TaskCompletionSource<Dispatcher>();

        var thread = new Thread(() =>
        {
            // The palette the windows are built from, loaded straight from the assembly that ships
            // it. A plain Application rather than MdPipe's own: constructing that one builds the
            // dependency injection host, which has no business being alive in a test about markup.
            // The absolute pack URI names the assembly, so nothing depends on what the test host
            // decided the entry assembly was.
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            app.Resources.MergedDictionaries.Add(new ResourceDictionary
            {
                Source = new Uri("pack://application:,,,/MdPipe;component/Resources/Theme.xaml", UriKind.Absolute)
            });

            // WPF reports unresolved bindings through this rather than by throwing.
            PresentationTraceSources.Refresh();
            PresentationTraceSources.DataBindingSource.Listeners.Add(new BindingListener());
            PresentationTraceSources.DataBindingSource.Switch.Level = SourceLevels.Error;

            Dispatcher.CurrentDispatcher.UnhandledException += (_, e) =>
            {
                _dispatcherFailure = e.Exception;
                e.Handled = true;
            };

            ready.SetResult(Dispatcher.CurrentDispatcher);
            Dispatcher.Run();
        })
        {
            IsBackground = true
        };

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();

        return ready.Task.GetAwaiter().GetResult();
    }, LazyThreadSafetyMode.ExecutionAndPublication);

    /// <param name="slow">Answers asynchronously, the way a real network request does.</param>
    private sealed class StubManifest(AppRelease? app, bool slow = false) : IBuildManifestProvider, IManifestProvider
    {
        public async Task<CompatibilityManifest> GetManifestAsync(CancellationToken cancellationToken = default)
        {
            if (slow) await Task.Delay(50, cancellationToken);

            return new CompatibilityManifest
            {
                StableVersion = "0.1.7",
                CompatibleVersions = new List<string> { "0.1.7" }.AsReadOnly(),
                App = app
            };
        }
    }

    private sealed class StubEnvironment(bool broken = false) : IPythonEnvironmentManager
    {
        public Task<IReadOnlyList<string>> MissingFeaturesAsync(
            IReadOnlyCollection<string> features, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<string>>([]);

        public Task InstallFeaturesAsync(
            IReadOnlyCollection<string> features, string markItDownVersion, IProgress<string>? progress = null,
            CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<PythonEnvironmentInfo> GetEnvironmentInfoAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(broken
                ? new PythonEnvironmentInfo { IsReady = false, MissingReason = "not set up" }
                : new PythonEnvironmentInfo { IsReady = true, InstalledMarkItDownVersion = "0.1.7" });

        public Task SetupAsync(string markItDownVersion, bool forceReinstall = false, IProgress<string>? progress = null, CancellationToken cancellationToken = default) =>
            broken ? Task.FromException(new PythonEnvironmentException("cannot install")) : Task.CompletedTask;

        public Task<string?> GetInstalledVersionAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<string?>("0.1.7");

        public Task EnsureFormatCatalogAsync(string? installedVersion = null, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }

    private sealed class StubConverter : IMarkItDownConverter
    {
        public async IAsyncEnumerable<ConversionResult> ConvertManyAsync(
            IReadOnlyList<ConversionRequest> requests,
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            await Task.CompletedTask;
            yield break;
        }
    }

    private sealed class StubDialogs : IDialogService
    {
        public void ShowMessage(string message, string title, DialogKind kind) { }
        public bool Confirm(string message, string title) => false;
        public OverwriteChoice AskOverwrite(int count) => OverwriteChoice.Replace;
        public void OpenLink(string url) { }
        public void RestartWith(string executablePath) { }
        public string? PickFolder(string title) => null;
        public void OpenFolder(string path) { }
    }

    private sealed class StubInstaller : IAppUpdateInstaller
    {
        public bool CanInstall => true;

        public Task<string> InstallAsync(AppUpdate update, IProgress<string>? progress = null, CancellationToken cancellationToken = default) =>
            Task.FromResult("");

        public void CleanUpPreviousUpdate() { }
    }
}
