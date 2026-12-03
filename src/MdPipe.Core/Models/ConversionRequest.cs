namespace MdPipe.Core.Models;

public sealed class ConversionRequest
{
    public required string SourcePath { get; init; }
    public string? OutputPath { get; init; }

    /// <summary>Told how far a long PDF has got, between the pieces it is converted in.</summary>
    public IProgress<ConversionProgress>? Progress { get; init; }

    public static ConversionRequest FromFile(
        string sourcePath, string? outputPath = null, IProgress<ConversionProgress>? progress = null) =>
        new() { SourcePath = sourcePath, OutputPath = outputPath, Progress = progress };
}

/// <param name="PagesDone">Pages converted so far.</param>
/// <param name="PagesTotal">Pages in the whole document.</param>
public sealed record ConversionProgress(int PagesDone, int PagesTotal);
