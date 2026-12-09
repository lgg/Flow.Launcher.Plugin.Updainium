using System.IO;
using System.Text.Json;

namespace Flow.Launcher.Plugin.Updainium;

internal sealed class SettingsStore(string directory)
{
    private string PathName=>Path.Combine(directory,"updainium-integration.json");
    internal IntegrationSettings Load()
    {
        var path=PathName;
        FileStream stream;
        try{stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);}
        catch(FileNotFoundException){return new();}
        catch(DirectoryNotFoundException){return new();}
        using var opened=stream;
        if(stream.Length>32768)throw new FormatException("Plugin settings file is too large.");
        var settings=JsonSerializer.Deserialize<IntegrationSettings>(stream,new JsonSerializerOptions{UnmappedMemberHandling=System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow})??throw new FormatException("Invalid plugin settings.");
        if(settings.CliPath==null)throw new FormatException("Invalid CLI path in settings.");
        return settings;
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
