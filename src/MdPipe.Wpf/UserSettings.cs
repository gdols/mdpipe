using System.IO;
using System.Text.Json;

namespace MdPipe.Wpf;

/// <summary>
/// Tiny on-disk preferences (the output folder and what has been seen of What's new), kept with
/// the rest of MdPipe's data.
/// Loading and saving never throw; losing a preference is not worth a crash.
/// </summary>
public sealed class UserSettings
{
    public string? OutputFolder { get; set; }

    /// <summary>"es" or "en" if the user picked a language, null to follow Windows.</summary>
    public string? Language { get; set; }

    /// <summary>The version whose What's new has been opened.</summary>
    public string? NewsSeenFor { get; set; }

    private static string DefaultPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "mdpipe", "settings.json");

    /// <summary>Where these settings live. Overridable so tests never touch the real ones.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public string FilePath { get; private set; } = DefaultPath;

    /// <summary>
    /// Whether an earlier MdPipe already ran on this computer, so this launch is an update and not a
    /// first install. Older versions only wrote this file when an output folder was chosen, so the
    /// engine folders next to it count too. The log doesn't: it is created before this is read.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool RanBefore { get; private set; }

    public static UserSettings Load(string? path = null)
    {
        var file = path ?? DefaultPath;
        var folder = Path.GetDirectoryName(file) ?? "";
        var ranBefore = File.Exists(file)
            || Directory.Exists(Path.Combine(folder, "venv"))
            || Directory.Exists(Path.Combine(folder, "python"));
        try
        {
            if (File.Exists(file))
            {
                var loaded = JsonSerializer.Deserialize<UserSettings>(File.ReadAllText(file));
                if (loaded is not null)
                {
                    loaded.FilePath = file;
                    loaded.RanBefore = ranBefore;
                    return loaded;
                }
            }
        }
        catch { }
        return new UserSettings { FilePath = file, RanBefore = ranBefore };
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this));
        }
        catch { }
    }
}
