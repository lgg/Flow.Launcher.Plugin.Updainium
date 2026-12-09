using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using Updainium.Integration;

namespace Flow.Launcher.Plugin.Updainium;

internal sealed record IntegrationSettings(string GuiPath="",string CliPath="");
internal sealed record Connection(string? Gui,string? Cli,bool Registered,bool Portable=false);
internal interface IIntegrationClient
{
    Connection Discover(IntegrationSettings settings);
    Task<string> Invoke(Connection connection,IReadOnlyList<string> args,bool interactive,CancellationToken token);
    Task OpenLegacy(Connection connection,string link,CancellationToken token);
}
internal sealed class IntegrationClient:IIntegrationClient
{
    private static (bool Registered,string? Gui) Protocol()
    {
        using var root=Registry.ClassesRoot.OpenSubKey("updainium");
        using var key=root?.OpenSubKey(@"shell\open\command");
        var command=key?.GetValue(null) as string;
        if(root?.GetValue("URL Protocol") is not string||string.IsNullOrWhiteSpace(command))return(false,null);
        return(true,RegisteredExecutable(command));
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
        var (registered,registeredGui)=string.IsNullOrWhiteSpace(settings.GuiPath)&&string.IsNullOrWhiteSpace(settings.CliPath)?Protocol():(false,(string?)null);
        string? gui=string.IsNullOrWhiteSpace(settings.GuiPath)?null:RequireExe(settings.GuiPath,"updainium.exe");
        string? cli=string.IsNullOrWhiteSpace(settings.CliPath)?null:RequireExe(settings.CliPath,"updainium-cli.exe");
        if(cli!=null)
        {
            gui??=RequireExe(Path.Combine(Path.GetDirectoryName(cli)!,"updainium.exe"),"updainium.exe");
            if(!string.Equals(Path.GetDirectoryName(gui),Path.GetDirectoryName(cli),StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("GUI and CLI must belong to the same installation.");
        }
        gui??=registeredGui;
        if(cli==null&&gui!=null)
        {
            var adjacent=Path.Combine(Path.GetDirectoryName(gui)!,"updainium-cli.exe");
            if(IsExe(adjacent,"updainium-cli.exe"))cli=adjacent;
        }
        return new(gui,cli,registered,gui!=null&&File.Exists(Path.Combine(Path.GetDirectoryName(gui)!,"updainium.portable")));
    }
    private static void EnsureTarget(Connection connection)
    {
        if(connection.Gui==null)return;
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
    public Task OpenLegacy(Connection connection,string link,CancellationToken token)
    {
        token.ThrowIfCancellationRequested();EnsureTarget(connection);
        if(connection.Gui!=null)
        {
            var exe=RequireExe(connection.Gui,"updainium.exe");
            var info=new ProcessStartInfo(exe){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(exe)!};
            info.Environment.Remove("UPDAINIUM_CONFIG_DIR");
            info.Environment.Remove("UPDAINIUM_GUI");
            if(link!=Command.OpenLink)info.ArgumentList.Add(link);
            token.ThrowIfCancellationRequested();
            using var p=Process.Start(info)??throw new InvalidOperationException("Could not start Updainium.");
        }
        else
        {
            throw new InvalidOperationException(connection.Registered?"The registered protocol handler could not be verified. Select Updainium.exe in plugin settings.":"Install Updainium or select its executable in plugin settings.");
        }
        return Task.CompletedTask;
    }
    public async Task<string> Invoke(Connection connection,IReadOnlyList<string> args,bool interactive,CancellationToken token)
    {
        if(connection.Cli==null||connection.Gui==null)throw new InvalidOperationException("A compatible Updainium CLI is required. Install a fork build with API v1 or select its executables.");
        if(interactive)EnsureTarget(connection);
        var exe=RequireExe(connection.Cli,"updainium-cli.exe");
        var info=new ProcessStartInfo(exe){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,
            StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8,WorkingDirectory=Path.GetDirectoryName(exe)!};
        info.Environment.Remove("UPDAINIUM_CONFIG_DIR");
        info.Environment["UPDAINIUM_GUI"]=RequireExe(connection.Gui,"updainium.exe");
        foreach(var arg in args)info.ArgumentList.Add(arg);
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
