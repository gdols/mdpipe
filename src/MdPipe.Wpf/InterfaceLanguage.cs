using System.Globalization;
using MdPipe.Wpf.Resources;

namespace MdPipe.Wpf;

/// <param name="Code">The culture the strings are translated for, as the .resx file names it.</param>
/// <param name="NativeName">How the language calls itself, so anyone can find their own in the list.</param>
public sealed record InterfaceLanguageOption(string Code, string NativeName);

/// <summary>
/// The language the interface is shown in: the one Windows uses, unless the user picked another one
/// from the list at the bottom of the window.
/// </summary>
public static class InterfaceLanguage
{
    /// <summary>Every language with a Strings file. English is the neutral one.</summary>
    public static IReadOnlyList<InterfaceLanguageOption> Available { get; } =
    [
        new("en", "English"),
        new("es", "Español"),
        new("ca", "Català"),
        new("gl", "Galego"),
        new("eu", "Euskara"),
        new("fr", "Français"),
        new("de", "Deutsch"),
        new("it", "Italiano"),
        new("pt-BR", "Português (Brasil)"),
        new("nl", "Nederlands"),
        new("pl", "Polski"),
        new("ja", "日本語"),
        new("zh-Hans", "中文（简体）")
    ];

    /// <summary>A code from <see cref="Available"/>. Anything else, null included, follows Windows.</summary>
    public static void Apply(string? code)
    {
        if (Available.Any(l => l.Code == code))
            Strings.Culture = new CultureInfo(code!);
    }

    /// <summary>
    /// The entry the interface is in right now: the chosen one, or the closest to the Windows
    /// language, walking up from es-MX to es or from zh-CN to zh-Hans. English when none is close.
    /// </summary>
    public static InterfaceLanguageOption Current
    {
        get
        {
            for (var culture = Strings.Culture ?? CultureInfo.CurrentUICulture;
                 !Equals(culture, CultureInfo.InvariantCulture);
                 culture = culture.Parent)
            {
                if (Available.FirstOrDefault(l => l.Code.Equals(culture.Name, StringComparison.OrdinalIgnoreCase)) is { } match)
                    return match;
            }
            return Available[0];
        }
    }
}
