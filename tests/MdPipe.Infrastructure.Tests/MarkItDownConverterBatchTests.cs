using FluentAssertions;
using MdPipe.Core.Interfaces;
using MdPipe.Core.Models;
using MdPipe.Infrastructure.MarkItDown;
using Microsoft.Extensions.Logging.Abstractions;

namespace MdPipe.Infrastructure.Tests;

/// <summary>
/// What the converter does when the worker on the other end of the pipe misbehaves: dies halfway,
/// goes quiet, answers with rubbish. The difference between a batch of forty documents finishing
/// and one stopping at number three.
/// </summary>
public sealed class MarkItDownConverterBatchTests : IDisposable
{
    private readonly string _dir = Path.Combine(
        Path.GetTempPath(), "mdpipe-converter-tests", Guid.NewGuid().ToString("N"));

    public MarkItDownConverterBatchTests()
    {
        Directory.CreateDirectory(_dir);
        _ = Python.Required;
    }

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch (Exception) { }
    }

    private string Document(string name)
    {
        var path = Path.Combine(_dir, name);
        File.WriteAllText(path, "pretend this is a document");
        return path;
    }

    private static MarkItDownConverter Converter(IConversionWorkerSource worker, TimeSpan? timeout = null) =>
        new(worker, NullLogger<MarkItDownConverter>.Instance, timeout);

    private static async Task<List<ConversionResult>> RunAsync(
        MarkItDownConverter converter, IReadOnlyList<ConversionRequest> requests, CancellationToken token = default)
    {
        var results = new List<ConversionResult>();
        await foreach (var result in converter.ConvertManyAsync(requests, token)) results.Add(result);
        return results;
    }

    [Fact]
    public async Task AWholeBatchGoesThroughOneWorker()
    {
        // The reason the worker exists at all. Importing MarkItDown costs about two seconds, so a
        // process per file would put that on every single document.
        using var worker = FakeWorker.WellBehaved(_dir);
        var requests = new[] { "a.pdf", "b.docx", "c.xlsx" }
            .Select(n => ConversionRequest.FromFile(Document(n), null)).ToList();

        var results = await RunAsync(Converter(worker), requests);

        results.Should().HaveCount(3).And.OnlyContain(r => r.Success);
        results.Select(r => r.MarkdownContent).Should().Equal("# a.pdf", "# b.docx", "# c.xlsx");
    }

    [Fact]
    public async Task WhenTheWorkerDiesMidBatch_TheFileInFlightFailsAndTheRestStillConvert()
    {
        // A converter crashing used to cost only its own file, because every file had its own
        // process. Sharing one process gave that away, and restarting is how it was bought back.
        using var worker = FakeWorker.DyingOn(_dir, "poison.pdf");
        var requests = new[] { "first.pdf", "poison.pdf", "third.pdf" }
            .Select(n => ConversionRequest.FromFile(Document(n), null)).ToList();

        var results = await RunAsync(Converter(worker), requests);

        results.Should().HaveCount(3);
        results[0].Success.Should().BeTrue();
        results[1].Success.Should().BeFalse("the worker went down with that file");
        results[2].Success.Should().BeTrue("a restarted worker handles the rest");
        results[2].MarkdownContent.Should().Be("# third.pdf");
    }

    [Fact]
    public async Task WhenTheWorkerDies_ItsComplaintReachesTheUser()
    {
        // Rather than a bare exit code. What the process printed on the way out is usually the only
        // clue there is.
        using var worker = FakeWorker.DyingOn(_dir, "poison.pdf");
        var requests = new[] { "poison.pdf" }.Select(n => ConversionRequest.FromFile(Document(n), null)).ToList();

        var results = await RunAsync(Converter(worker), requests);

        results[0].ErrorMessage.Should().Contain("segfault");
    }

    [Fact]
    public async Task AFileThatGoesQuiet_IsGivenUpOnAndTheRestStillConvert()
    {
        // Without a timeout a single pathological document hangs the batch forever, and in the CLI
        // there is no way out of that at all.
        using var worker = FakeWorker.HangingOn(_dir, "slow.pdf");
        var requests = new[] { "quick.pdf", "slow.pdf", "after.pdf" }
            .Select(n => ConversionRequest.FromFile(Document(n), null)).ToList();

        var results = await RunAsync(Converter(worker, TimeSpan.FromSeconds(3)), requests);

        results.Should().HaveCount(3);
        results[0].Success.Should().BeTrue();
        results[1].Success.Should().BeFalse();
        results[1].ErrorMessage.Should().Contain("Timed out");
        results[2].Success.Should().BeTrue("the stuck worker is replaced rather than waited on again");
    }

    private sealed class FixedOptions(WorkerOptions options) : IWorkerOptionsSource
    {
        public WorkerOptions Current => options;
    }

    [Fact]
    public async Task WithNoOptionsGiven_TheWorkerIsPrivate()
    {
        using var worker = FakeWorker.TellingItsOptions(_dir);

        var results = await RunAsync(Converter(worker), [ConversionRequest.FromFile(Document("a.pdf"), null)]);

        results[0].MarkdownContent.Should().StartWith("none|-|-|");
    }

    [Fact]
    public async Task WhatTheUserTurnedOn_ReachesTheWorker_AndAWebAddressIsNotLookedForOnDisk()
    {
        using var worker = FakeWorker.TellingItsOptions(_dir);
        var options = new FixedOptions(new WorkerOptions { Web = true, Images = ImageReader.Ollama, LlmUrl = "http://localhost:11434/v1" });
        var converter = new MarkItDownConverter(worker, NullLogger<MarkItDownConverter>.Instance, null, options);

        var results = await RunAsync(converter, [ConversionRequest.FromFile("https://es.wikipedia.org/wiki/Markdown", null)]);

        results[0].Success.Should().BeTrue();
        // "local" is what the files get, for Ollama here; the worker opens the web for the address itself.
        results[0].MarkdownContent.Should().Be("local|1|ollama|https://es.wikipedia.org/wiki/Markdown");
    }

    [Fact]
    public async Task WithAVisionModelReadingImages_TheTimeoutIsWider()
    {
        // A deck with fifty pictures keeps a vision model busy far longer than the five minutes a
        // plain conversion gets, and that is not the same as stuck.
        using var worker = FakeWorker.Slow(_dir, 3);
        var options = new FixedOptions(new WorkerOptions { Images = ImageReader.Ollama, LlmUrl = "http://localhost:11434/v1" });
        var converter = new MarkItDownConverter(worker, NullLogger<MarkItDownConverter>.Instance, TimeSpan.FromSeconds(1), options);

        var results = await RunAsync(converter, [ConversionRequest.FromFile(Document("deck.pptx"), null)]);

        results.Should().ContainSingle().Which.Success.Should().BeTrue();
    }

    [Fact]
    public async Task WithoutIt_TheUsualTimeoutStillApplies()
    {
        using var worker = FakeWorker.Slow(_dir, 3);

        var results = await RunAsync(Converter(worker, TimeSpan.FromSeconds(1)), [ConversionRequest.FromFile(Document("deck.pptx"), null)]);

        results.Should().ContainSingle().Which.ErrorMessage.Should().Contain("Timed out");
    }

    /// <summary>Keeps every report, in order. Progress&lt;T&gt; would post them to the thread pool.</summary>
    private sealed class Recorder : IProgress<ConversionProgress>
    {
        public List<ConversionProgress> Reports { get; } = [];
        public void Report(ConversionProgress value) { lock (Reports) Reports.Add(value); }
    }

    [Fact]
    public async Task ALongPdf_ReportsEachPieceAndStillGivesOneAnswer()
    {
        using var worker = FakeWorker.InPieces(_dir, pieces: 3, secondsEach: 0);
        var progress = new Recorder();
        var requests = new[]
        {
            ConversionRequest.FromFile(Document("book.pdf"), null, progress),
            ConversionRequest.FromFile(Document("next.pdf"), null)
        };

        var results = await RunAsync(Converter(worker), requests);

        results.Should().HaveCount(2).And.OnlyContain(r => r.Success);
        results.Select(r => r.MarkdownContent).Should().Equal("# book.pdf", "# next.pdf");
        progress.Reports.Should().Equal(
            new ConversionProgress(0, 300), new ConversionProgress(100, 300), new ConversionProgress(200, 300));
    }

    [Fact]
    public async Task ALongPdf_GetsTheTimeoutPerPieceNotForTheWholeFile()
    {
        // Four pieces of a second each is four seconds in all, past the timeout, and still fine:
        // the worker keeps saying it is alive. Before this, an 800-page book on a slow computer
        // simply failed at the five minute mark.
        using var worker = FakeWorker.InPieces(_dir, pieces: 4, secondsEach: 1);
        var requests = new[] { ConversionRequest.FromFile(Document("book.pdf"), null) };

        var results = await RunAsync(Converter(worker, TimeSpan.FromSeconds(2.5)), requests);

        results.Should().ContainSingle().Which.Success.Should().BeTrue();
    }

    [Fact]
    public async Task ALongPdfThatGoesQuiet_IsStillGivenUpOn()
    {
        using var worker = FakeWorker.QuietAfterOnePiece(_dir);
        var requests = new[] { "stuck.pdf", "after.pdf" }
            .Select(n => ConversionRequest.FromFile(Document(n), null)).ToList();

        var results = await RunAsync(Converter(worker, TimeSpan.FromSeconds(2)), requests);

        results.Should().HaveCount(2);
        results[0].ErrorMessage.Should().Contain("Timed out");
        results[1].Success.Should().BeTrue();
    }

    [Fact]
    public async Task AnUnreadableReply_FailsThatFileWithoutLosingTheBatch()
    {
        using var worker = FakeWorker.Babbling(_dir);
        var requests = new[] { "a.pdf", "b.pdf" }
            .Select(n => ConversionRequest.FromFile(Document(n), null)).ToList();

        var results = await RunAsync(Converter(worker), requests);

        results.Should().HaveCount(2).And.OnlyContain(r => !r.Success);
        results[0].ErrorMessage.Should().Contain("unreadable");
    }

    [Fact]
    public async Task AFileTheWorkerRejects_FailsWithTheReasonItGave()
    {
        using var worker = FakeWorker.Refusing(_dir, "File is not a zip file");
        var requests = new[] { "broken.xlsx", "next.pdf" }
            .Select(n => ConversionRequest.FromFile(Document(n), null)).ToList();

        var results = await RunAsync(Converter(worker), requests);

        results[0].Success.Should().BeFalse();
        results[0].ErrorMessage.Should().Contain("not a zip file");
        results[1].Success.Should().BeFalse("this worker refuses everything");
    }

    [Fact]
    public async Task TheMarkdownIsWrittenWhereItWasAskedFor()
    {
        using var worker = FakeWorker.Returning(_dir, "# Título con acentos");
        var output = Path.Combine(_dir, "out", "report.md");
        var requests = new[] { ConversionRequest.FromFile(Document("report.pdf"), output) };

        var results = await RunAsync(Converter(worker), requests);

        results[0].Success.Should().BeTrue();
        results[0].OutputPath.Should().Be(output);
        File.Exists(output).Should().BeTrue("the folder is created if it isn't there");
        (await File.ReadAllTextAsync(output)).Should().Be("# Título con acentos",
            "accents have to survive the pipe, which is why the worker forces UTF-8");
    }

    [Fact]
    public async Task APathWithAccentsInIt_ReachesTheWorkerIntact()
    {
        // Invisible until now because every test here used ASCII names. .NET wrote to the worker
        // in the console code page while the worker read UTF-8, so the path arrived as bytes Python
        // would not decode and the interpreter died in the stdin loop, where nothing catches it.
        // A user account called "Muñoz" was enough to make every conversion fail.
        var name = "informe anual ñ á é í ó ú ü.pdf";
        var path = Path.Combine(_dir, name);
        File.WriteAllText(path, "pretend this is a document");

        using var worker = FakeWorker.WellBehaved(_dir);   // echoes back the name it was handed

        var results = await RunAsync(Converter(worker), [ConversionRequest.FromFile(path, null)]);

        results[0].Success.Should().BeTrue();
        results[0].MarkdownContent.Should().Be("# " + name, "the worker has to see the name we sent");
    }

    [Fact]
    public async Task AnAccentedFolderIsAlsoFineOnTheWayOut()
    {
        // The output path never crosses the pipe, but worth pinning all the same.
        using var worker = FakeWorker.Returning(_dir, "# hecho");
        var output = Path.Combine(_dir, "Año 2026", "Nómina señor Muñoz.md");

        var results = await RunAsync(
            Converter(worker), [ConversionRequest.FromFile(Document("a.pdf"), output)]);

        results[0].Success.Should().BeTrue();
        File.Exists(output).Should().BeTrue();
        (await File.ReadAllTextAsync(output)).Should().Be("# hecho");
    }

    [Theory]
    [InlineData("")]
    [InlineData("  \n\n ")]
    public async Task AnEmptyResult_IsNotAConversion(string markdown)
        => await EmptyResultCheck(markdown);

    [Fact]
    public async Task AMessageTheWorkerWroteForTheUser_IsShownAsItIs()
    {
        // The audio refusal came out as "MarkItDown could not convert the file: MdPipe doesn't...".
        using var worker = FakeWorker.Refusing(_dir, "MdPipe doesn't transcribe audio.", final: true);

        var results = await RunAsync(Converter(worker), [ConversionRequest.FromFile(Document("voice.wav"), null)]);

        results[0].ErrorMessage.Should().Be("MdPipe doesn't transcribe audio.");
    }

    [Fact]
    public async Task AFileLeftOutOnPurpose_IsSkippedNotFailed()
    {
        using var worker = FakeWorker.Refusing(_dir, "MdPipe doesn't transcribe audio.", final: true, skipped: true);

        var results = await RunAsync(Converter(worker), [ConversionRequest.FromFile(Document("voice.wav"), null)]);

        results[0].Skipped.Should().BeTrue();
        results[0].Success.Should().BeFalse();
        results[0].ErrorMessage.Should().Be("MdPipe doesn't transcribe audio.");
    }

    [Fact]
    public async Task ARefusalThatIsNotASkip_IsStillAFailure()
    {
        using var worker = FakeWorker.Refusing(_dir, "This file is too large for MarkItDown to convert.", final: true);

        var results = await RunAsync(Converter(worker), [ConversionRequest.FromFile(Document("huge.pdf"), null)]);

        results[0].Skipped.Should().BeFalse();
        results[0].ErrorMessage.Should().Be("This file is too large for MarkItDown to convert.");
    }

    private async Task EmptyResultCheck(string markdown)
    {
        // What MarkItDown gives back for an image or a scanned PDF. It used to be written out and
        // marked as converted: a green tick on an empty file.
        using var worker = FakeWorker.Returning(_dir, markdown);
        var output = Path.Combine(_dir, "out", "scan.md");

        var results = await RunAsync(
            Converter(worker), [ConversionRequest.FromFile(Document("scan.pdf"), output)]);

        results[0].Success.Should().BeFalse();
        results[0].ErrorMessage.Should().Contain("No text was found");
        File.Exists(output).Should().BeFalse("an empty file is not worth leaving behind");
    }

    [Fact]
    public async Task WhenTheResultCannotBeSaved_ItSaysSoRatherThanClaimingSuccess()
    {
        // A folder where a file should be. Converting worked and saving did not, and reporting that
        // as a success would lose the document silently.
        using var worker = FakeWorker.WellBehaved(_dir);
        var blocked = Path.Combine(_dir, "in-the-way.md");
        Directory.CreateDirectory(blocked);

        var results = await RunAsync(
            Converter(worker), new[] { ConversionRequest.FromFile(Document("a.pdf"), blocked) });

        results[0].Success.Should().BeFalse();
        results[0].ErrorMessage.Should().Contain("couldn't be saved");
    }

    [Fact]
    public async Task AMissingSourceFile_IsReportedAndTheRestStillConvert()
    {
        using var worker = FakeWorker.WellBehaved(_dir);
        var requests = new[]
        {
            ConversionRequest.FromFile(Path.Combine(_dir, "never-existed.pdf"), null),
            ConversionRequest.FromFile(Document("real.pdf"), null)
        };

        var results = await RunAsync(Converter(worker), requests);

        results[0].Success.Should().BeFalse();
        results[0].ErrorMessage.Should().Contain("not found");
        results[1].Success.Should().BeTrue();
    }

    [Fact]
    public async Task CancellingStopsTheBatchWhereItIs()
    {
        using var worker = FakeWorker.WellBehaved(_dir);
        using var cancellation = new CancellationTokenSource();
        var requests = Enumerable.Range(0, 20)
            .Select(i => ConversionRequest.FromFile(Document($"f{i}.pdf"), null)).ToList();

        var results = new List<ConversionResult>();
        var act = async () =>
        {
            await foreach (var result in Converter(worker).ConvertManyAsync(requests, cancellation.Token))
            {
                results.Add(result);
                if (results.Count == 3) await cancellation.CancelAsync();
            }
        };

        await act.Should().ThrowAsync<OperationCanceledException>();
        results.Should().HaveCount(3, "the rest were never started");
    }

    [Fact]
    public async Task WithNoEnvironment_EveryFileIsFailedRatherThanThrowing()
    {
        // The CLI reaches here when nothing has been set up yet, and one clear failure per file is
        // more use than an exception out of the middle of a batch.
        var worker = new NoEnvironment();
        var requests = new[] { "a.pdf", "b.pdf" }
            .Select(n => ConversionRequest.FromFile(Document(n), null)).ToList();

        var results = await RunAsync(Converter(worker), requests);

        results.Should().HaveCount(2).And.OnlyContain(r => !r.Success);
        results[0].ErrorMessage.Should().Contain("setup");
    }

    /// <summary>An environment that was never set up, which is what the CLI meets on a fresh machine.</summary>
    private sealed class NoEnvironment : IConversionWorkerSource
    {
        public string? PythonExecutable => null;
        public string EnsureWorkerScript() => throw new InvalidOperationException("should not be reached");
    }
}
