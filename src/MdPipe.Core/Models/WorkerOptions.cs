namespace MdPipe.Core.Models;

public enum ImageReader
{
    None,

    /// <summary>A vision model in Ollama, normally on this computer.</summary>
    Ollama,

    /// <summary>OpenAI or any service with the same API, with the user's key.</summary>
    OpenAi,

    /// <summary>Azure Document Intelligence, with the user's endpoint and key.</summary>
    Azure
}

/// <summary>
/// What the conversion worker is allowed to do. The default is private: no network at all, which
/// the worker enforces at the socket rather than by trusting that nothing tries.
/// </summary>
public sealed record WorkerOptions
{
    public static readonly WorkerOptions Private = new();

    /// <summary>Convert web addresses, YouTube included.</summary>
    public bool Web { get; init; }

    public ImageReader Images { get; init; }

    /// <summary>Base address of an OpenAI-style API, such as http://localhost:11434/v1 for Ollama.</summary>
    public string? LlmUrl { get; init; }

    public string? LlmModel { get; init; }
    public string? LlmKey { get; init; }
    public string? AzureEndpoint { get; init; }
    public string? AzureKey { get; init; }

    public bool IsPrivate => !Web && Images == ImageReader.None;

    /// <summary>
    /// The groups in packages.json these options need on top of the private install, which leaves
    /// out everything that talks to an online service.
    /// </summary>
    public IReadOnlyList<string> RequiredFeatures
    {
        get
        {
            var features = new List<string>();
            if (Web) features.Add("web");
            if (Images is ImageReader.Ollama or ImageReader.OpenAi) features.Add("images-llm");
            if (Images == ImageReader.Azure) features.Add("images-azure");
            return features;
        }
    }

    /// <summary>
    /// How far the worker may connect while it converts the user's files: "none", "local" (this
    /// computer only, which is all Ollama needs when it runs here) or "any". Web pages don't count:
    /// the worker opens the network for a web address only while it converts that address.
    /// </summary>
    public string NetworkScope =>
        Images is ImageReader.OpenAi or ImageReader.Azure ? "any" :
        Images == ImageReader.Ollama ? (IsThisComputer(LlmUrl) ? "local" : "any") :
        "none";

    /// <summary>Whether the worker ever goes past this computer, and so needs the Windows proxy.</summary>
    public bool GoesOnline => Web || NetworkScope == "any";

    /// <summary>The worker reads its options from these, so they never show up on a command line.</summary>
    public IReadOnlyDictionary<string, string> ToEnvironment()
    {
        var env = new Dictionary<string, string> { ["MDPIPE_NETWORK"] = NetworkScope };
        if (Web) env["MDPIPE_WEB"] = "1";

        switch (Images)
        {
            case ImageReader.Ollama or ImageReader.OpenAi:
                env["MDPIPE_IMAGES"] = Images == ImageReader.Ollama ? "ollama" : "openai";
                env["MDPIPE_LLM_URL"] = LlmUrl ?? "";
                env["MDPIPE_LLM_MODEL"] = LlmModel ?? "";
                env["MDPIPE_LLM_KEY"] = LlmKey ?? "";
                break;
            case ImageReader.Azure:
                env["MDPIPE_IMAGES"] = "azure";
                env["MDPIPE_AZURE_ENDPOINT"] = AzureEndpoint ?? "";
                env["MDPIPE_AZURE_KEY"] = AzureKey ?? "";
                break;
        }

        return env;
    }

    public static bool IsThisComputer(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && (uri.IsLoopback || uri.Host == "localhost");

    public static bool IsWebAddress(string text) =>
        Uri.TryCreate(text, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https";
}
