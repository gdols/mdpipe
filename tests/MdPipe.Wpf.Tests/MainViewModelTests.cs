using System.Globalization;
using System.IO;
using FluentAssertions;
using MdPipe.Core.Exceptions;
using MdPipe.Core.Interfaces;
using MdPipe.Core.Models;
using MdPipe.Core.Services;
using MdPipe.Wpf;
using MdPipe.Wpf.Resources;
using MdPipe.Wpf.Services;
using MdPipe.Wpf.ViewModels;
using Microsoft.Extensions.Logging.Abstractions;

namespace MdPipe.Wpf.Tests;

/// <summary>
/// Covers the batch logic the desktop app runs on. Everything that talks to Windows goes through
/// <see cref="IDialogService"/>, so nothing here can hang on a message box waiting to be dismissed.
/// </summary>
[Collection("ui-strings")]
public sealed class MainViewModelTests : IDisposable
{
    // The status messages are localised now, so the assertions below would follow whatever language
    // the developer's Windows happens to be in. Pin it.
    private readonly CultureInfo? _previousCulture = Strings.Culture;

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "mdpipe-wpf-tests", Guid.NewGuid().ToString("N"));
    private readonly FakeConverter _converter = new();
    private readonly FakeDialogs _dialogs = new();
    private readonly FakeEnvironment _environment = new();
    private readonly FakeManifest _manifest = new();
    private readonly FakeUpdateInstaller _installer = new();

    public MainViewModelTests()
    {
        Strings.Culture = new CultureInfo("en");
        Directory.CreateDirectory(_dir);
    }

    public void Dispose()
    {
        Strings.Culture = _previousCulture;
        try { Directory.Delete(_dir, recursive: true); } catch { }
    }

    /// <summary>What the build under test claims to be, so update tests can sit either side of it.</summary>
    private const string RunningVersion = "0.4.0";

    private MainViewModel BuildSut()
    {
        var orchestrator = new SetupOrchestrator(
            _manifest, _manifest, _environment, new VersionGateService(), NullLogger<SetupOrchestrator>.Instance);

        // Both pointed at paths that don't exist, so the tests never read or write the real machine's
        // catalog or the user's saved preferences.
        var formats = new FormatCatalogProvider(Path.Combine(_dir, "no-catalog.json"));

        return new MainViewModel(
            orchestrator, _converter, _environment, new InputResolver(formats), formats, _dialogs,
            new AppUpdateService(new VersionGateService()),
            _installer,
            UserSettings.Load(Path.Combine(_dir, "settings.json")),
            RunningVersion);
    }

    private string CreateFile(string relativePath)
    {
        var full = Path.Combine(_dir, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        File.WriteAllText(full, "x");
        return full;
    }

    private static async Task ConvertAndWait(MainViewModel vm)
    {
        vm.ConvertCommand.Execute(null);
        for (var i = 0; i < 200 && vm.IsBusy; i++) await Task.Delay(10);
        vm.IsBusy.Should().BeFalse("the conversion should have finished by now");
    }

    [Fact]
    public async Task Converting_MarksEveryFileDone()
    {
        var vm = BuildSut();
        await vm.AddFilesAsync([CreateFile("a.pdf"), CreateFile("b.docx")]);

        await ConvertAndWait(vm);

        vm.Files.Should().OnlyContain(f => f.Status == FileStatus.Done);
        vm.StatusMessage.Should().Contain("2");
    }

    [Fact]
    public async Task OnceEverythingIsConverted_ConvertIsNoLongerOffered()
    {
        // It used to stay enabled, and pressing it again reported "Done · 0 file(s) converted".
        var vm = BuildSut();
        await vm.InitializeAsync();
        await vm.AddFilesAsync([CreateFile("a.pdf")]);
        vm.ConvertCommand.CanExecute(null).Should().BeTrue();

        await ConvertAndWait(vm);

        vm.ConvertCommand.CanExecute(null).Should().BeFalse("there is nothing left to convert");

        await vm.AddFilesAsync([CreateFile("b.pdf")]);
        vm.ConvertCommand.CanExecute(null).Should().BeTrue("a new file is waiting");
    }

    [Fact]
    public async Task AFailedFileCanBeTriedAgain()
    {
        _converter.FailFor.Add("bad.xlsx");
        var vm = BuildSut();
        await vm.InitializeAsync();
        await vm.AddFilesAsync([CreateFile("bad.xlsx")]);

        await ConvertAndWait(vm);

        vm.ConvertCommand.CanExecute(null).Should().BeTrue();
    }

    [Fact]
    public async Task AnAudioFile_IsSkippedInGreyNotFailedInRed()
    {
        _converter.SkipFor.Add("voice.wav");
        var vm = BuildSut();
        await vm.InitializeAsync();
        await vm.AddFilesAsync([CreateFile("voice.wav"), CreateFile("report.pdf")]);

        await ConvertAndWait(vm);

        var audio = vm.Files.Single(f => f.FileName == "voice.wav");
        audio.Status.Should().Be(FileStatus.Skipped);
        audio.StatusText.Should().Be("Skipped");
        audio.StatusTip.Should().Be("MdPipe doesn't transcribe audio.", "the reason is there on hover");
        vm.StatusMessage.Should().Be("Done · converted: 1 · skipped: 1");
        vm.ConvertCommand.CanExecute(null).Should().BeFalse("trying it again would only skip it again");
    }

    [Theory]
    [InlineData(OverwriteChoice.Replace, "notes.md", "converted")]
    [InlineData(OverwriteChoice.KeepBoth, "notes-2.md", "my own notes")]
    public async Task AMarkdownFileAlreadyThere_IsOnlyReplacedIfTheUserSaysSo(
        OverwriteChoice choice, string writtenTo, string leftInNotesMd)
    {
        // It used to be replaced without a word, and it could just as well be something written by hand.
        File.WriteAllText(Path.Combine(_dir, "notes.md"), "my own notes");
        _dialogs.Overwrite = choice;
        _converter.WriteFiles = true;
        var vm = BuildSut();
        await vm.AddFilesAsync([CreateFile("notes.docx")]);

        await ConvertAndWait(vm);

        _dialogs.OverwriteAsked.Should().Be(1);
        vm.Files.Single().OutputPath.Should().Be(Path.Combine(_dir, writtenTo));
        File.ReadAllText(Path.Combine(_dir, "notes.md")).Should().Contain(leftInNotesMd);
    }

    [Fact]
    public async Task CancellingTheOverwriteQuestion_ConvertsNothing()
    {
        File.WriteAllText(Path.Combine(_dir, "notes.md"), "my own notes");
        _dialogs.Overwrite = OverwriteChoice.Cancel;
        var vm = BuildSut();
        await vm.AddFilesAsync([CreateFile("notes.docx")]);

        await ConvertAndWait(vm);

        vm.Files.Single().Status.Should().Be(FileStatus.Pending);
        File.ReadAllText(Path.Combine(_dir, "notes.md")).Should().Be("my own notes");
    }

    [Fact]
    public async Task NothingAlreadyThere_NothingIsAsked()
    {
        var vm = BuildSut();
        await vm.AddFilesAsync([CreateFile("fresh.pdf")]);

        await ConvertAndWait(vm);

        _dialogs.OverwriteAsked.Should().Be(0);
    }

    [Theory]
    [InlineData(1, "Done · 1 file converted")]
    [InlineData(2, "Done · 2 files converted")]
    public async Task TheSummaryUsesSingularAndPlural(int count, string expected)
    {
        var vm = BuildSut();
        await vm.AddFilesAsync(Enumerable.Range(0, count).Select(i => CreateFile($"f{i}.pdf")));

        await ConvertAndWait(vm);

        vm.StatusMessage.Should().Be(expected);
    }

    [Fact]
    public async Task AFileThatFails_DoesNotStopTheRest()
    {
        _converter.FailFor.Add("bad.xlsx");
        var vm = BuildSut();
        await vm.AddFilesAsync([CreateFile("a.pdf"), CreateFile("bad.xlsx"), CreateFile("c.docx")]);

        await ConvertAndWait(vm);

        vm.Files.Where(f => f.Status == FileStatus.Done).Should().HaveCount(2);
        vm.Files.Single(f => f.Status == FileStatus.Error).ErrorMessage.Should().NotBeNullOrEmpty();
        vm.StatusMessage.Should().Contain("2/3");
    }

    [Fact]
    public async Task TwoFilesWithTheSameName_DoNotOverwriteEachOther()
    {
        var vm = BuildSut();
        vm.OutputFolder = Path.Combine(_dir, "out");
        await vm.AddFilesAsync([CreateFile("2025/report.pdf"), CreateFile("2026/report.pdf")]);

        await ConvertAndWait(vm);

        var written = vm.Files.Select(f => f.OutputPath).ToList();
        written.Should().OnlyHaveUniqueItems();
        vm.StatusMessage.Should().Contain("renamed");
    }

    [Fact]
    public async Task Cancelling_LeavesTheUntouchedFilesPending()
    {
        _converter.PauseBefore = "slow.pdf";
        var vm = BuildSut();
        await vm.AddFilesAsync([CreateFile("a.pdf"), CreateFile("slow.pdf"), CreateFile("c.pdf")]);

        vm.ConvertCommand.Execute(null);
        for (var i = 0; i < 200 && !_converter.Paused; i++) await Task.Delay(10);
        vm.CancelCommand.Execute(null);
        _converter.Release();
        for (var i = 0; i < 200 && vm.IsBusy; i++) await Task.Delay(10);

        vm.StatusMessage.Should().Contain("Cancelled");
        vm.Files.Should().Contain(f => f.Status == FileStatus.Pending);
    }

    [Fact]
    public async Task TheWindowHandsTheReleaseItLearnedAboutToTheNotice()
    {
        // The notice looks after itself and is tested on its own; what belongs here is the wiring,
        // that the answer coming back from setup actually reaches it.
        _manifest.App = new AppRelease("9.9.9", "https://example.invalid/r");
        var vm = BuildSut();

        await vm.InitializeAsync();

        vm.UpdateNotice.HasNotice.Should().BeTrue();
        vm.UpdateNotice.Update!.Version.Should().Be("9.9.9");
    }

    [Fact]
    public async Task WhenSetupFails_TheNewerVersionIsStillOffered()
    {
        // The case this exists for. Somebody with Python 3.14 could not get past their first run,
        // and the release that fixed it was the one thing they could never be told about, because
        // the notice was only ever worked out on the way through a run that finished.
        _environment.ThrowOnSetup = new PythonEnvironmentException("MarkItDown cannot be installed on this Python");
        _manifest.App = new AppRelease("9.9.9", "https://example.invalid/r");
        var vm = BuildSut();

        await vm.InitializeAsync();

        vm.IsReady.Should().BeFalse("the environment is still broken");
        vm.UpdateNotice.HasNotice.Should().BeTrue("which is exactly when it is worth saying");
        vm.UpdateNotice.Update!.Version.Should().Be("9.9.9");
    }

    [Fact]
    public async Task WhenSetupFails_TheNoticeSaysItMightBeTheFix()
    {
        // Different sentence from the one somebody with a working copy gets. They are not being
        // offered an improvement, they are being offered a way out.
        _environment.ThrowOnSetup = new PythonEnvironmentException("nope");
        _manifest.App = new AppRelease("9.9.9", "https://example.invalid/r");
        var vm = BuildSut();

        await vm.InitializeAsync();

        vm.UpdateNotice.Message.Should().Contain("might fix this");
    }

    [Fact]
    public async Task WhenSetupWorks_TheNoticeKeepsItsOrdinaryWording()
    {
        _manifest.App = new AppRelease("9.9.9", "https://example.invalid/r");
        var vm = BuildSut();

        await vm.InitializeAsync();

        vm.IsReady.Should().BeTrue();
        vm.UpdateNotice.Message.Should().NotContain("might fix this");
    }

    [Fact]
    public async Task WhenSetupFailsAndThereIsNoNewerVersion_NothingIsOffered()
    {
        // A failure is not a reason to invent a notice. There has to be something newer.
        _environment.ThrowOnSetup = new PythonEnvironmentException("nope");
        var vm = BuildSut();

        await vm.InitializeAsync();

        vm.IsReady.Should().BeFalse();
        vm.UpdateNotice.HasNotice.Should().BeFalse();
    }

    [Fact]
    public async Task WhenSetupFails_TheDialogSaysWhereTheDetailsAre()
    {
        // The dialog used to be all there was to send; now there is a log file, and it says where.
        _environment.ThrowOnSetup = new PythonEnvironmentException("pip gave up");
        var vm = BuildSut();

        await vm.InitializeAsync();

        _dialogs.Messages.Should().ContainSingle().Which.Message
            .Should().Contain("pip gave up").And.Contain("mdpipe.log");
    }

    [Fact]
    public async Task FilesDroppedWhileTheEnvironmentPrepares_StillGetAdded()
    {
        // The first run spends minutes downloading Python and MarkItDown. A drop during that used to
        // hit an IsBusy guard and vanish without a message, which is the worst possible answer.
        _environment.Gate = new TaskCompletionSource();
        var vm = BuildSut();
        var preparing = vm.InitializeAsync();
        vm.IsBusy.Should().BeTrue("the environment is still being prepared");

        await vm.AddFilesAsync([CreateFile("dropped.pdf")]);

        vm.Files.Select(f => Path.GetFileName(f.SourcePath)).Should().BeEquivalentTo(["dropped.pdf"]);

        _environment.Gate.SetResult();
        await preparing;
    }

    [Fact]
    public async Task FilesDroppedDuringAConversion_AreIgnored()
    {
        // The one case that still has to be refused: the batch already knows what it is converting.
        _converter.PauseBefore = "slow.pdf";
        var vm = BuildSut();
        await vm.AddFilesAsync([CreateFile("slow.pdf")]);
        vm.ConvertCommand.Execute(null);
        for (var i = 0; i < 200 && !_converter.Paused; i++) await Task.Delay(10);

        await vm.AddFilesAsync([CreateFile("late.pdf")]);

        vm.Files.Should().NotContain(f => Path.GetFileName(f.SourcePath) == "late.pdf");

        _converter.Release();
        for (var i = 0; i < 200 && vm.IsBusy; i++) await Task.Delay(10);
    }

    [Fact]
    public async Task AddingAPathThatIsNotThere_AddsNothing()
    {
        var vm = BuildSut();

        await vm.AddFilesAsync([Path.Combine(_dir, "definitely-not-here")]);

        vm.Files.Should().BeEmpty();
    }

    [Fact]
    public async Task AddingAFolder_TakesTheConvertibleFilesAndLeavesTheRest()
    {
        var vm = BuildSut();
        CreateFile("drop/report.pdf");
        CreateFile("drop/notes.md");        // would convert onto itself
        CreateFile("drop/program.exe");

        await vm.AddFilesAsync([Path.Combine(_dir, "drop")]);

        vm.Files.Select(f => Path.GetFileName(f.SourcePath)).Should().BeEquivalentTo(["report.pdf"]);
    }

    private string SettingsPath => Path.Combine(_dir, "settings.json");

    [Fact]
    public void ANewInstall_SaysPrivate_AndOffersNoWebAddress()
    {
        var vm = BuildSut();

        vm.IsConnected.Should().BeFalse();
        vm.ModeText.Should().Be("Private");
        vm.ShowWebAddress.Should().BeFalse();
    }

    [Fact]
    public async Task SavingOptions_SaysWhatIsConnected_AndDownloadsWhatItNeeds()
    {
        var vm = BuildSut();
        await vm.InitializeAsync();
        var options = vm.CreateOptions();
        options.Connected = true;
        options.Web = true;
        options.ReadImages = true;   // Ollama is the first choice

        await vm.SaveOptionsAsync(options);

        vm.IsConnected.Should().BeTrue();
        vm.ModeText.Should().Be("Connected: web pages, images with Ollama");
        vm.ShowWebAddress.Should().BeTrue();
        _environment.InstallCalls.Should().ContainSingle().Which.Should().BeEquivalentTo(["web", "images-llm"]);
        UserSettings.Load(SettingsPath).Connected.Should().BeTrue("it is remembered");
    }

    [Fact]
    public async Task SavingTheSameOptionsAgain_DoesntDownloadAgain()
    {
        var vm = BuildSut();
        await vm.InitializeAsync();
        var options = vm.CreateOptions();
        options.Connected = true;
        options.Web = true;
        await vm.SaveOptionsAsync(options);

        await vm.SaveOptionsAsync(vm.CreateOptions());

        _environment.InstallCalls.Should().ContainSingle();
    }

    [Fact]
    public async Task ADownloadThatFails_KeepsTheOptionsAndSaysSo()
    {
        _environment.ThrowOnInstall = new MdPipe.Core.Exceptions.PythonEnvironmentException("no network");
        var vm = BuildSut();
        await vm.InitializeAsync();
        var options = vm.CreateOptions();
        options.Connected = true;
        options.Web = true;

        await vm.SaveOptionsAsync(options);

        _dialogs.Messages.Should().ContainSingle();
        UserSettings.Load(SettingsPath).Web.Should().BeTrue("saving again retries the download");
        vm.IsBusy.Should().BeFalse();
    }

    [Fact]
    public async Task GoingBackToPrivate_TurnsItAllOffInOneGo()
    {
        var vm = BuildSut();
        await vm.InitializeAsync();
        var options = vm.CreateOptions();
        options.Connected = true;
        options.Web = true;
        await vm.SaveOptionsAsync(options);

        var back = vm.CreateOptions();
        back.IsPrivate = true;
        await vm.SaveOptionsAsync(back);

        vm.ModeText.Should().Be("Private");
        vm.ShowWebAddress.Should().BeFalse();
    }

    [Fact]
    public async Task AWebAddress_IsCheckedAndAdded_AndItsMarkdownIsNamedAfterThePage()
    {
        var output = Path.Combine(_dir, "out");
        Directory.CreateDirectory(output);
        _dialogs.FolderToReturn = output;
        var vm = BuildSut();
        await vm.InitializeAsync();
        vm.ChooseOutputFolderCommand.Execute(null);
        var options = vm.CreateOptions();
        options.Connected = true;
        options.Web = true;
        await vm.SaveOptionsAsync(options);

        vm.WebAddress = "es.wikipedia.org/wiki/Markdown";
        vm.AddWebAddressCommand.Execute(null);
        vm.WebAddressError.Should().NotBeNull("an address needs http:// or https://");
        vm.Files.Should().BeEmpty();

        vm.WebAddress = "https://es.wikipedia.org/wiki/Markdown";
        vm.AddWebAddressCommand.Execute(null);
        vm.Files.Should().ContainSingle().Which.IsWeb.Should().BeTrue();
        vm.WebAddress.Should().BeEmpty();

        await ConvertAndWait(vm);

        var request = _converter.Requests.Should().ContainSingle().Subject;
        request.SourcePath.Should().Be("https://es.wikipedia.org/wiki/Markdown");
        request.OutputPath.Should().Be(Path.Combine(output, "es.wikipedia.org-wiki-Markdown.md"));
    }

    [Fact]
    public async Task WithUpdateChecksOff_StartUpDoesntLookForANewerMdPipe()
    {
        var settings = UserSettings.Load(SettingsPath);
        settings.CheckForUpdates = false;
        settings.Save();
        _manifest.App = new AppRelease("9.9.9", "https://example.invalid/r");

        var vm = BuildSut();
        await vm.InitializeAsync();

        vm.UpdateNotice.HasNotice.Should().BeFalse();
    }

    [Fact]
    public async Task SwitchingLanguage_RewritesTheStatusAndIsRemembered()
    {
        var vm = BuildSut();
        await vm.InitializeAsync();
        vm.StatusMessage.Should().StartWith("Ready");

        vm.SetLanguage("es");

        vm.StatusMessage.Should().StartWith("Listo", "the status was written in English and is written again");
        UserSettings.Load(Path.Combine(_dir, "settings.json")).Language.Should().Be("es");
    }

    [Fact]
    public void AFirstInstall_HasNothingNewToPointAt()
    {
        BuildSut().HasUnseenNews.Should().BeFalse();
    }

    [Fact]
    public void AfterAnUpdate_WhatsNewIsMarkedUntilItIsOpened()
    {
        // An earlier MdPipe left its engine here and never saved a preference, the usual case for
        // anyone updating from 0.9.1.
        Directory.CreateDirectory(Path.Combine(_dir, "venv"));

        var vm = BuildSut();
        vm.HasUnseenNews.Should().BeTrue();

        vm.MarkNewsSeen();

        vm.HasUnseenNews.Should().BeFalse();
        BuildSut().HasUnseenNews.Should().BeFalse("it is remembered for the next launch");
    }

    [Fact]
    public void TheNextUpdate_MarksWhatsNewAgain()
    {
        File.WriteAllText(Path.Combine(_dir, "settings.json"), """{"NewsSeenFor":"0.3.0"}""");

        BuildSut().HasUnseenNews.Should().BeTrue();
    }

    [Fact]
    public void ALongPdf_ShowsHowFarItHasGot()
    {
        var file = new FileItemViewModel(@"C:\docs\book.pdf") { Status = FileStatus.Converting };

        file.Pages = new ConversionProgress(400, 800);
        file.StatusText.Should().Be("Converting… 400 of 800 pages");

        file.Status = FileStatus.Done;
        file.Status = FileStatus.Converting;
        file.StatusText.Should().Be("Converting…", "converting it again starts without the last run's pages");
    }

    [Fact]
    public void ChoosingAnOutputFolder_RemembersItForNextTime()
    {
        var settingsPath = Path.Combine(_dir, "settings.json");
        var chosen = Path.Combine(_dir, "chosen");
        Directory.CreateDirectory(chosen);
        _dialogs.FolderToReturn = chosen;

        var vm = BuildSut();
        vm.ChooseOutputFolderCommand.Execute(null);

        vm.OutputFolder.Should().Be(chosen);
        File.Exists(settingsPath).Should().BeTrue();
        UserSettings.Load(settingsPath).OutputFolder.Should().Be(chosen);
    }

    [Fact]
    public async Task WhenPythonIsMissing_TheUserIsToldRatherThanLeftGuessing()
    {
        _environment.ThrowOnSetup = new Core.Exceptions.PythonNotFoundException("no python");
        var vm = BuildSut();

        await vm.InitializeAsync();

        vm.IsReady.Should().BeFalse();
        vm.ShowReinstall.Should().BeTrue();
        _dialogs.Messages.Should().ContainSingle().Which.Title.Should().Be("Python missing");
    }

    private sealed class FakeConverter : IMarkItDownConverter
    {
        public HashSet<string> FailFor { get; } = new(StringComparer.OrdinalIgnoreCase);
        public HashSet<string> SkipFor { get; } = new(StringComparer.OrdinalIgnoreCase);
        public List<ConversionRequest> Requests { get; } = [];
        public string? PauseBefore { get; set; }
        public bool Paused { get; private set; }

        /// <summary>Write the output like the real converter does, for tests about what is on disk.</summary>
        public bool WriteFiles { get; set; }

        private readonly SemaphoreSlim _gate = new(0);
        public void Release() => _gate.Release();

        public async IAsyncEnumerable<ConversionResult> ConvertManyAsync(
            IReadOnlyList<ConversionRequest> requests,
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            foreach (var request in requests)
            {
                cancellationToken.ThrowIfCancellationRequested();
                Requests.Add(request);

                var name = Path.GetFileName(request.SourcePath);
                if (name.Equals(PauseBefore, StringComparison.OrdinalIgnoreCase))
                {
                    Paused = true;
                    await _gate.WaitAsync(CancellationToken.None);
                    cancellationToken.ThrowIfCancellationRequested();
                }

                if (SkipFor.Contains(name))
                {
                    yield return ConversionResult.Skip("MdPipe doesn't transcribe audio.");
                    continue;
                }

                if (FailFor.Contains(name))
                {
                    yield return ConversionResult.Fail("something went wrong with " + name);
                    continue;
                }

                if (WriteFiles && request.OutputPath is not null) File.WriteAllText(request.OutputPath, "converted");
                yield return ConversionResult.Ok("# converted", request.OutputPath);
            }
        }
    }

    private sealed class FakeDialogs : IDialogService
    {
        public List<(string Message, string Title, DialogKind Kind)> Messages { get; } = [];
        public string? FolderToReturn { get; set; }
        public List<string> Opened { get; } = [];

        public void ShowMessage(string message, string title, DialogKind kind) => Messages.Add((message, title, kind));
        public string? PickFolder(string title) => FolderToReturn;
        public void OpenFolder(string path) => Opened.Add(path);

        // Only the update notice asks these, and it is tested where it lives now.
        public bool Confirm(string message, string title) => false;

        public OverwriteChoice Overwrite { get; set; } = OverwriteChoice.Replace;
        public int OverwriteAsked { get; private set; }
        public OverwriteChoice AskOverwrite(int count) { OverwriteAsked = count; return Overwrite; }
        public void OpenLink(string url) { }
        public void RestartWith(string executablePath) { }
    }

    /// <summary>Required to build the view model; the notice that uses it is tested separately.</summary>
    private sealed class FakeUpdateInstaller : IAppUpdateInstaller
    {
        public bool CanInstall => false;

        public Task<string> InstallAsync(
            AppUpdate update, IProgress<string>? progress = null, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("The update flow is covered by UpdateNoticeViewModelTests.");

        public void CleanUpPreviousUpdate() { }
    }

    private sealed class FakeEnvironment : IPythonEnvironmentManager
    {
        public Exception? ThrowOnSetup { get; set; }

        /// <summary>Features whose packages are "installed", and every install asked for.</summary>
        public HashSet<string> Installed { get; } = [];
        public List<string[]> InstallCalls { get; } = [];
        public Exception? ThrowOnInstall { get; set; }

        public Task<IReadOnlyList<string>> MissingFeaturesAsync(
            IReadOnlyCollection<string> features, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<string>>([.. features.Where(f => !Installed.Contains(f))]);

        public Task InstallFeaturesAsync(
            IReadOnlyCollection<string> features, string markItDownVersion, IProgress<string>? progress = null,
            CancellationToken cancellationToken = default)
        {
            InstallCalls.Add([.. features]);
            if (ThrowOnInstall is not null) return Task.FromException(ThrowOnInstall);
            Installed.UnionWith(features);
            return Task.CompletedTask;
        }

        /// <summary>Holds the environment check open so a test can act while the app is busy.</summary>
        public TaskCompletionSource? Gate { get; set; }

        public async Task<PythonEnvironmentInfo> GetEnvironmentInfoAsync(CancellationToken cancellationToken = default)
        {
            if (Gate is not null) await Gate.Task;

            return new PythonEnvironmentInfo
            {
                IsReady = ThrowOnSetup is null,
                PythonExecutable = @"C:\fake\python.exe",
                InstalledMarkItDownVersion = ThrowOnSetup is null ? "0.1.7" : null,
                MissingReason = ThrowOnSetup is null ? null : "not set up"
            };
        }

        public Task SetupAsync(string markItDownVersion, bool forceReinstall = false, IProgress<string>? progress = null, CancellationToken cancellationToken = default) =>
            ThrowOnSetup is not null ? Task.FromException(ThrowOnSetup) : Task.CompletedTask;

        public Task<string?> GetInstalledVersionAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<string?>("0.1.7");

        public Task EnsureFormatCatalogAsync(string? installedVersion = null, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }

    private sealed class FakeManifest : IBuildManifestProvider
    {
        /// <summary>What the manifest claims the newest MdPipe is, or null for the older schema.</summary>
        public AppRelease? App { get; set; }

        public Task<CompatibilityManifest> GetManifestAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(new CompatibilityManifest
            {
                SchemaVersion = App is null ? 1 : 2,
                StableVersion = "0.1.7",
                CompatibleVersions = new List<string> { "0.1.7" }.AsReadOnly(),
                UpdatedAt = DateOnly.FromDateTime(DateTime.Today),
                Notes = string.Empty,
                App = App
            });
    }
}
