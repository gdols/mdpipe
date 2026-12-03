using FluentAssertions;
using MdPipe.Core.Models;

namespace MdPipe.Core.Tests;

public class ReleaseNotesTests
{
    private const string Changelog =
        """
        # Changelog

        The introduction, with [a link](https://example.com), is not a release.

        ## 0.2.0 - 2026-08-05

        - **Bold start.** Then plain text that goes on
          to a second line.
        - A `code` word.

        ## 0.1.0 - 2026-07-01

        First release. Portable, with a [link](https://example.com)
        in the middle.
        """;

    [Fact]
    public void ReadsEveryReleaseNewestFirstWithItsDate()
    {
        var releases = ReleaseNotes.Parse(Changelog);

        releases.Select(r => r.Version).Should().Equal("0.2.0", "0.1.0");
        releases.Select(r => r.Date).Should().Equal(new DateOnly(2026, 8, 5), new DateOnly(2026, 7, 1));
    }

    [Fact]
    public void ABulletCarriesOnAcrossItsIndentedLines()
    {
        var notes = ReleaseNotes.Parse(Changelog)[0].Notes;

        notes.Should().HaveCount(2).And.OnlyContain(n => n.IsBullet);
        notes[0].Spans.Should().Equal(
            new NoteSpan("Bold start.", Bold: true),
            new NoteSpan(" Then plain text that goes on to a second line."));
        notes[1].Spans.Should().Equal(
            new NoteSpan("A "), new NoteSpan("code", Code: true), new NoteSpan(" word."));
    }

    [Fact]
    public void AParagraphIsNotABulletAndLinksKeepOnlyTheirText()
    {
        var note = ReleaseNotes.Parse(Changelog)[1].Notes.Should().ContainSingle().Subject;

        note.IsBullet.Should().BeFalse();
        note.Spans.Should().Equal(new NoteSpan("First release. Portable, with a link in the middle."));
    }

    [Fact]
    public void AHeadingWithoutADate_IsStillARelease()
    {
        var release = ReleaseNotes.Parse("## 0.3.0\r\n\r\n- Windows line endings too.\r\n").Should().ContainSingle().Subject;

        release.Version.Should().Be("0.3.0");
        release.Date.Should().BeNull();
        release.Notes.Should().ContainSingle();
    }
}
