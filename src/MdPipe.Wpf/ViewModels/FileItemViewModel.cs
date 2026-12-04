using System.IO;
using MdPipe.Core.Models;
using MdPipe.Wpf.Mvvm;
using MdPipe.Wpf.Resources;

namespace MdPipe.Wpf.ViewModels;

public enum FileStatus
{
    Pending,
    Converting,
    Done,
    Error,
    Skipped
}

public sealed class FileItemViewModel(string sourcePath) : ObservableObject
{
    private FileStatus _status = FileStatus.Pending;
    private string? _outputPath;
    private string? _errorMessage;
    private ConversionProgress? _pages;

    public string SourcePath { get; } = sourcePath;

    /// <summary>A web address rather than a file, added with Options' web pages turned on.</summary>
    public bool IsWeb { get; } = WorkerOptions.IsWebAddress(sourcePath);

    public string FileName => IsWeb ? new Uri(SourcePath).Host + new Uri(SourcePath).AbsolutePath.TrimEnd('/') : Path.GetFileName(SourcePath);
    public string Folder => IsWeb ? SourcePath : Path.GetDirectoryName(SourcePath) ?? string.Empty;

    public FileStatus Status
    {
        get => _status;
        set
        {
            if (value == FileStatus.Converting) _pages = null;

            if (SetProperty(ref _status, value))
            {
                OnPropertyChanged(nameof(StatusText));
                OnPropertyChanged(nameof(StatusTip));
                OnPropertyChanged(nameof(IsDone));
            }
        }
    }

    public string? OutputPath
    {
        get => _outputPath;
        set => SetProperty(ref _outputPath, value);
    }

    public string? ErrorMessage
    {
        get => _errorMessage;
        set
        {
            if (SetProperty(ref _errorMessage, value))
            {
                OnPropertyChanged(nameof(StatusText));
                OnPropertyChanged(nameof(StatusTip));
            }
        }
    }

    /// <summary>How far a long PDF has got. Only shown while it is converting.</summary>
    public ConversionProgress? Pages
    {
        get => _pages;
        set
        {
            if (SetProperty(ref _pages, value))
                OnPropertyChanged(nameof(StatusText));
        }
    }

    public bool IsDone => Status == FileStatus.Done;

    public string StatusText => Status switch
    {
        FileStatus.Pending => Strings.StatePending,
        FileStatus.Converting when Pages is { } p => string.Format(Strings.StateConvertingPages, p.PagesDone, p.PagesTotal),
        FileStatus.Converting => Strings.StateConverting,
        FileStatus.Done => Strings.StateConverted,
        FileStatus.Error => string.Format(Strings.StateError, ErrorMessage),
        FileStatus.Skipped => Strings.StateSkipped,
        _ => string.Empty
    };

    /// <summary>The status again when the mouse is over it, or why a skipped file was left out.</summary>
    public string StatusTip => Status == FileStatus.Skipped ? ErrorMessage ?? StatusText : StatusText;
}
