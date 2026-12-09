using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Text.Json;
using Updainium.Integration;
using Microsoft.Win32;

namespace Flow.Launcher.Plugin.Updainium;

internal sealed record IntegrationSettings(string CliPath="");
internal readonly record struct FileStamp(long Length,long LastWriteTicks)
{
    internal static FileStamp Read(string path)
    {
        var file=new FileInfo(path);
        return new(file.Length,file.LastWriteTimeUtc.Ticks);
    }
}
internal sealed record Connection(string Gui,string Cli,FileStamp GuiStamp,FileStamp CliStamp,FileStamp? MarkerStamp)
{
    internal bool Portable=>MarkerStamp.HasValue;
}
internal interface IIntegrationClient
{
    Connection Discover(IntegrationSettings settings);
    Task<string> Invoke(Connection connection,IReadOnlyList<string> args,bool interactive,CancellationToken token);
}
internal sealed class IntegrationClient:IIntegrationClient
{
    private static string? RegisteredGui()
    {
        using var root=Registry.ClassesRoot.OpenSubKey("updainium");
        using var key=root?.OpenSubKey(@"shell\open\command");
        var command=key?.GetValue(null) as string;
        if(root?.GetValue("URL Protocol") is not string||string.IsNullOrWhiteSpace(command))return null;
        return RegisteredExecutable(command);
    }
    internal static string? RegisteredExecutable(string command)
    {
        var match=Regex.Match(command,"^\\s*(?:\"([^\"]+)\"|([^\\s\"]+))\\s+(?:\"%1\"|%1)\\s*$",RegexOptions.CultureInvariant);
        if(!match.Success)return null;
        var path=Environment.ExpandEnvironmentVariables(match.Groups[1].Success?match.Groups[1].Value:match.Groups[2].Value);
        return IsExe(path,"updainium.exe")?Path.GetFullPath(path):null;
    }
    private static bool IsExe(string? value,string name)=>!string.IsNullOrWhiteSpace(value)&&Path.IsPathFullyQualified(value)&&
        string.Equals(Path.GetFileName(value),name,StringComparison.OrdinalIgnoreCase)&&File.Exists(value);
    internal static string RequireExe(string value,string name)
    {
        if(!IsExe(value,name))throw new InvalidOperationException("Select an existing absolute path to "+name+" in plugin settings.");
        return Path.GetFullPath(value);
    }
    public Connection Discover(IntegrationSettings settings)
    {
        string cli;
        if(string.IsNullOrWhiteSpace(settings.CliPath))
        {
            var gui=RegisteredGui()??throw new InvalidOperationException("No verified installed Updainium found. Select updainium-cli.exe in plugin settings.");
            cli=RequireExe(Path.Combine(Path.GetDirectoryName(gui)!,"updainium-cli.exe"),"updainium-cli.exe");
        }
        else cli=RequireExe(settings.CliPath,"updainium-cli.exe");
        var directory=Path.GetDirectoryName(cli)!;
        var companion=RequireExe(Path.Combine(directory,"updainium.exe"),"updainium.exe");
        return Snapshot(companion,cli);
    }
    private static Connection Snapshot(string gui,string cli)
    {
        var marker=Path.Combine(Path.GetDirectoryName(cli)!,"updainium.portable");
        FileStamp? markerStamp;
        try{markerStamp=FileStamp.Read(marker);}
        catch(FileNotFoundException){markerStamp=null;}
        if(markerStamp.HasValue)
        {
            using var stream=new FileStream(marker,FileMode.Open,FileAccess.Read,FileShare.Read);
            if(stream.Length>4096)throw new FormatException("Invalid portable marker size.");
            using var document=JsonDocument.Parse(stream);
            var root=document.RootElement;
            if(root.ValueKind!=JsonValueKind.Object||!root.TryGetProperty("schema",out var schema)||schema.ValueKind!=JsonValueKind.Number||!schema.TryGetInt32(out int n)||n!=1||
                !root.TryGetProperty("sourceUrl",out var source)||source.ValueKind!=JsonValueKind.String||source.GetString() is not {} url||
                !Uri.TryCreate(url,UriKind.Absolute,out var uri)||uri.Host!="github.com"||Command.SourceUrl(url)==null||uri.AbsolutePath.Split('/',StringSplitOptions.RemoveEmptyEntries).Length!=2)
                throw new FormatException("Updainium 1.7.0 portable package marker is invalid. Extract the complete current package.");
        }
        return new(gui,cli,FileStamp.Read(gui),FileStamp.Read(cli),markerStamp);
    }

    private static void EnsureTarget(Connection connection)
    {
        var processes=Process.GetProcessesByName("updainium");
        try
        {
            foreach(var p in processes)
            {
                if(p.HasExited)continue;
                string? running;
                try{running=p.MainModule?.FileName;}
                catch(InvalidOperationException) when(p.HasExited){continue;}
                catch(System.ComponentModel.Win32Exception) when(p.HasExited){continue;}
                catch(System.ComponentModel.Win32Exception){throw new InvalidOperationException("Cannot verify the running Updainium instance. Close it before targeting another installation.");}
                if(running==null||!string.Equals(Path.GetFullPath(running),connection.Gui,StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("Another Updainium installation is running. Close it before targeting this installation.");
            }
        }
        finally{foreach(var p in processes)p.Dispose();}
    }
    public async Task<string> Invoke(Connection connection,IReadOnlyList<string> args,bool interactive,CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var exe=RequireExe(connection.Cli,"updainium-cli.exe");
        var info=new ProcessStartInfo(exe){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,
            StandardOutputEncoding=new UTF8Encoding(false,true),StandardErrorEncoding=new UTF8Encoding(false,true),WorkingDirectory=Path.GetDirectoryName(exe)!};
        info.Environment.Remove("UPDAINIUM_CONFIG_DIR");
        info.Environment.Remove("UPDAINIUM_GUI");
        if(!string.Equals(RequireExe(connection.Gui,"updainium.exe"),Path.Combine(Path.GetDirectoryName(exe)!,"updainium.exe"),StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("GUI and CLI must belong to the same installation.");
        if(Snapshot(connection.Gui,exe)!=connection)
            throw new InvalidOperationException("Updainium files changed during the operation. Run the command again.");
        if(interactive)EnsureTarget(connection);
        foreach(var arg in args)info.ArgumentList.Add(arg);
        token.ThrowIfCancellationRequested();
        return await RunProcess(info,TimeSpan.FromSeconds(10),token).ConfigureAwait(false);
    }
    internal static async Task<string> RunProcess(ProcessStartInfo info,TimeSpan timeout,CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        using var deadline=CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(timeout);
        deadline.Token.ThrowIfCancellationRequested();
        using var p=Process.Start(info)??throw new InvalidOperationException("Could not start CLI.");
        var ct=deadline.Token;
        var stdout=ReadBounded(p.StandardOutput,16*1024*1024,ct);
        var stderr=ReadBounded(p.StandardError,64*1024,ct);
        var exit=p.WaitForExitAsync(ct);
        var all=new Task[]{stdout,stderr,exit};
        try
        {
            var pending=all.ToList();
            while(pending.Count!=0)
            {
                var done=await Task.WhenAny(pending).WaitAsync(ct).ConfigureAwait(false);
                await done.ConfigureAwait(false);pending.Remove(done);
            }
            if(p.ExitCode!=0)throw new InvalidOperationException(p.ExitCode switch{2=>"Updainium rejected the command or application ID.",3=>"Updainium could not dispatch the request.",4=>"Updainium could not read its catalog. Open it to inspect the problem.",_=>"Updainium CLI returned exit code "+p.ExitCode+"."});
            return await stdout.ConfigureAwait(false);
        }
        catch(OperationCanceledException) when(!token.IsCancellationRequested){throw new TimeoutException("Updainium CLI timed out.");}
        finally
        {
            deadline.Cancel();
            // Kill only the console companion: it can have successfully spawned the GUI before a pipe or exit failure.
            try{if(!p.HasExited)p.Kill();}
            catch(InvalidOperationException) when(p.HasExited){}
            catch(System.ComponentModel.Win32Exception) when(p.HasExited){}
            catch(System.ComponentModel.Win32Exception ex){System.Diagnostics.Trace.TraceWarning("Could not terminate Updainium CLI: "+ex.NativeErrorCode);}
            if(!p.HasExited)await p.WaitForExitAsync().ConfigureAwait(false);
            foreach(var task in all)_=task.ContinueWith(t=>{_=t.Exception;},CancellationToken.None,TaskContinuationOptions.OnlyOnFaulted|TaskContinuationOptions.ExecuteSynchronously,TaskScheduler.Default);
        }
    }
    private static async Task<string> ReadBounded(StreamReader reader,int max,CancellationToken token)
    {
        var buffer=new char[4096];var text=new StringBuilder();int n;
        while((n=await reader.ReadAsync(buffer.AsMemory(),token).ConfigureAwait(false))>0)
        {
            if(text.Length+n>max)throw new FormatException("External command output is too large.");
            text.Append(buffer,0,n);
        }
        return text.ToString();
    }
}
