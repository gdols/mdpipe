using System.Globalization;
using FluentAssertions;
using MdPipe.Core.Models;
using MdPipe.Wpf;

namespace MdPipe.Wpf.Tests;

/// <summary>
/// What's new reads the two changelogs built into the exe. These catch the ways that goes wrong
/// quietly: a release with no entry, an entry with no date, or a Spanish file that fell behind.
/// </summary>
public class ChangelogTests
{
    private static readonly IReadOnlyList<Release> English = WhatsNewWindow.Load(new CultureInfo("en"));
    private static readonly IReadOnlyList<Release> Spanish = WhatsNewWindow.Load(new CultureInfo("es-ES"));

    [Fact]
    public void BothAreBuiltIntoTheExe()
    {
        English.Should().NotBeEmpty();
        Spanish.Should().NotBeEmpty();
        Spanish[0].Notes[0].Should().NotBe(English[0].Notes[0], "the Spanish window shows the Spanish file");
    }

    [Fact]
    public void TheNewestEntryIsTheVersionBeingBuilt()
    {
        var version = typeof(WhatsNewWindow).Assembly.GetName().Version!;
        var running = $"{version.Major}.{version.Minor}.{version.Build}";

        English[0].Version.Should().Be(running, "every release needs its entry in CHANGELOG.md");
        Spanish[0].Version.Should().Be(running, "and in CHANGELOG.es.md");
    }

    [Fact]
    public void EveryReleaseHasADateAndSomethingToSay()
    {
        English.Concat(Spanish).Should().OnlyContain(r => r.Date != null && r.Notes.Count > 0);
    }

    [Fact]
    public void TheSpanishOneHasTheSameReleasesAndPoints()
    {
        Spanish.Select(r => (r.Version, r.Date, r.Notes.Count))
            .Should().Equal(English.Select(r => (r.Version, r.Date, r.Notes.Count)));
    }
}
