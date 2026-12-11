using System.IO.Compression;
using FluentAssertions;
using MdPipe.Core.Exceptions;
using MdPipe.Core.Models;
using MdPipe.Infrastructure.Python;
using Microsoft.Extensions.Logging.Abstractions;

namespace MdPipe.Infrastructure.Tests;

/// <summary>
/// The parts of the environment manager that do not need to start anything, run against a
/// throwaway directory. This is the file most field failures have come out of.
/// </summary>
public sealed class PythonEnvironmentManagerTests : IDisposable
{
    private readonly string _root = Path.Combine(
        Path.GetTempPath(), "mdpipe-env-tests", Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try
        {
            foreach (var file in Directory.EnumerateFiles(_root, "*", SearchOption.AllDirectories))
                File.SetAttributes(file, FileAttributes.Normal);

            Directory.Delete(_root, recursive: true);
        }
        catch (Exception) { }
    }

    private PythonEnvironmentManager Sut() =>
        new(NullLogger<PythonEnvironmentManager>.Instance, new NoHttp(), _root);

    private string Touch(string relativePath, string content = "")
    {
        var path = Path.Combine(_root, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
        return path;
    }

    // --- which interpreter gets used -------------------------------------------------------

    [Fact]
    public void WithNothingInstalled_ThereIsNoInterpreter()
    {
        Sut().PythonExecutable.Should().BeNull();
    }

    [Fact]
    public void AVirtualEnvironmentIsPreferredOverTheEmbeddedOne()
    {
        // The order matters. A virtual environment exists only when a healthy system Python was
        // found, and building on that is cheaper and better behaved than the downloaded embeddable.
        var venv = Touch(@"venv\Scripts\python.exe");
        Touch(@"python\python.exe");

        Sut().PythonExecutable.Should().Be(venv);
    }

    [Fact]
    public void TheEmbeddedOneIsUsedWhenThereIsNoVirtualEnvironment()
    {
        var embedded = Touch(@"python\python.exe");

        Sut().PythonExecutable.Should().Be(embedded);
    }

    [Fact]
    public async Task WithNoInterpreter_TheEnvironmentReportsWhyRatherThanThrowing()
    {
        var info = await Sut().GetEnvironmentInfoAsync();

        info.IsReady.Should().BeFalse();
        info.MissingReason.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task WithNoInterpreter_AskingForTheFormatsDoesNothingQuietly()
    {
        // Called on every setup path, including ones that failed before installing anything.
        var act = () => Sut().EnsureFormatCatalogAsync();

        await act.Should().NotThrowAsync();
        File.Exists(Path.Combine(_root, "formats.json")).Should().BeFalse();
    }

    // --- the worker script ------------------------------------------------------------------

    [Fact]
    public void TheWorkerScriptIsWrittenWhereTheInterpreterCanReachIt()
    {
        var path = Sut().EnsureWorkerScript();

        File.Exists(path).Should().BeTrue();
        File.ReadAllText(path).Should().Contain("MdPipe conversion worker");
    }

    [Fact]
    public void AStaleWorkerScriptIsReplaced()
    {
        // An MdPipe that updated itself must not go on talking to the script the old one left
        // behind, which is a different protocol as far as anyone knows.
        var path = Sut().EnsureWorkerScript();
        File.WriteAllText(path, "print('a script from an older MdPipe')");

        Sut().EnsureWorkerScript();

        File.ReadAllText(path).Should().Contain("MdPipe conversion worker");
    }

    [Fact]
    public void AWorkerScriptThatIsAlreadyCurrentIsLeftAlone()
    {
        var path = Sut().EnsureWorkerScript();
        var written = File.GetLastWriteTimeUtc(path);

        Thread.Sleep(20);
        Sut().EnsureWorkerScript();

        File.GetLastWriteTimeUtc(path).Should().Be(written);
    }

    // --- the embeddable Python's path file ---------------------------------------------------

    [Fact]
    public void TheEmbeddedPythonIsToldToLoadItsPackages()
    {
        // The embeddable ships with "import site" commented out and no site-packages entry, which
        // means pip installs into a folder the interpreter then refuses to look in.
        var pth = Touch(@"python\python312._pth", "python312.zip\n.\n\n#import site\n");

        Sut().EnableEmbeddedSitePackages();

        var lines = File.ReadAllLines(pth);
        lines.Should().Contain("import site");
        lines.Should().NotContain("#import site");
        lines.Should().Contain(@"Lib\site-packages");
    }

    [Fact]
    public void RunningItTwiceChangesNothingTheSecondTime()
    {
        var pth = Touch(@"python\python312._pth", "python312.zip\n.\n\n#import site\n");
        Sut().EnableEmbeddedSitePackages();
        var after = File.ReadAllText(pth);

        Sut().EnableEmbeddedSitePackages();

        File.ReadAllText(pth).Should().Be(after, "a repeated setup should not keep appending lines");
        File.ReadAllLines(pth).Count(l => l.Trim() == "import site").Should().Be(1);
    }

    [Fact]
    public void APathFileThatAlreadyLooksRightGainsNothing()
    {
        // Compared as lines rather than as text: the file is rewritten either way, which normalises
        // the line endings, and that is not what this is about. What matters is that a second entry
        // is not appended to a file that already had one.
        var pth = Touch(@"python\python312._pth", "python312.zip\n.\nLib\\site-packages\nimport site\n");
        var before = File.ReadAllLines(pth);

        Sut().EnableEmbeddedSitePackages();

        File.ReadAllLines(pth).Should().Equal(before);
    }

    [Fact]
    public void NoPathFileAtAll_IsReportedRatherThanThrown()
    {
        Directory.CreateDirectory(Path.Combine(_root, "python"));

        var act = () => Sut().EnableEmbeddedSitePackages();

        act.Should().NotThrow("a missing ._pth is a broken download, not a reason to crash setup");
    }

    // --- deleting an environment before rebuilding it -----------------------------------------

    [Fact]
    public void ReadOnlyFilesDoNotStopAnEnvironmentBeingRemoved()
    {
        // The bug this exists for: the embeddable zip extracts some files read-only, Directory.Delete
        // refuses to touch those, and "reinstall" silently kept the broken environment it was meant
        // to replace. Nothing said so, and the reinstall appeared to work.
        var stubborn = Touch(@"python\Lib\stubborn.pyd", "read only");
        File.SetAttributes(stubborn, FileAttributes.ReadOnly);

        Sut().TryDeleteDir(Path.Combine(_root, "python"));

        Directory.Exists(Path.Combine(_root, "python")).Should().BeFalse();
    }

    [Fact]
    public void DeletingSomethingThatIsNotThereIsFine()
    {
        var act = () => Sut().TryDeleteDir(Path.Combine(_root, "never-existed"));

        act.Should().NotThrow();
    }

    [Fact]
    public void ALockedFileLeavesTheRestAloneRatherThanThrowing()
    {
        // Antivirus and Explorer both hold files open at inconvenient moments. Setup carries on and
        // says so in the log instead of failing outright.
        var locked = Touch(@"python\held-open.dll", "x");
        using var handle = File.Open(locked, FileMode.Open, FileAccess.Read, FileShare.None);

        var act = () => Sut().TryDeleteDir(Path.Combine(_root, "python"));

        act.Should().NotThrow();
    }

    [Fact]
    public void ThePyLauncherIsAskedForUsableVersionsByNameNewestFirst()
    {
        // A bare "py -3" gives the newest Python installed. With 3.15 next to 3.12 that is one
        // MarkItDown can't be installed on, and MdPipe would download a Python the user already has.
        if (!OperatingSystem.IsWindows()) return;

        PythonEnvironmentManager.LauncherCandidates
            .Where(c => c.Exe == "py")
            .Select(c => c.ArgPrefix.Trim())
            .Should().Equal("-3.14", "-3.13", "-3.12", "-3.11", "-3.10");
    }

    [Theory]
    [InlineData("OK 3.13.2", false, true)]     // a system Python only has to be usable
    [InlineData("NO 3.15.1", false, false)]
    [InlineData("OK " + PythonEnvironmentManager.EmbeddedPythonVersion, true, true)]
    [InlineData("OK 3.12.7", true, false)]     // our own, but from an older build: rebuild it
    [InlineData("OK", true, false)]
    [InlineData("", false, false)]
    public void AnEmbeddedPythonFromAnOlderBuildIsRebuilt(string output, bool embedded, bool healthy)
    {
        // Without this an embedded Python, once downloaded, stayed on its version for good, and
        // bumping EmbeddedPythonVersion only ever reached new installs.
        PythonEnvironmentManager.ReadHealth(output, embedded).Should().Be(healthy);
    }

    // --- the engine pack, for computers with no internet ------------------------------------

    /// <summary>A pack next to a pretend MdPipe.exe. The real one holds a whole Python; these
    /// tests only need what the manager looks at before trusting it.</summary>
    private string PackFolder(string version, bool withMarkItDown = true)
    {
        var folder = Path.Combine(_root, "exe");
        Directory.CreateDirectory(folder);
        using var zip = ZipFile.Open(Path.Combine(folder, PythonEnvironmentManager.PackFileName(version)), ZipArchiveMode.Create);
        zip.CreateEntry("python.exe");
        if (withMarkItDown) zip.CreateEntry($"Lib/site-packages/markitdown-{version}.dist-info/METADATA");
        return folder;
    }

    private PythonEnvironmentManager SutWithPack(string folder) =>
        new(NullLogger<PythonEnvironmentManager>.Instance, new NoHttp(), _root, folder);

    [Fact]
    public async Task APackForThisVersion_SetsUpWithoutDownloadingAnything()
    {
        // A venv on a system Python would be picked before the pack, so it has to go.
        Touch(@"venv\Scripts\python.exe");
        var sut = SutWithPack(PackFolder("0.1.10"));

        (await sut.TryInstallFromPackAsync("0.1.10", null, default)).Should().BeTrue();

        sut.PythonExecutable.Should().Be(Path.Combine(_root, "python", "python.exe"));
        Directory.Exists(Path.Combine(_root, "venv")).Should().BeFalse();
    }

    [Fact]
    public async Task APackForAnotherVersion_IsLeftAlone()
    {
        var sut = SutWithPack(PackFolder("0.1.9"));

        (await sut.TryInstallFromPackAsync("0.1.10", null, default)).Should().BeFalse();
    }

    [Fact]
    public async Task ABrokenPack_SaysSoAndLeavesTheEngineThatWasThere()
    {
        var existing = Touch(@"python\python.exe");
        var sut = SutWithPack(PackFolder("0.1.10", withMarkItDown: false));

        var act = () => sut.TryInstallFromPackAsync("0.1.10", null, default);

        (await act.Should().ThrowAsync<PythonEnvironmentException>())
            .Which.Message.Should().Contain(PythonEnvironmentManager.PackFileName("0.1.10"));
        File.Exists(existing).Should().BeTrue();
    }

    /// <summary>The .sha256 the release publishes next to the pack, in the same "HASH  name" form.</summary>
    private static void WriteChecksum(string folder, string version, string? hash = null)
    {
        var pack = Path.Combine(folder, PythonEnvironmentManager.PackFileName(version));
        hash ??= Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(pack)));
        File.WriteAllText(pack + ".sha256", $"{hash}  {Path.GetFileName(pack)}");
    }

    [Fact]
    public async Task APackThatMatchesItsChecksum_IsInstalled()
    {
        var folder = PackFolder("0.1.10");
        WriteChecksum(folder, "0.1.10");

        (await SutWithPack(folder).TryInstallFromPackAsync("0.1.10", null, default)).Should().BeTrue();
    }

    [Fact]
    public async Task APackThatDoesntMatchItsChecksum_IsTurnedDown_AndTheEngineStays()
    {
        var existing = Touch(@"python\python.exe");
        var folder = PackFolder("0.1.10");
        WriteChecksum(folder, "0.1.10", hash: new string('0', 64));

        var act = () => SutWithPack(folder).TryInstallFromPackAsync("0.1.10", null, default);

        (await act.Should().ThrowAsync<PythonEnvironmentException>())
            .Which.Message.Should().Contain("doesn't match");
        File.Exists(existing).Should().BeTrue();
        Directory.Exists(Path.Combine(_root, "python.new")).Should().BeFalse();
    }

    // --- a setup cut short must never leave a broken engine behind ---------------------------

    [Fact]
    public async Task AnEngineInUse_IsLeftWhole_InsteadOfHalfDeleted()
    {
        var python = Touch(@"python\python.exe");
        var dll = Touch(@"python\python314.dll");
        var sut = SutWithPack(PackFolder("0.1.10"));

        // Something holds the DLL, as a pip left running once did. Deleting the folder in place
        // used to remove python.exe and stop at the DLL, leaving an engine that can't start.
        using (File.Open(dll, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            var act = () => sut.TryInstallFromPackAsync("0.1.10", null, default);
            (await act.Should().ThrowAsync<PythonEnvironmentException>()).Which.Message.Should().Contain("Close any other MdPipe");
        }

        File.Exists(python).Should().BeTrue();
        File.Exists(dll).Should().BeTrue();
        Directory.Exists(Path.Combine(_root, "python.new")).Should().BeFalse();
    }

    [Fact]
    public async Task WhatACutShortSetupLeftBehind_IsCleared()
    {
        Touch(@"python.new\python.exe");
        Touch(@"python.old-0123456789abcdef\python.exe");
        Touch(@"venv.old-0123456789abcdef\Scripts\python.exe");
        var sut = SutWithPack(PackFolder("0.1.10"));

        await sut.SetupAsync("0.1.10");

        Directory.GetDirectories(_root).Select(Path.GetFileName).Should().NotContain(
            name => name!.StartsWith("python.new") || name.Contains(".old-"));
        sut.PythonExecutable.Should().Be(Path.Combine(_root, "python", "python.exe"));
    }

    [Fact]
    public async Task APythonThatCantLoadItsDll_IsReportedBroken_WithoutHangingOnAWindowsErrorBox()
    {
        // A real python.exe with its python3xx.dll left out, which is what an interrupted setup
        // used to leave. Skipped where no ordinary Python is installed.
        var real = (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator)
            .Where(dir => dir.Length > 0 && !dir.Contains("WindowsApps", StringComparison.OrdinalIgnoreCase))
            .Select(dir => Path.Combine(dir, "python.exe"))
            .FirstOrDefault(exe => File.Exists(exe) && Directory.GetFiles(Path.GetDirectoryName(exe)!, "python3*.dll").Length > 0);
        if (real is null) return;

        Directory.CreateDirectory(Path.Combine(_root, "python"));
        File.Copy(real, Path.Combine(_root, "python", "python.exe"));
        var sut = SutWithPack(PackFolder("0.1.10"));

        var started = DateTime.UtcNow;
        var info = await sut.GetEnvironmentInfoAsync();

        info.IsReady.Should().BeFalse();
        (DateTime.UtcNow - started).Should().BeLessThan(TimeSpan.FromSeconds(20));

        // And the next setup replaces it instead of tripping over it.
        await sut.SetupAsync("0.1.10");
        new FileInfo(Path.Combine(_root, "python", "python.exe")).Length.Should().Be(0, "the pack's python.exe is in its place");
        Directory.GetDirectories(_root).Should().NotContain(dir => dir.Contains(".old-"));
    }

    [Fact]
    public void EveryPythonMdPipeStarts_EndsWhenMdPipeEnds()
    {
        if (!OperatingSystem.IsWindows()) return;

        using var process = ChildProcesses.Start(new System.Diagnostics.ProcessStartInfo("ping.exe", "-n 5 127.0.0.1")
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true
        });
        try
        {
            ChildProcesses.EndsWithMdPipe(process).Should().BeTrue();
        }
        finally
        {
            process.Kill();
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public async Task WithoutKnowingTheInstalledVersion_NoOptionPackagesAreDownloaded(string? version)
    {
        Touch(@"python\python.exe");

        var act = () => Sut().InstallFeaturesAsync(["web"], version!);

        (await act.Should().ThrowAsync<PythonEnvironmentException>()).Which.Message.Should().Contain("Reinstall");
    }

    // --- what gets installed ------------------------------------------------------------------

    [Fact]
    public void ThePrivateInstall_LeavesOutEverythingThatTalksToAnOnlineService()
    {
        var base_ = PythonEnvironmentManager.LoadPackages().Base.Should().ContainSingle().Subject;

        base_.Should().StartWith("markitdown[").And.Contain("pdf").And.Contain("docx");
        foreach (var online in new[] { "all", "audio", "az-", "youtube" })
            base_.Should().NotContain(online);
    }

    [Theory]
    [InlineData(true, ImageReader.None)]
    [InlineData(false, ImageReader.Ollama)]
    [InlineData(false, ImageReader.OpenAi)]
    [InlineData(false, ImageReader.Azure)]
    public void EveryConnectedFeature_SaysWhatToCheckAndWhatToInstall(bool web, ImageReader images)
    {
        var packages = PythonEnvironmentManager.LoadPackages();

        foreach (var feature in new WorkerOptions { Web = web, Images = images }.RequiredFeatures)
        {
            packages.Feature(feature).Check.Should().NotBeEmpty();
            packages.Feature(feature).Install.Should().NotBeEmpty();
        }
    }

    /// <summary>Nothing here reaches the network; asking for a client would be a bug in the test.</summary>
    private sealed class NoHttp : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) =>
            throw new InvalidOperationException("These tests should not be downloading anything.");
    }
}
