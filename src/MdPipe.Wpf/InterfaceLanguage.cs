using System.Globalization;
using MdPipe.Wpf.Resources;

namespace MdPipe.Wpf;

/// <summary>
/// The language the interface is shown in: the one Windows uses, unless the user picked the other
/// one with the link at the bottom of the window.
/// </summary>
public static class InterfaceLanguage
{
    /// <summary>"es" or "en". Anything else, null included, leaves it following Windows.</summary>
    public static void Apply(string? code)
    {
        if (code is "es" or "en")
            Strings.Culture = new CultureInfo(code);
    }
}
