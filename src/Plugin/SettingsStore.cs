using System.IO;
using System.Text.Json;

namespace Flow.Launcher.Plugin.Updainium;

internal sealed class SettingsStore(string directory)
{
    private string PathName=>Path.Combine(directory,"updainium-integration.json");
    private static string LegacyPath=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"FlowLauncher.Updainium","settings.json");
    internal IntegrationSettings Load()
    {
        var path=File.Exists(PathName)?PathName:LegacyPath;
        if(!File.Exists(path))return new();
        using var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
        if(stream.Length>32768)throw new FormatException("Plugin settings file is too large.");
        var settings=JsonSerializer.Deserialize<IntegrationSettings>(stream)??throw new FormatException("Invalid plugin settings.");
        return new(settings.GuiPath??"",settings.CliPath??"");
    }
    internal void Save(IntegrationSettings settings)
    {
        var path=PathName;
        Directory.CreateDirectory(directory);
        var temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try
        {
            using(var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            {JsonSerializer.Serialize(stream,settings);stream.Flush(true);}
            File.Move(temp,path,true);
        }
        finally{if(File.Exists(temp))File.Delete(temp);}
    }
}
