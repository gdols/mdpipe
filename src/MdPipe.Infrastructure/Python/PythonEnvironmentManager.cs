using System.Diagnostics;
using System.IO.Compression;
using System.Reflection;
using System.Text.Json;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using MdPipe.Core.Exceptions;
using MdPipe.Core.Interfaces;
using MdPipe.Core.Models;
using Microsoft.Extensions.Logging;

namespace MdPipe.Infrastructure.Python;

public sealed class PythonEnvironmentManager : IPythonEnvironmentManager, IConversionWorkerSource
{
    /// <summary>
    /// The Python MdPipe downloads when the machine has none it can use. It has to be a release that
    /// python.org still publishes an embeddable package for, which rules out lines that are
    /// security-only (3.12 stopped at 3.12.10). An embedded Python left over from an older build is
    /// rebuilt on this version, so its security fixes arrive with MdPipe updates.
    /// </summary>
    internal const string EmbeddedPythonVersion = "3.14.9";

    /// <summary>
    /// The Python versions MarkItDown can actually be installed on: 3.10 up to but not including
    /// 3.15. The floor is MarkItDown's own; the ceiling belongs to its dependencies, which is the
    /// less obvious half. markitdown[all] 0.1.7 pinned youtube-transcript-api~=1.0.0, which stops
    /// at 3.13, so 3.14 was out until 0.1.8 moved it to ~=1.2.3. Check it again whenever the
    /// pinned MarkItDown changes, the same as EmbeddedPythonVersion.
    /// </summary>
    private static readonly (int Major, int Minor) OldestUsablePython = (3, 10);
    private static readonly (int Major, int Minor) FirstUnusablePython = (3, 15);

    private static string VersionIsInRange =>
        $"({OldestUsablePython.Major},{OldestUsablePython.Minor}) <= sys.version_info[:2] < " +
        $"({FirstUnusablePython.Major},{FirstUnusablePython.Minor})";

    private static readonly string DefaultRoot = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "mdpipe");

    private readonly ILogger<PythonEnvironmentManager> logger;
    private readonly IHttpClientFactory httpClientFactory;

    /// <param name="root">The folder MdPipe keeps its environment in. Overridable so tests work
    /// against a throwaway directory instead of the real one under AppData.</param>
    /// <param name="packFolder">Where to look for an engine pack, the folder MdPipe.exe is in unless
    /// a test says otherwise.</param>
    public PythonEnvironmentManager(
        ILogger<PythonEnvironmentManager> logger,
        IHttpClientFactory httpClientFactory,
        string? root = null,
        string? packFolder = null)
    {
        this.logger = logger;
        this.httpClientFactory = httpClientFactory;
        Root = root ?? DefaultRoot;
        PackFolder = packFolder ?? AppContext.BaseDirectory;
    }

    private string Root { get; }
    private string PackFolder { get; }

    /// <summary>
    /// The name of the zip that sets up the engine with no internet: Python with MarkItDown already
    /// installed, built by the release workflow and published next to MdPipe.exe.
    /// </summary>
    public static string PackFileName(string markItDownVersion) => $"MdPipe-engine-{markItDownVersion}.zip";

    private static readonly Lazy<PackageList> Packages = new(LoadPackages);

    private string VenvRoot => Path.Combine(Root, "venv");
    private string EmbedRoot => Path.Combine(Root, "python");

    private string VenvPython => RuntimeInformation.IsOSPlatform(OSPlatform.Windows)
        ? Path.Combine(VenvRoot, "Scripts", "python.exe")
        : Path.Combine(VenvRoot, "bin", "python");

    private string EmbedPython => Path.Combine(EmbedRoot, "python.exe");

    /// <summary>
    /// The venv built on a system Python when there is one, otherwise the Python MdPipe downloaded
    /// for itself.
    /// </summary>
    private string? ReadyPython =>
        File.Exists(VenvPython) ? VenvPython :
        File.Exists(EmbedPython) ? EmbedPython : null;

    /// <summary>
    /// Where to look for a system Python. On Windows the py launcher is asked for each usable version
    /// by name, newest first: a bare "py -3" picks the newest installed, so somebody with 3.14 and
    /// 3.12 side by side would get the one that can't be used and download a Python they already
    /// have. The launcher is also never the Store stub, unlike a bare python on PATH.
    /// </summary>
    internal static IEnumerable<(string Exe, string ArgPrefix)> LauncherCandidates =>
        RuntimeInformation.IsOSPlatform(OSPlatform.Windows)
            ? [.. UsableMinorsNewestFirst.Select(minor => ("py", $"-{OldestUsablePython.Major}.{minor} ")),
               ("python", ""), ("python3", "")]
            : [("python3", ""), ("python", "")];

    private static IEnumerable<int> UsableMinorsNewestFirst =>
        Enumerable.Range(OldestUsablePython.Minor, FirstUnusablePython.Minor - OldestUsablePython.Minor).Reverse();

    public async Task<PythonEnvironmentInfo> GetEnvironmentInfoAsync(CancellationToken cancellationToken = default)
    {
        var python = ReadyPython;
        if (python is null)
            return new PythonEnvironmentInfo { IsReady = false, MissingReason = "Python environment not set up yet. Run 'mdpipe setup'." };

        if (!await IsHealthyAsync(python, cancellationToken))
            return new PythonEnvironmentInfo
            {
                IsReady = false,
                PythonExecutable = python,
                MissingReason = "The Python environment isn't usable (too old or incomplete); it will be rebuilt."
            };

        var version = await GetInstalledVersionAsync(python, cancellationToken);
        if (version is null)
            return new PythonEnvironmentInfo { IsReady = false, PythonExecutable = python, MissingReason = "MarkItDown is not installed in the environment." };

        return new PythonEnvironmentInfo
        {
            IsReady = true,
            PythonExecutable = python,
            InstalledMarkItDownVersion = version
        };
    }

    public async Task SetupAsync(string markItDownVersion, bool forceReinstall = false, IProgress<string>? progress = null, CancellationToken cancellationToken = default)
    {
        // Anything remembered about an interpreter stops being true once it is deleted or replaced.
        lock (_healthChecked) _healthChecked.Clear();
        ClearLeftovers();

        if (forceReinstall)
        {
            SetAside(VenvRoot);
            SetAside(EmbedRoot);
        }
        else
        {
            if (File.Exists(VenvPython) && !await IsHealthyAsync(VenvPython, cancellationToken)) SetAside(VenvRoot);
            if (File.Exists(EmbedPython) && !await IsHealthyAsync(EmbedPython, cancellationToken)) SetAside(EmbedRoot);
        }

        if (await TryInstallFromPackAsync(markItDownVersion, progress, cancellationToken))
        {
            EnsureWorkerScript();
            logger.LogInformation("Setup complete, from the engine pack");
            return;
        }

        try
        {
            await SetupOnlineAsync(markItDownVersion, progress, cancellationToken);
        }
        catch (PythonEnvironmentException ex) when (!LooksLikeAVersionClash(ex.Message))
        {
            // The one thing that helps on a computer with no internet, said where it is needed.
            throw new PythonEnvironmentException(
                ex.Message + "\n\n" +
                $"No internet on this computer? Download {PackFileName(markItDownVersion)} from the MdPipe " +
                "release page on another one and put it next to MdPipe.exe. MdPipe sets itself up from it.", ex);
        }

        EnsureWorkerScript();
        logger.LogInformation("Setup complete");
    }

    private async Task SetupOnlineAsync(string markItDownVersion, IProgress<string>? progress, CancellationToken cancellationToken)
    {
        var target = await EnsureInterpreterAsync(progress, cancellationToken);

        try
        {
            await InstallMarkItDownAsync(target, markItDownVersion, progress, cancellationToken);
        }
        catch (PythonEnvironmentException) when (target == VenvPython)
        {
            // The interpreter ran, so this is not a broken Python, it is one MarkItDown will not
            // install on. The version check above catches the case we know about; this catches the
            // next one, which by definition we do not.
            logger.LogWarning(
                "MarkItDown would not install on the system Python. Falling back to the bundled one.");
            progress?.Report("That Python did not work out. Trying with the one MdPipe brings...");

            // A venv is picked before the embedded Python, so a half-deleted one would win again.
            SetAside(VenvRoot);
            await BootstrapEmbeddedPythonAsync(progress, cancellationToken);

            if (!File.Exists(EmbedPython))
                throw new PythonEnvironmentException("Failed to set up the embedded Python environment.");

            await InstallMarkItDownAsync(EmbedPython, markItDownVersion, progress, cancellationToken);
        }
    }

    /// <summary>
    /// Sets up from the engine pack when there is one for this version next to MdPipe.exe: no
    /// download at all. The pack is what the release workflow installed and tested, so it is
    /// checked for that version of MarkItDown and otherwise taken as it is.
    /// </summary>
    internal async Task<bool> TryInstallFromPackAsync(
        string markItDownVersion, IProgress<string>? progress, CancellationToken cancellationToken)
    {
        var pack = Path.Combine(PackFolder, PackFileName(markItDownVersion));
        if (!File.Exists(pack)) return false;

        logger.LogInformation("Setting up from the engine pack {Pack}", pack);
        progress?.Report("Setting up MarkItDown from the engine pack next to MdPipe.exe, no download needed...");
        await CheckPackAgainstItsChecksumAsync(pack, cancellationToken);

        var unpacked = Path.Combine(Root, "python.new");
        TryDeleteDir(unpacked);
        Directory.CreateDirectory(Root);

        await Task.Run(() => ZipFile.ExtractToDirectory(pack, unpacked, overwriteFiles: true), cancellationToken);

        var dist = Path.Combine(unpacked, "Lib", "site-packages", $"markitdown-{markItDownVersion}.dist-info");
        if (!File.Exists(Path.Combine(unpacked, "python.exe")) || !Directory.Exists(dist))
        {
            TryDeleteDir(unpacked);
            throw new PythonEnvironmentException(
                $"{PackFileName(markItDownVersion)} next to MdPipe.exe doesn't contain MarkItDown {markItDownVersion}. " +
                "Download it again from the release page, or remove it to set up over the internet.");
        }

        // The pack replaces whatever was there, a venv on a system Python included, which would
        // otherwise be picked first.
        try
        {
            SetAside(VenvRoot);
            SetAside(EmbedRoot);
        }
        catch
        {
            TryDeleteDir(unpacked);
            throw;
        }
        Directory.Move(unpacked, EmbedRoot);
        lock (_healthChecked) _healthChecked.Clear();
        return true;
    }

    /// <summary>
    /// The release publishes a .sha256 next to the pack. If it was downloaded too, the pack has to
    /// match it, the same check the updater makes for MdPipe.exe, so a pack cut short or changed on
    /// the way is turned down instead of installed.
    /// </summary>
    private static async Task CheckPackAgainstItsChecksumAsync(string pack, CancellationToken cancellationToken)
    {
        var sumFile = pack + ".sha256";
        if (!File.Exists(sumFile)) return;

        var expected = (await File.ReadAllTextAsync(sumFile, cancellationToken))
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "";
        string actual;
        await using (var stream = File.OpenRead(pack))
            actual = Convert.ToHexString(await SHA256.HashDataAsync(stream, cancellationToken));

        if (!actual.Equals(expected, StringComparison.OrdinalIgnoreCase))
            throw new PythonEnvironmentException(
                $"{Path.GetFileName(pack)} next to MdPipe.exe doesn't match {Path.GetFileName(sumFile)}, so it was " +
                "probably cut short or changed on the way. Download both again from the release page, or remove " +
                "them to set up over the internet.");
    }

    /// <summary>The groups from packages.json not installed yet, out of the ones asked for.</summary>
    public async Task<IReadOnlyList<string>> MissingFeaturesAsync(
        IReadOnlyCollection<string> features, CancellationToken cancellationToken = default)
    {
        var python = ReadyPython;
        if (python is null || features.Count == 0) return [.. features];

        var modules = features.SelectMany(f => Packages.Value.Feature(f).Check).Distinct().ToList();
        string output;
        try
        {
            output = await RunProcessAsync(
                python,
                "-c \"import importlib.util as u, sys; print(','.join(m for m in sys.argv[1:] if u.find_spec(m) is None))\" " +
                string.Join(' ', modules),
                cancellationToken, captureOutput: true);
        }
        catch (PythonEnvironmentException)
        {
            return [.. features];
        }

        var absent = output.Trim().Split(',', StringSplitOptions.RemoveEmptyEntries).ToHashSet();
        return [.. features.Where(f => Packages.Value.Feature(f).Check.Any(absent.Contains))];
    }

    /// <summary>
    /// Downloads what the given features need, on top of the private install. Only ever called when
    /// the user turns one of them on.
    /// </summary>
    public async Task InstallFeaturesAsync(
        IReadOnlyCollection<string> features, string markItDownVersion, IProgress<string>? progress = null,
        CancellationToken cancellationToken = default)
    {
        // Without it pip would get "markitdown[...]==", fail with an error nobody can read, or worse,
        // with the pin dropped, move MarkItDown to a version this MdPipe was never tested with.
        if (string.IsNullOrWhiteSpace(markItDownVersion))
            throw new PythonEnvironmentException(
                "MdPipe couldn't tell which MarkItDown is installed, so it didn't download what the options need. " +
                "Reinstall fixes it.");

        var python = ReadyPython ?? throw new PythonEnvironmentException("The engine isn't set up yet.");
        var specs = features.SelectMany(f => Packages.Value.Feature(f).Install)
            .Select(s => s.Replace("{markitdown}", markItDownVersion)).Distinct().ToList();
        if (specs.Count == 0) return;

        logger.LogInformation("Installing {Features}: {Specs}", string.Join(", ", features), string.Join(" ", specs));
        progress?.Report("Downloading what the options you turned on need...");
        await RunProcessAsync(
            python,
            "-m pip install " + string.Join(' ', specs.Select(s => $"\"{s}\"")) + " --disable-pip-version-check",
            cancellationToken);
    }

    internal sealed record FeaturePackages(IReadOnlyList<string> Check, IReadOnlyList<string> Install);

    internal sealed record PackageList(IReadOnlyList<string> Base, IReadOnlyDictionary<string, FeaturePackages> Features)
    {
        public FeaturePackages Feature(string name) =>
            Features.TryGetValue(name, out var feature) ? feature
                : throw new PythonEnvironmentException($"packages.json has no feature called '{name}'.");
    }

    internal static PackageList LoadPackages()
    {
        using var stream = typeof(PythonEnvironmentManager).Assembly.GetManifestResourceStream(PackagesResourceName)
            ?? throw new PythonEnvironmentException($"Embedded resource '{PackagesResourceName}' is missing from the build.");
        return JsonSerializer.Deserialize<PackageList>(stream, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
            ?? throw new PythonEnvironmentException("packages.json is empty.");
    }

    private const string PackagesResourceName = "MdPipe.Infrastructure.Resources.packages.json";

    private async Task InstallMarkItDownAsync(
        string python, string version, IProgress<string>? progress, CancellationToken cancellationToken)
    {
        // Only the formats that convert on this computer. The parts of MarkItDown that talk to online
        // services come later, if the user turns them on in Options.
        var specs = Packages.Value.Base.Select(s => s.Replace("{markitdown}", version)).ToList();
        logger.LogInformation("Installing {Specs} into {Exe}", string.Join(" ", specs), python);
        progress?.Report($"Downloading MarkItDown {version} and its converters (the biggest part)...");

        try
        {
            // pip's output is kept so proxy, firewall and SSL failures reach the user.
            await RunProcessAsync(
                python, "-m pip install " + string.Join(' ', specs.Select(s => $"\"{s}\"")) + " --disable-pip-version-check",
                cancellationToken);
        }
        catch (PythonEnvironmentException ex) when (LooksLikeAVersionClash(ex.Message))
        {
            // Telling somebody to check their firewall when the problem is their Python sends them
            // looking in entirely the wrong place.
            throw new PythonEnvironmentException(
                $"MarkItDown {version} cannot be installed on this Python. Its own dependencies do not " +
                "support that version yet. This is not a problem with your network or your computer.\n\n" +
                ex.Message, ex);
        }
    }

    /// <summary>
    /// Whether pip gave up because nothing satisfied the requirements, rather than because it could
    /// not reach anything. The two look identical in a dialog box and lead somewhere completely
    /// different, and the reflex is to blame the network.
    /// </summary>
    internal static bool LooksLikeAVersionClash(string pipOutput) =>
        pipOutput.Contains("require a different python version", StringComparison.OrdinalIgnoreCase) ||
        pipOutput.Contains("No matching distribution found", StringComparison.OrdinalIgnoreCase) ||
        pipOutput.Contains("Could not find a version that satisfies", StringComparison.OrdinalIgnoreCase);

    public async Task<string?> GetInstalledVersionAsync(CancellationToken cancellationToken = default)
    {
        var python = ReadyPython;
        return python is null ? null : await GetInstalledVersionAsync(python, cancellationToken);
    }

    /// <inheritdoc />
    public string? PythonExecutable => ReadyPython;

    private const string WorkerResourceName = "MdPipe.Infrastructure.Resources.worker.py";
    private string WorkerScript => Path.Combine(Root, "worker.py");

    /// <summary>
    /// Drops the bundled worker next to the environment, rewriting it whenever it is missing or
    /// stale so an updated MdPipe never talks to an old script.
    /// </summary>
    /// <inheritdoc />
    public string EnsureWorkerScript()
    {
        var expected = ReadEmbeddedWorker();

        if (!File.Exists(WorkerScript) || File.ReadAllText(WorkerScript) != expected)
        {
            Directory.CreateDirectory(Root);
            File.WriteAllText(WorkerScript, expected);
            logger.LogInformation("Wrote the conversion worker to {Path}", WorkerScript);
        }

        return WorkerScript;
    }

    private string FormatCatalogPath => Path.Combine(Root, "formats.json");

    /// <summary>
    /// Asks MarkItDown what it can read and stores the answer, so MdPipe reports the truth about this
    /// machine instead of a list somebody typed out once. Skipped when the answer on disk already
    /// belongs to the installed version, since asking costs a Python start-up.
    /// </summary>
    public async Task EnsureFormatCatalogAsync(
        string? installedVersion = null, CancellationToken cancellationToken = default)
    {
        var pythonExe = ReadyPython;
        if (pythonExe is null) return;

        try
        {
            var installed = installedVersion ?? await GetInstalledVersionAsync(pythonExe, cancellationToken);
            if (installed is not null && File.Exists(FormatCatalogPath) &&
                (await File.ReadAllTextAsync(FormatCatalogPath, cancellationToken)).Contains($"\"{installed}\""))
                return;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Fall through and just rewrite it.
        }

        try
        {
            var json = await RunProcessAsync(
                pythonExe, $"\"{EnsureWorkerScript()}\" --formats", cancellationToken, captureOutput: true);

            var line = json.Split('\n').FirstOrDefault(l => l.TrimStart().StartsWith('{'))?.Trim();
            if (string.IsNullOrWhiteSpace(line))
            {
                logger.LogWarning("The engine did not report its formats; the list already recorded stays in use.");
                return;
            }

            // No formats means broken discovery, not an engine that reads nothing. Writing that
            // would replace a good catalogue with an empty one. Keeping what is there is safer.
            if (!DescribesFormats(line, out var complaint))
            {
                logger.LogWarning(
                    "The engine could not say what it reads, so the list already recorded stays in use. {Reason}",
                    complaint);
                return;
            }

            Directory.CreateDirectory(Root);
            await File.WriteAllTextAsync(FormatCatalogPath, line, cancellationToken);
            logger.LogInformation("Recorded the engine's supported formats at {Path}", FormatCatalogPath);
        }
        catch (Exception ex) when (ex is PythonEnvironmentException or IOException or UnauthorizedAccessException)
        {
            // A cosmetic loss, not a reason to fail a setup that worked.
            logger.LogWarning(ex, "Could not record the engine's supported formats; the bundled list stays in use.");
        }
    }

    private static string ReadEmbeddedWorker()
    {
        using var stream = typeof(PythonEnvironmentManager).Assembly.GetManifestResourceStream(WorkerResourceName)
            ?? throw new PythonEnvironmentException($"Embedded resource '{WorkerResourceName}' is missing from the build.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    private async Task<string> EnsureInterpreterAsync(IProgress<string>? progress, CancellationToken cancellationToken)
    {
        if (ReadyPython is { } existing) return existing;

        progress?.Report("Preparing the Python environment...");
        var systemPython = await FindSystemPythonAsync(cancellationToken);
        if (systemPython is not null)
        {
            logger.LogInformation("Creating virtual environment at {VenvRoot} using {Python}", VenvRoot, systemPython);
            Directory.CreateDirectory(Root);
            try
            {
                await RunProcessAsync(systemPython, $"-m venv \"{VenvRoot}\"", cancellationToken);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Creating a venv from the system Python failed; falling back to an embedded Python.");
            }

            if (File.Exists(VenvPython)) return VenvPython;

            // Store Python can report a successful venv without putting the interpreter on disk.
            logger.LogWarning("The system Python did not produce a usable venv; using an embedded Python instead.");
            TryDeleteDir(VenvRoot);
        }

        await BootstrapEmbeddedPythonAsync(progress, cancellationToken);

        if (!File.Exists(EmbedPython))
            throw new PythonEnvironmentException("Failed to set up the embedded Python environment.");

        return EmbedPython;
    }

    private async Task BootstrapEmbeddedPythonAsync(IProgress<string>? progress, CancellationToken cancellationToken)
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            throw new PythonNotFoundException("No usable Python was found. Please install Python 3.10 or later.");

        logger.LogInformation("Setting up a private embedded Python at {Root}", EmbedRoot);

        // Built next door and moved in only once it works, so a setup cut short at any point
        // leaves either the old engine or none, never a python.exe without the files it needs.
        var staging = Path.Combine(Root, "python.new");
        TryDeleteDir(staging);
        Directory.CreateDirectory(staging);
        var stagedPython = Path.Combine(staging, "python.exe");

        var arch = RuntimeInformation.ProcessArchitecture == Architecture.Arm64 ? "arm64" : "amd64";
        var zipUrl = $"https://www.python.org/ftp/python/{EmbeddedPythonVersion}/python-{EmbeddedPythonVersion}-embed-{arch}.zip";

        using var http = httpClientFactory.CreateClient();
        http.Timeout = TimeSpan.FromMinutes(5);

        var zipPath = Path.Combine(staging, "python-embed.zip");
        await DownloadFileAsync(http, zipUrl, zipPath, $"Downloading Python {EmbeddedPythonVersion}", progress, cancellationToken);
        ZipFile.ExtractToDirectory(zipPath, staging, overwriteFiles: true);
        File.Delete(zipPath);

        if (!File.Exists(stagedPython))
            throw new PythonEnvironmentException("The downloaded embedded Python package did not contain python.exe.");

        EnableEmbeddedSitePackages(staging);

        progress?.Report("Setting up pip...");
        var getPip = Path.Combine(staging, "get-pip.py");
        await DownloadFileAsync(http, "https://bootstrap.pypa.io/get-pip.py", getPip, "Downloading pip", progress, cancellationToken);
        await RunProcessAsync(stagedPython, $"\"{getPip}\" --no-warn-script-location", cancellationToken);
        File.Delete(getPip);

        SetAside(EmbedRoot);
        Directory.Move(staging, EmbedRoot);
        lock (_healthChecked) _healthChecked.Clear();

        logger.LogInformation("Embedded Python ready at {Exe}", EmbedPython);
    }

    private static async Task DownloadFileAsync(
        HttpClient http, string url, string destPath, string label, IProgress<string>? progress, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            response.EnsureSuccessStatusCode();

            var totalBytes = response.Content.Headers.ContentLength;
            var sizeText = totalBytes is > 0 ? $" ({totalBytes.Value / (1024 * 1024)} MB)" : "";
            progress?.Report($"{label}{sizeText}...");

            await using var source = await response.Content.ReadAsStreamAsync(cancellationToken);
            await using var fileStream = File.Create(destPath);

            var buffer = new byte[81920];
            long received = 0;
            var lastReported = -1;
            int read;
            while ((read = await source.ReadAsync(buffer, cancellationToken)) > 0)
            {
                await fileStream.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                received += read;
                if (totalBytes is > 0)
                {
                    var pct = (int)(received * 100 / totalBytes.Value);
                    if (pct >= lastReported + 5)
                    {
                        lastReported = pct;
                        progress?.Report($"{label}... {pct}%");
                    }
                }
            }
        }
        catch (Exception ex) when (
            ex is HttpRequestException or IOException ||
            (ex is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            throw new PythonEnvironmentException(
                $"Couldn't download from {new Uri(url).Host}. A proxy, firewall, VPN or antivirus may be blocking it. " +
                $"Details: {ex.Message}", ex);
        }
    }

    // pip does not inherit Windows proxy settings, so child processes receive the detected proxy explicitly.
    internal static readonly (string? Http, string? Https) SystemProxy = DetectSystemProxy();

    private static (string?, string?) DetectSystemProxy()
    {
        try
        {
            var proxy = HttpClient.DefaultProxy;
            string? ProxyFor(string url)
            {
                var uri = new Uri(url);
                return proxy is null || proxy.IsBypassed(uri) ? null : proxy.GetProxy(uri)?.AbsoluteUri;
            }
            return (ProxyFor("http://pypi.org"), ProxyFor("https://pypi.org"));
        }
        catch
        {
            return (null, null);
        }
    }

    internal void EnableEmbeddedSitePackages() => EnableEmbeddedSitePackages(EmbedRoot);

    private void EnableEmbeddedSitePackages(string pythonFolder)
    {
        var pth = Directory.GetFiles(pythonFolder, "python*._pth").FirstOrDefault();
        if (pth is null)
        {
            logger.LogWarning("No ._pth file found in the embedded Python; site-packages may be disabled.");
            return;
        }

        var lines = File.ReadAllLines(pth).ToList();

        for (var i = 0; i < lines.Count; i++)
            if (lines[i].Trim().TrimStart('#').Trim() == "import site")
                lines[i] = "import site";

        const string sitePackages = "Lib\\site-packages";
        if (!lines.Any(l => l.Trim().Equals(sitePackages, StringComparison.OrdinalIgnoreCase)))
            lines.Add(sitePackages);
        if (!lines.Any(l => l.Trim() == "import site"))
            lines.Add("import site");

        File.WriteAllLines(pth, lines);
    }

    /// <summary>
    /// Whether the worker's reply is a usable catalogue. Discovery reaches into MarkItDown's private
    /// converter list, which can stop working in any release without anything else breaking, so the
    /// worker says so outright and this is where it is believed rather than written to disk.
    /// </summary>
    internal static bool DescribesFormats(string json, out string complaint)
    {
        complaint = string.Empty;

        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;

            if (root.TryGetProperty("error", out var error))
            {
                complaint = error.GetString() ?? "The engine reported an error without saying what.";
                return false;
            }

            if (!root.TryGetProperty("extensions", out var extensions) ||
                extensions.ValueKind != JsonValueKind.Array ||
                extensions.GetArrayLength() == 0)
            {
                complaint = "The reply contained no formats at all.";
                return false;
            }

            return true;
        }
        catch (JsonException ex)
        {
            complaint = $"The reply could not be read: {ex.Message}";
            return false;
        }
    }

    /// <summary>
    /// importlib.metadata rather than "pip show", which imports the whole of pip: 119 ms against
    /// 438 ms measured here. A missing package exits non-zero, which the catch turns into null.
    /// </summary>
    private async Task<string?> GetInstalledVersionAsync(string python, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(QuickCheckTimeout);
        try
        {
            var output = await RunProcessAsync(
                python,
                "-c \"import importlib.metadata as m; print(m.version('markitdown'))\"",
                timeout.Token, captureOutput: true);

            var version = output.Trim();
            return string.IsNullOrEmpty(version) ? null : version;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            return null;
        }
    }

    private async Task<string?> FindSystemPythonAsync(CancellationToken cancellationToken)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cts.CancelAfter(TimeSpan.FromSeconds(20));

        foreach (var (exe, argPrefix) in LauncherCandidates)
        {
            try
            {
                var output = await RunProcessAsync(
                    exe,
                    argPrefix + $"-c \"import sys,os,sysconfig; print(sys.executable if ({VersionIsInRange} and os.path.isfile(os.path.join(sysconfig.get_paths()['stdlib'],'os.py'))) else '')\"",
                    cts.Token, captureOutput: true);

                var path = output.Trim();
                if (!string.IsNullOrEmpty(path) && File.Exists(path))
                {
                    logger.LogInformation("Resolved system Python: {Path} (via '{Exe}')", path, exe);
                    return path;
                }

                logger.LogWarning(
                "Ignoring '{Exe}': its Python is outside {Oldest}.x to {Newest}.x, or has no usable standard library.",
                exe, $"{OldestUsablePython.Major}.{OldestUsablePython.Minor}",
                $"{FirstUnusablePython.Major}.{FirstUnusablePython.Minor - 1}");
            }
            catch { }
        }

        return null;
    }

    /// <summary>
    /// Health checks already done, remembered for the life of the process. A Python that was fine a
    /// second ago is still fine, and asking again costs another interpreter start.
    /// </summary>
    private readonly Dictionary<string, bool> _healthChecked = new(StringComparer.OrdinalIgnoreCase);

    private async Task<bool> IsHealthyAsync(string pythonExe, CancellationToken cancellationToken)
    {
        lock (_healthChecked)
            if (_healthChecked.TryGetValue(pythonExe, out var remembered)) return remembered;

        var healthy = await CheckHealthAsync(pythonExe, cancellationToken);

        lock (_healthChecked)
            _healthChecked[pythonExe] = healthy;

        return healthy;
    }

    /// <summary>
    /// How long a quick question to an interpreter may take. It answers in well under a second, so
    /// anything near this means it is stuck, and stuck counts as broken: it gets rebuilt instead of
    /// leaving MdPipe on "Checking the conversion engine" for good.
    /// </summary>
    internal static TimeSpan QuickCheckTimeout { get; set; } = TimeSpan.FromSeconds(60);

    private async Task<bool> CheckHealthAsync(string pythonExe, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(QuickCheckTimeout);
        try
        {
            var output = await RunProcessAsync(
                pythonExe,
                $"-c \"import os,sys,sysconfig,platform; z=os.path.join(os.path.dirname(sys.executable),f'python{{sys.version_info.major}}{{sys.version_info.minor}}.zip'); ok = {VersionIsInRange} and (os.path.isfile(os.path.join(sysconfig.get_paths()['stdlib'],'os.py')) or os.path.isfile(z)); print(('OK ' if ok else 'NO ') + platform.python_version())\"",
                timeout.Token, captureOutput: true);

            var embedded = string.Equals(Path.GetFullPath(pythonExe), Path.GetFullPath(EmbedPython), StringComparison.OrdinalIgnoreCase);
            var healthy = ReadHealth(output, embedded);
            if (!healthy && embedded)
                logger.LogInformation("The embedded Python reports '{Output}', this build brings {Version}. It will be rebuilt.",
                    output.Trim(), EmbeddedPythonVersion);
            return healthy;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;   // the user cancelled: that says nothing about the interpreter, so nothing is remembered
        }
        catch (Exception ex)
        {
            logger.LogWarning("{Python} didn't pass the health check, so it will be rebuilt: {Reason}",
                pythonExe, ex is OperationCanceledException ? $"no answer in {QuickCheckTimeout.TotalSeconds:0} s" : ex.Message);
            return false;
        }
    }

    /// <summary>
    /// Reads the health check's answer. The embedded Python also has to be the version this build
    /// brings: it is MdPipe's own, and an old one would keep its old security holes forever.
    /// </summary>
    internal static bool ReadHealth(string output, bool isEmbedded)
    {
        var parts = output.Trim().Split(' ', 2);
        if (parts[0] != "OK") return false;
        return !isEmbedded || (parts.Length == 2 && parts[1] == EmbeddedPythonVersion);
    }

    /// <summary>
    /// Moves an engine folder out of the way in one step, so it is either still whole where it was
    /// or gone from there. Deleting it in place could stop halfway on a file in use and leave
    /// python.exe without the DLL it loads, which is how a setup cut short used to break MdPipe for
    /// good. What was moved is deleted after, as far as it can be; the rest goes on a later setup.
    /// </summary>
    internal void SetAside(string dir)
    {
        if (!Directory.Exists(dir)) return;

        var aside = $"{dir}.old-{Guid.NewGuid():N}";
        try
        {
            Directory.Move(dir, aside);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new PythonEnvironmentException(
                $"MdPipe couldn't replace its conversion engine in {dir} because something is using it. " +
                "Close any other MdPipe window and try again.", ex);
        }
        TryDeleteDir(aside);
    }

    /// <summary>What an earlier setup left behind: an engine it set aside and couldn't delete, or
    /// one it was still building when it was cut short.</summary>
    private void ClearLeftovers()
    {
        if (!Directory.Exists(Root)) return;
        foreach (var dir in Directory.EnumerateDirectories(Root))
        {
            var name = Path.GetFileName(dir);
            if (name == "python.new" || name.StartsWith("python.old-", StringComparison.Ordinal)
                || name.StartsWith("venv.old-", StringComparison.Ordinal))
                TryDeleteDir(dir);
        }
    }

    internal void TryDeleteDir(string dir)
    {
        try
        {
            if (!Directory.Exists(dir)) return;

            // The embeddable zip extracts some files read-only and Directory.Delete refuses those.
            // Clear the attribute first so a rebuild actually starts from scratch.
            foreach (var file in Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories))
                File.SetAttributes(file, FileAttributes.Normal);

            Directory.Delete(dir, recursive: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Should not abort setup, but must not be invisible either.
            logger.LogWarning(ex, "Couldn't fully delete {Dir}; continuing with what's there.", dir);
        }
    }

    private static async Task<string> RunProcessAsync(
        string executable, string arguments, CancellationToken cancellationToken, bool captureOutput = false)
    {
        var psi = new ProcessStartInfo(executable, arguments)
        {
            RedirectStandardOutput = captureOutput,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        // pip doesn't pick up the Windows proxy on its own; hand it over explicitly.
        if (SystemProxy.Http is { } httpProxy && !psi.Environment.ContainsKey("HTTP_PROXY"))
            psi.Environment["HTTP_PROXY"] = httpProxy;
        if (SystemProxy.Https is { } httpsProxy && !psi.Environment.ContainsKey("HTTPS_PROXY"))
            psi.Environment["HTTPS_PROXY"] = httpsProxy;

        using var process = ChildProcesses.Start(psi);

        var outputTask = captureOutput
            ? process.StandardOutput.ReadToEndAsync(cancellationToken)
            : Task.FromResult(string.Empty);

        var errorTask = process.StandardError.ReadToEndAsync(cancellationToken);

        try
        {
            await process.WaitForExitAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            // Cancelling only stops the waiting. pip would carry on downloading into the folder a
            // retry deletes and rebuilds, so a second run would race a process nobody can see.
            try { process.Kill(entireProcessTree: true); }
            catch (Exception ex) when (ex is InvalidOperationException or NotSupportedException) { }
            throw;
        }

        if (process.ExitCode != 0)
        {
            var err = await errorTask;
            throw new PythonEnvironmentException($"Process '{executable} {arguments}' failed (exit {process.ExitCode}): {err}");
        }

        return await outputTask;
    }
}
