using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;
using Printman.Core.Models;

namespace Printman.Services;

/// <summary>The v1 desktop.json shape. Read once during migration and never written back.</summary>
internal sealed class LegacyDesktopSettings
{
    public bool EnableSharing { get; set; } = true;
    public bool ShareAllPrinters { get; set; }
    public List<string> SelectedPrinters { get; set; } = [];
    public bool EnableWebUi { get; set; } = true;
    public int WebPort { get; set; } = ServerDefaults.LegacyWebPort;
    public bool RequirePin { get; set; } = true;
    public string? CustomPin { get; set; }
    public bool AutoStartServer { get; set; }
    public bool KeepCache { get; set; }
}

[JsonSerializable(typeof(Settings))]
[JsonSerializable(typeof(LegacyDesktopSettings))]
[JsonSourceGenerationOptions(WriteIndented = true, PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
internal sealed partial class SettingsJsonContext : JsonSerializerContext;

/// <summary>
/// Reads and writes the settings.json file. A layered loader starts from the built-in defaults,
/// applies the user file, and reserves a slot for a future machine policy layer. It never
/// modifies or deletes desktop.json.
/// </summary>
public static class SettingsStore
{
    private const string SettingsFileName = "settings.json";
    private const string LegacyFileName = "desktop.json";

    public static string? OverrideConfigDirectory { get; set; }

    /// <summary>Test seam: when set, replaces the real macOS check during load.</summary>
    public static bool? OverrideIsMacOS { get; set; }

    private static bool IsMacOS() => OverrideIsMacOS ?? OperatingSystem.IsMacOS();

    public static string GetConfigDirectory()
    {
        if (!string.IsNullOrWhiteSpace(OverrideConfigDirectory))
        {
            return OverrideConfigDirectory;
        }

        if (OperatingSystem.IsWindows())
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Printman");
        }

        var xdg = Environment.GetEnvironmentVariable("XDG_CONFIG_HOME");
        var baseDir = !string.IsNullOrWhiteSpace(xdg)
            ? xdg
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".config");
        return Path.Combine(baseDir, "printman");
    }

    public static string GetSettingsPath() => Path.Combine(GetConfigDirectory(), SettingsFileName);

    public static string GetLegacyPath() => Path.Combine(GetConfigDirectory(), LegacyFileName);

    public static Settings Load()
    {
        var settingsPath = GetSettingsPath();
        var legacyPath = GetLegacyPath();

        Settings result;
        if (File.Exists(settingsPath))
        {
            result = TryReadUserSettings(settingsPath, out var loaded) ? loaded : new Settings();
        }
        else if (File.Exists(legacyPath))
        {
            result = TryMigrateLegacy(legacyPath, out var migrated) ? migrated : new Settings();
        }
        else
        {
            result = new Settings();
        }

        ApplyMachinePolicyLayer(result);
        return NormalizePort(result);
    }

    /// <summary>
    /// Writes settings.json atomically. A temp file is written, then replaced. A write
    /// failure is logged and never throws.
    /// </summary>
    public static void Save(Settings settings)
    {
        var path = GetSettingsPath();
        var dir = Path.GetDirectoryName(path);
        string? tmp = null;
        try
        {
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            var json = JsonSerializer.Serialize(settings, SettingsJsonContext.Default.Settings);
            tmp = path + ".tmp";
            File.WriteAllText(tmp, json);

            if (File.Exists(path))
            {
                File.Replace(tmp, path, destinationBackupFileName: null);
            }
            else
            {
                File.Move(tmp, path, overwrite: true);
            }
            tmp = null;
        }
        catch (Exception ex)
        {
            Trace.WriteLine($"Settings save failed: {ex.Message}");
        }
        finally
        {
            if (tmp != null)
            {
                try
                {
                    File.Delete(tmp);
                }
                catch
                {
                    // Best-effort cleanup of the temp file.
                }
            }
        }
    }

    /// <summary>Reserved for a future admin lock layer. No file is read in v1.</summary>
    private static void ApplyMachinePolicyLayer(Settings settings)
    {
        _ = settings;
    }

    private static bool TryReadUserSettings(string path, out Settings settings)
    {
        try
        {
            var json = File.ReadAllText(path);
            var loaded = JsonSerializer.Deserialize(json, SettingsJsonContext.Default.Settings);
            if (loaded is null)
            {
                Quarantine(path);
                settings = new Settings();
                return false;
            }
            settings = loaded;
            return true;
        }
        catch (Exception ex)
        {
            Trace.WriteLine($"settings.json is corrupt: {ex.Message}");
            Quarantine(path);
            settings = new Settings();
            return false;
        }
    }

    private static void Quarantine(string path)
    {
        try
        {
            var suffix = DateTime.Now.ToString("yyyyMMddHHmmss");
            File.Move(path, $"{path}.corrupt-{suffix}");
        }
        catch (Exception ex)
        {
            Trace.WriteLine($"Corrupt settings quarantine failed: {ex.Message}");
        }
    }

    private static bool TryMigrateLegacy(string legacyPath, out Settings migrated)
    {
        try
        {
            var json = File.ReadAllText(legacyPath);
            var legacy = JsonSerializer.Deserialize(json, SettingsJsonContext.Default.LegacyDesktopSettings);
            if (legacy is null)
            {
                migrated = new Settings();
                return false;
            }
            migrated = NormalizePort(MapLegacy(legacy));
            Save(migrated);
            return true;
        }
        catch (Exception ex)
        {
            Trace.WriteLine($"desktop.json migration failed: {ex.Message}");
            migrated = new Settings();
            return false;
        }
    }

    private static Settings MapLegacy(LegacyDesktopSettings legacy) => new()
    {
        SchemaVersion = 2,
        General = new GeneralSettings { AutoStartServer = legacy.AutoStartServer },
        Sharing = new SharingSettings
        {
            Enabled = legacy.EnableSharing,
            ShareAllPrinters = legacy.ShareAllPrinters,
            SelectedPrinters = legacy.SelectedPrinters ?? [],
            KeepCache = legacy.KeepCache,
        },
        WebUi = new WebUiSettings
        {
            Enabled = legacy.EnableWebUi,
            Port = legacy.WebPort > 0 ? legacy.WebPort : ServerDefaults.LegacyWebPort,
            RequirePin = legacy.RequirePin,
            Pin = legacy.CustomPin,
        },
    };

    /// <summary>Keeps the macOS port 5000 to 5050 fix. 5000 is owned by AirPlay Receiver there.</summary>
    private static Settings NormalizePort(Settings settings)
    {
        if (IsMacOS() && settings.WebUi.Port == ServerDefaults.LegacyWebPort)
        {
            settings.WebUi.Port = ServerDefaults.MacWebPort;
        }
        return settings;
    }
}

/// <summary>
/// The single source of truth for settings. The desktop UI, tray, and print policy share it.
/// </summary>
public sealed class SettingsService
{
    private readonly object _sync = new();
    private Settings _current;

    public SettingsService(Settings initial)
    {
        _current = initial;
    }

    public Settings Current
    {
        get
        {
            lock (_sync)
            {
                return _current;
            }
        }
    }

    /// <summary>
    /// Mutates the settings, saves atomically, then raises Changed. Thread-safe.
    /// </summary>
    public void Update(Action<Settings> mutate)
    {
        ArgumentNullException.ThrowIfNull(mutate);
        lock (_sync)
        {
            mutate(_current);
            SettingsStore.Save(_current);
        }
        Changed?.Invoke();
    }

    public bool IsEnabled(string id)
    {
        lock (_sync)
        {
            return FeatureFlags.IsEnabled(FeatureFlags.All, _current.Features, id);
        }
    }

    public event Action? Changed;
}
