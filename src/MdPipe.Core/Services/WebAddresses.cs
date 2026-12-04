namespace MdPipe.Core.Services;

/// <summary>Turning a web address into something that can sit in a folder as a file name.</summary>
public static class WebAddresses
{
    private static readonly HashSet<char> NotInAFileName =
        [.. Path.GetInvalidFileNameChars(), '/', '\\', ':', '?', '*', '"', '<', '>', '|'];

    /// <summary>
    /// es.wikipedia.org/wiki/Markdown becomes es.wikipedia.org-wiki-Markdown. Short enough for any
    /// folder, and it still says where it came from.
    /// </summary>
    public static string FileNameFor(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) return "web-page";

        var host = uri.Host.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? uri.Host[4..] : uri.Host;
        var path = Uri.UnescapeDataString(uri.AbsolutePath).Trim('/');
        var name = string.IsNullOrEmpty(path) ? host : $"{host}-{path}";

        var cleaned = new string([.. name.Select(c => NotInAFileName.Contains(c) ? '-' : c)]);
        cleaned = string.Join('-', cleaned.Split('-', StringSplitOptions.RemoveEmptyEntries)).Trim('.', ' ');

        if (cleaned.Length > 80) cleaned = cleaned[..80].TrimEnd('-', '.', ' ');
        return cleaned.Length == 0 ? "web-page" : cleaned;
    }
}
