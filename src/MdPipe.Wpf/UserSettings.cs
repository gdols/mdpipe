using System.IO;
using System.Text.Json;
using MdPipe.Core.Interfaces;
using MdPipe.Core.Models;

namespace MdPipe.Wpf;

/// <summary>
/// Reads the image reader by name, and anything it doesn't know as None. A value from a newer
/// MdPipe would otherwise fail the whole file and take the output folder and the rest with it.
/// </summary>
public sealed class LenientImageReader : System.Text.Json.Serialization.JsonConverter<ImageReader>
{
    public override ImageReader Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.TokenType == JsonTokenType.String && Enum.TryParse<ImageReader>(reader.GetString(), out var value)
            && Enum.IsDefined(value)
            ? value
            : ImageReader.None;

    public override void Write(Utf8JsonWriter writer, ImageReader value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value.ToString());
}

/// <summary>What the converter may do, read from the settings each time a batch starts.</summary>
public sealed class SettingsWorkerOptions(UserSettings settings) : IWorkerOptionsSource
{
    public WorkerOptions Current => settings.ToWorkerOptions();
}

/// <summary>
/// Small on-disk preferences (the output folder, the language, What's new and the Options), kept
/// with the rest of MdPipe's data.
/// Loading and saving never throw; losing a preference is not worth a crash.
/// </summary>
public sealed class UserSettings
{
    public string? OutputFolder { get; set; }

    /// <summary>The language the user picked, such as "es" or "pt-BR", or null to follow Windows.</summary>
    public string? Language { get; set; }

    /// <summary>The version whose What's new has been opened.</summary>
    public string? NewsSeenFor { get; set; }

    // --- Options: private unless the user says otherwise ----------------------------------------

    /// <summary>Off means private, whatever the options below say: one switch turns them all off.</summary>
    public bool Connected { get; set; }

    public bool Web { get; set; }

    [System.Text.Json.Serialization.JsonConverter(typeof(LenientImageReader))]
    public ImageReader Images { get; set; }

    public string OllamaUrl { get; set; } = "http://localhost:11434";
    public string OllamaModel { get; set; } = "qwen2.5vl:3b";
    public string OpenAiUrl { get; set; } = "https://api.openai.com/v1";
    public string OpenAiModel { get; set; } = "gpt-4o-mini";
    public string AzureEndpoint { get; set; } = "";

    /// <summary>Encrypted with <see cref="Secrets"/>, never in the clear.</summary>
    public string? OpenAiKey { get; set; }

    /// <summary>Encrypted with <see cref="Secrets"/>, never in the clear.</summary>
    public string? AzureKey { get; set; }

    public bool CheckForUpdates { get; set; } = true;

    /// <summary>What the conversion worker may do, from all of the above.</summary>
    public WorkerOptions ToWorkerOptions()
    {
        if (!Connected) return WorkerOptions.Private;

        return Images switch
        {
            ImageReader.Ollama => new WorkerOptions
            {
                Web = Web, Images = Images, LlmUrl = OllamaUrl.TrimEnd('/') + "/v1", LlmModel = OllamaModel, LlmKey = "ollama"
            },
            ImageReader.OpenAi => new WorkerOptions
            {
                Web = Web, Images = Images, LlmUrl = OpenAiUrl, LlmModel = OpenAiModel, LlmKey = Secrets.Reveal(OpenAiKey)
            },
            ImageReader.Azure => new WorkerOptions
            {
                Web = Web, Images = Images, AzureEndpoint = AzureEndpoint, AzureKey = Secrets.Reveal(AzureKey)
            },
            _ => new WorkerOptions { Web = Web }
        };
    }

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
