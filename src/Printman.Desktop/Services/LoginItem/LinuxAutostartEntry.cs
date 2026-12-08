using System.Text;

namespace Printman.Desktop.Services;

/// <summary>
/// Builds and reads the XDG autostart desktop entry. Every XDG autostart reader (GNOME, KDE, XFCE,
/// and the other desktops) runs the <c>Exec</c> line at login. The entry carries no arguments, so a
/// login launch follows the Start minimized setting.
/// </summary>
internal static class LinuxAutostartEntry
{
    public const string FileName = "printman-desktop.desktop";

    /// <summary>GNOME and its forks read this key. <c>false</c> means the user turned the entry off.</summary>
    public const string GnomeEnabledKey = "X-GNOME-Autostart-enabled";

    /// <summary>The entry for one executable path. A path with spaces is quoted, as the spec asks.</summary>
    public static string Build(string executablePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(executablePath);
        var sb = new StringBuilder();
        sb.Append("[Desktop Entry]").Append('\n');
        sb.Append("Type=Application").Append('\n');
        sb.Append("Name=Printman").Append('\n');
        sb.Append("Exec=").Append(Quote(executablePath)).Append('\n');
        sb.Append("Terminal=false").Append('\n');
        sb.Append(GnomeEnabledKey).Append("=true").Append('\n');
        sb.Append("Hidden=false").Append('\n');
        return sb.ToString();
    }

    /// <summary>Declared autostart values, keyed by the exact key name. Only the Desktop Entry group counts.</summary>
    internal static Dictionary<string, string> ReadValues(string text)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        bool inDesktopEntry = false;
        foreach (var raw in text.Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith('#'))
            {
                continue;
            }

            if (line.StartsWith('[') && line.EndsWith(']'))
            {
                inDesktopEntry = line == "[Desktop Entry]";
                continue;
            }

            if (!inDesktopEntry)
            {
                continue;
            }

            int equals = line.IndexOf('=');
            if (equals <= 0)
            {
                continue;
            }

            values[line[..equals].Trim()] = line[(equals + 1)..].Trim();
        }

        return values;
    }

    /// <summary>The executable the entry runs, or null when the file has no usable Exec line.</summary>
    public static string? ParseTarget(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        var values = ReadValues(text);
        if (!values.TryGetValue("Exec", out var exec) || string.IsNullOrWhiteSpace(exec))
        {
            return null;
        }

        return Unquote(exec);
    }

    /// <summary>True when the OS tools marked the entry off: <c>Hidden=true</c> or the GNOME enabled key is false.</summary>
    public static bool IsDisabled(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var values = ReadValues(text);
        if (values.TryGetValue("Hidden", out var hidden) && IsTrue(hidden))
        {
            return true;
        }

        return values.TryGetValue(GnomeEnabledKey, out var enabled) && IsFalse(enabled);
    }

    /// <summary>Quotes a path for an Exec line, so a home folder with a space stays one argument.</summary>
    internal static string Quote(string path) => $"\"{path}\"";

    /// <summary>Strips the surrounding quotes. An unquoted value is taken whole (Printman writes no arguments).</summary>
    internal static string Unquote(string raw)
    {
        var text = raw.Trim();
        if (text.StartsWith('"'))
        {
            int end = text.IndexOf('"', 1);
            return end > 0 ? text[1..end] : text[1..];
        }

        return text;
    }

    private static bool IsTrue(string value) =>
        string.Equals(value, "true", StringComparison.OrdinalIgnoreCase);

    private static bool IsFalse(string value) =>
        string.Equals(value, "false", StringComparison.OrdinalIgnoreCase);
}