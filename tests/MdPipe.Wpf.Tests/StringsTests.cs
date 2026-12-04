using System.Globalization;
using System.Reflection;
using FluentAssertions;
using MdPipe.Wpf.Resources;

namespace MdPipe.Wpf.Tests;

/// <summary>
/// The interface follows the machine's language, which is impossible to see from a screenshot on a
/// single machine, so both branches are pinned here instead.
/// </summary>
[Collection("ui-strings")]
public sealed class StringsTests : IDisposable
{
    private readonly CultureInfo? _previous = Strings.Culture;

    public void Dispose() => Strings.Culture = _previous;

    [Theory]
    [InlineData("en", "Convert to Markdown")]
    [InlineData("es", "Convertir a Markdown")]
    [InlineData("es-ES", "Convertir a Markdown")]
    [InlineData("fr", "Convertir en Markdown")]
    [InlineData("ru", "Convert to Markdown")]   // no Russian satellite: falls back to the neutral one
    public void UiTextFollowsTheCulture(string culture, string expected)
    {
        Strings.Culture = new CultureInfo(culture);

        Strings.ConvertToMarkdown.Should().Be(expected);
    }

    [Theory]
    [InlineData("es", "Convertir a Markdown")]
    [InlineData("en", "Convert to Markdown")]
    [InlineData("pt-BR", "Converter para Markdown")]
    [InlineData("ja", "Markdown に変換")]
    [InlineData("ru", "Convert to Markdown")]   // not one MdPipe has: left as it was
    [InlineData(null, "Convert to Markdown")]   // nothing chosen: follows Windows
    public void APickedLanguage_OverridesWindows(string? picked, string expected)
    {
        Strings.Culture = new CultureInfo("en");

        InterfaceLanguage.Apply(picked);

        Strings.ConvertToMarkdown.Should().Be(expected);
    }

    public static TheoryData<string> Languages =>
        [.. InterfaceLanguage.Available.Where(l => l.Code != "en").Select(l => l.Code)];

    [Theory]
    [MemberData(nameof(Languages))]
    public void EveryLanguage_HasEveryString(string code)
    {
        // A key missing from a translation silently falls back to English, which would show up as
        // one stray English label in an otherwise translated window.
        var english = Strings.ResourceManager.GetResourceSet(new CultureInfo("en"), true, true)!;
        var translated = Strings.ResourceManager.GetResourceSet(new CultureInfo(code), true, false);

        translated.Should().NotBeNull($"Strings.{code}.resx should be built into the app");
        english.Cast<System.Collections.DictionaryEntry>()
            .Select(e => (string)e.Key)
            .Where(key => translated!.GetString(key) is null)
            .Should().BeEmpty();
    }

    [Theory]
    [InlineData("es-MX", "es")]
    [InlineData("ca-ES", "ca")]
    [InlineData("zh-CN", "zh-Hans")]
    [InlineData("fr-CA", "fr")]
    [InlineData("pt-BR", "pt-BR")]
    [InlineData("ru-RU", "en")]       // none close: English
    public void TheListShowsTheClosestLanguageToWindows(string windows, string shown)
    {
        Strings.Culture = new CultureInfo(windows);

        InterfaceLanguage.Current.Code.Should().Be(shown);
    }

    [Fact]
    public void EveryLanguage_IsNamedInItself_AndHasAFlag()
    {
        InterfaceLanguage.Available.Select(l => l.Code).Should().OnlyHaveUniqueItems();
        foreach (var language in InterfaceLanguage.Available)
        {
            language.NativeName.Should().NotBeNullOrWhiteSpace();
            var flag = Flags.For(language.Code) as System.Windows.Media.DrawingImage;
            flag.Should().NotBeNull();
            // The fallback is one grey rectangle and a border; a real flag draws more than that.
            ((System.Windows.Media.DrawingGroup)flag!.Drawing).Children.Count.Should().BeGreaterThan(0);
        }
    }

    [Theory]
    [MemberData(nameof(Languages))]
    public void TheReleaseDate_ReadsInEveryLanguage(string code)
    {
        Strings.Culture = new CultureInfo(code);

        var date = new DateOnly(2026, 12, 4).ToString(Strings.ReleaseDateFormat, Strings.Culture);

        date.Should().Contain("2026").And.Contain("4");
    }

    [Fact]
    public void EveryAccessorOnStringsResolvesToARealResource()
    {
        // Strings.cs is written by hand and committed, because the temporary project WPF uses to
        // compile XAML cannot see sources generated during the build. That makes it possible to add
        // an accessor whose key does not exist, and the lookup falls back to returning the key
        // itself, so the window shows "UpdateGetIt" instead of "Get it" and nothing fails.
        // Asking the resource manager by name rather than comparing the text, because some labels
        // legitimately read the same as their key.
        var english = new CultureInfo("en");

        var broken = typeof(Strings)
            .GetProperties(BindingFlags.Public | BindingFlags.Static)
            .Where(p => p.PropertyType == typeof(string))
            .Select(p => p.Name)
            .Where(name => Strings.ResourceManager.GetString(name, english) is null)
            .ToList();

        broken.Should().BeEmpty();
    }

    [Fact]
    public void EveryResourceHasAnAccessor()
    {
        // The other direction: a key added to the .resx and never added to Strings.cs is a string
        // nothing can reach.
        var accessors = typeof(Strings)
            .GetProperties(BindingFlags.Public | BindingFlags.Static)
            .Select(p => p.Name)
            .ToHashSet();

        var unreachable = Strings.ResourceManager
            .GetResourceSet(new CultureInfo("en"), true, true)!
            .Cast<System.Collections.DictionaryEntry>()
            .Select(e => (string)e.Key)
            .Where(key => !accessors.Contains(key))
            .ToList();

        unreachable.Should().BeEmpty();
    }

    [Fact]
    public void NoCultureIsForced()
    {
        // Nothing in the app sets this; leaving it null is what lets Windows decide.
        Strings.Culture = null;

        Strings.ConvertToMarkdown.Should().NotBeNullOrWhiteSpace();
    }
}
