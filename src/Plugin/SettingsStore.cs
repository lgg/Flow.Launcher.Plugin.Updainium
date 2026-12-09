using System.IO;
using System.Text.Json;

namespace Flow.Launcher.Plugin.Updainium;

internal static class SettingsStore
{
    private static string PathName => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "FlowLauncher.Updainium", "settings.json");
    internal static IntegrationSettings Load()
    {
        var path = PathName;
        if (!File.Exists(path)) return new();
        if (new FileInfo(path).Length > 32768) throw new FormatException("Plugin settings file is too large.");
        return JsonSerializer.Deserialize<IntegrationSettings>(File.ReadAllText(path)) ?? new();
    }
    internal static void Save(IntegrationSettings settings)
    {
        var path = PathName;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temp, JsonSerializer.Serialize(settings));
            File.Move(temp, path, true);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
}
