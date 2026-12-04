using System.Security.Cryptography;
using System.Text;

namespace MdPipe.Wpf;

/// <summary>
/// API keys as they are kept in settings.json: encrypted with Windows' DPAPI for the current user,
/// so the file is useless copied to another account or computer.
/// </summary>
public static class Secrets
{
    public static string? Protect(string? plain)
    {
        if (string.IsNullOrEmpty(plain)) return null;
        var bytes = ProtectedData.Protect(Encoding.UTF8.GetBytes(plain), null, DataProtectionScope.CurrentUser);
        return Convert.ToBase64String(bytes);
    }

    /// <summary>The key back, or null if there is none or it can't be read here.</summary>
    public static string? Reveal(string? protectedValue)
    {
        if (string.IsNullOrEmpty(protectedValue)) return null;
        try
        {
            var bytes = ProtectedData.Unprotect(Convert.FromBase64String(protectedValue), null, DataProtectionScope.CurrentUser);
            return Encoding.UTF8.GetString(bytes);
        }
        catch (Exception ex) when (ex is CryptographicException or FormatException)
        {
            return null;
        }
    }
}
