using System.Globalization;
using System.Text.RegularExpressions;

namespace MdPipe.Core.Models;

/// <summary>One version in the changelog, as the What's new window shows it.</summary>
public sealed record Release(string Version, DateOnly? Date, IReadOnlyList<ReleaseNote> Notes);

/// <summary>A paragraph or a bullet point.</summary>
public sealed record ReleaseNote(bool IsBullet, IReadOnlyList<NoteSpan> Spans);

public sealed record NoteSpan(string Text, bool Bold = false, bool Code = false);

/// <summary>
/// Reads CHANGELOG.md. Only what that file actually uses: "## version - date" headings, paragraphs,
/// bullets with indented continuation lines, **bold**, `code` and links (kept as their text).
/// Anything before the first heading is the file's own introduction and is skipped.
/// </summary>
public static partial class ReleaseNotes
{
    [GeneratedRegex(@"^##\s+(\S+)(?:\s+-\s+(\d{4}-\d{2}-\d{2}))?\s*$")]
    private static partial Regex Heading();

    [GeneratedRegex(@"\[([^\]]+)\]\([^)]*\)")]
    private static partial Regex Link();

    [GeneratedRegex(@"(\*\*.+?\*\*|`[^`]+`)")]
    private static partial Regex Inline();

    public static IReadOnlyList<Release> Parse(string markdown)
    {
        var releases = new List<Release>();
        string? version = null;
        DateOnly? date = null;
        var notes = new List<ReleaseNote>();
        List<string>? block = null;
        var blockIsBullet = false;

        void EndBlock()
        {
            if (block is null) return;
            notes.Add(new ReleaseNote(blockIsBullet, Spans(string.Join(' ', block))));
            block = null;
        }

        void EndRelease()
        {
            EndBlock();
            if (version is not null) releases.Add(new Release(version, date, notes));
            notes = [];
        }

        foreach (var raw in markdown.Replace("\r\n", "\n").Split('\n'))
        {
            var line = raw.TrimEnd();

            if (Heading().Match(line) is { Success: true } heading)
            {
                EndRelease();
                version = heading.Groups[1].Value;
                date = DateOnly.TryParseExact(heading.Groups[2].Value, "yyyy-MM-dd",
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : null;
                continue;
            }

            if (version is null) continue;

            if (line.Length == 0)
            {
                EndBlock();
            }
            else if (line.StartsWith("- ", StringComparison.Ordinal))
            {
                EndBlock();
                block = [line[2..].Trim()];
                blockIsBullet = true;
            }
            else if (block is not null)
            {
                block.Add(line.Trim());
            }
            else
            {
                block = [line.Trim()];
                blockIsBullet = false;
            }
        }

        EndRelease();
        return releases;
    }

    private static List<NoteSpan> Spans(string text)
    {
        var spans = new List<NoteSpan>();
        foreach (var part in Inline().Split(Link().Replace(text, "$1")))
        {
            if (part.Length == 0) continue;

            if (part.Length > 4 && part.StartsWith("**", StringComparison.Ordinal) && part.EndsWith("**", StringComparison.Ordinal))
                spans.Add(new NoteSpan(part[2..^2], Bold: true));
            else if (part.Length > 2 && part[0] == '`' && part[^1] == '`')
                spans.Add(new NoteSpan(part[1..^1], Code: true));
            else
                spans.Add(new NoteSpan(part));
        }
        return spans;
    }
}
