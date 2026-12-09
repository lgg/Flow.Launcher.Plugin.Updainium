using System.IO;
using System.Threading;
using System.Windows.Controls;
using Updainium.Integration;

namespace Flow.Launcher.Plugin.Updainium;

public sealed class Main : IAsyncPlugin, ISettingProvider, IResultUpdated, IDisposable
{
    private const string Icon = "Images/icon.png";
    private PluginInitContext context = null!;
    private IntegrationSettings settings = new();
    private string? startupError;
    private readonly OperationGate gate = new();
    private readonly CancellationTokenSource lifetime = new();
    private readonly CancellationToken lifetimeToken;
    private sealed record View(Query Query, CancellationToken Token);
    private View? current;
    private int disposed;
    public event ResultUpdatedEventHandler? ResultsUpdated;

    public Main() { lifetimeToken = lifetime.Token; }
    public async Task InitAsync(PluginInitContext ctx)
    {
        context = ctx;
        try { settings = await Task.Run(SettingsStore.Load).ConfigureAwait(false); }
        catch { startupError = "Could not read plugin settings. Review and save the executable paths."; }
    }
    public Control CreateSettingPanel() => new SettingsPanel(Volatile.Read(ref settings), async value =>
    {
        await Task.Run(() => SettingsStore.Save(value));
        Volatile.Write(ref settings,value);
        startupError = null;
    });
    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed,1) != 0) return;
        lifetime.Cancel();
        lifetime.Dispose();
    }

    public Task<List<Result>> QueryAsync(Query query, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var view = new View(query,token);
        Volatile.Write(ref current,view);
        var keyword = string.IsNullOrWhiteSpace(query.ActionKeyword) ? "upd" : query.ActionKeyword;
        var cmd = Command.Parse(query.Search);
        var cfg = Volatile.Read(ref settings);
        List<Result> result;
        if (cmd.Verb == "help")
        {
            result = [
                Run(view,"Open Updainium","Open or restore the desktop app.",cfg,() => Open(cfg,Command.OpenLink)),
                Nav(keyword,"Add application","Enter a repository URL or owner/repo.","add "),
                Nav(keyword,"List applications","Browse tracked apps with a compatible CLI.","list"),
                Nav(keyword,"Review updates","Review available updates with a compatible CLI.","review"),
                Nav(keyword,"Check updates","Refresh through a compatible CLI.","update"),
                Nav(keyword,"Integration status","Inspect protocol and configured executables.","status"),
                Nav(keyword,"Plugin settings","Configure executable paths.","settings")
            ];
        }
        else if (cmd.Verb == "open" && cmd.Argument.Length == 0)
            result = [Run(view,"Open Updainium","Open or restore the desktop app.",cfg,() => Open(cfg,Command.OpenLink))];
        else if (cmd.Verb == "add")
        {
            var url = Command.SourceUrl(cmd.Argument);
            result = url == null ? [Info("Enter a repository URL","Example: upd add owner/repo. Use an HTTPS repository without credentials or query parameters.")]
                : [Run(view,"Add " + url,"Open Updainium's native form; nothing is installed automatically.",cfg,() => Open(cfg,Command.AddLink(url)))];
        }
        else if (cmd.Verb == "settings")
            result = [Info("Plugin settings","Flow Launcher Settings → Plugins → Updainium. Configure the GUI path and optional compatible CLI.")];
        else if (cmd.Verb == "status")
            result = [Run(view,"Check integration status","Inspect the registered protocol and configured executable paths.",cfg,() => Status(cfg))];
        else if (cmd.Verb is "list" or "review" or "update")
        {
            if (string.IsNullOrWhiteSpace(cfg.CliPath))
                result = [Info("External CLI not configured","The current Updainium fork has open/add support; these commands need its future CLI."),
                    Run(view,"Open Updainium instead","Use the native library and update controls.",cfg,() => Open(cfg,Command.OpenLink))];
            else if (cmd.Verb == "update" && (cmd.Argument.StartsWith('-') || cmd.Argument.Length > 256 || cmd.Argument.Any(char.IsControl)))
                result = [Info("Invalid application ID","Use update all or a stable app ID.")];
            else
                result = [Run(view,cmd.Verb == "update" ? "Request update check" : "Load " + (cmd.Verb == "list" ? "applications" : "available updates"),
                    "Select to query Updainium; no requests are made while typing.",cfg,() => External(view,cfg,cmd))];
        }
        else
        {
            var choices = new[] { "open","add","install","list","search","review","updates","update","status","settings","help" };
            result = choices.Where(x=>x.StartsWith(cmd.Verb,StringComparison.OrdinalIgnoreCase)).Select(x=>Nav(keyword,x,"Complete command",x)).ToList();
            if (result.Count == 0) result.Add(Info("Unknown command","Type " + keyword + " help."));
        }
        if (startupError != null) result.Add(Info("Settings warning",startupError));
        if (gate.IsBusy) result.Insert(0,Info("An Updainium request is running","Wait for its result before dispatching another action."));
        return Task.FromResult(result);
    }

    private static Result Info(string title,string detail) => new() { Title=title,SubTitle=detail,IcoPath=Icon,Score=60,Action=_=>false };
    private Result Nav(string keyword,string title,string detail,string command) => new() { Title=title,SubTitle=detail,IcoPath=Icon,Score=80,
        Action=_=>{context.API.ChangeQuery(keyword + " " + command,true);return false;} };
    private Result Run(View view,string title,string detail,IntegrationSettings cfg,Func<Task<List<Result>>> work) => new()
    {
        Title=title,SubTitle=detail,IcoPath=Icon,Score=100,
        Action=actionContext=>
        {
            if (Volatile.Read(ref disposed)!=0 || view.Token.IsCancellationRequested || !ReferenceEquals(Volatile.Read(ref current),view)) return false;
            if (!ReferenceEquals(cfg,Volatile.Read(ref settings))) { context.API.ShowMsg("Updainium","Settings changed. Run the command again."); return false; }
            if (!gate.TryEnter()) { context.API.ShowMsg("Updainium","A request is already in progress."); return false; }
            _ = Execute(view,title,work);
            return false;
        }
    };
    private async Task Execute(View view,string title,Func<Task<List<Result>>> work)
    {
        var task = Task.Run(work);
        try
        {
            Publish(view,[Info("Working…",title)]);
            var result = await task.WaitAsync(TimeSpan.FromSeconds(18),lifetimeToken).ConfigureAwait(false);
            if (Volatile.Read(ref disposed)!=0) return;
            Publish(view,result);
            if (!IsCurrent(view)) context.API.ShowMsg("Updainium",result.FirstOrDefault()?.Title ?? "Request completed.");
        }
        catch (Exception ex)
        {
            if (Volatile.Read(ref disposed)!=0) return;
            string detail = ex is TimeoutException or OperationCanceledException ? "Request timed out. Check Updainium before retrying." :
                ex is InvalidOperationException or FormatException or ArgumentException ? ex.Message : "Could not contact Updainium. Check the configured path or protocol.";
            Publish(view,[Info("Updainium request failed",detail)]);
            if (!IsCurrent(view)) context.API.ShowMsg("Updainium request failed",detail);
            context.API.LogWarn(nameof(Main),"External request failed: " + ex.GetType().Name);
        }
        finally
        {
            // If Windows shell activation is still blocked, keep the gate until it returns.
            if (task.IsCompleted) gate.Exit();
            else _ = task.ContinueWith(t=>{ _ = t.Exception; gate.Exit(); },CancellationToken.None,TaskContinuationOptions.ExecuteSynchronously,TaskScheduler.Default);
        }
    }
    private bool IsCurrent(View view) => Volatile.Read(ref disposed)==0 && !view.Token.IsCancellationRequested && ReferenceEquals(Volatile.Read(ref current),view);
    private void Publish(View view,List<Result> results)
    {
        if (!IsCurrent(view)) return;
        try { ResultsUpdated?.Invoke(this,new ResultUpdatedEventArgs { Query=view.Query,Token=view.Token,Results=results }); }
        catch (Exception ex) { context.API.LogWarn(nameof(Main),"Result feedback failed: " + ex.GetType().Name); }
    }
    private static Task<List<Result>> Open(IntegrationSettings cfg,string link)
    {
        IntegrationClient.Open(cfg,link);
        return Task.FromResult(new List<Result>{Info("Request handed to Updainium","Review the opened application window. Delivery is not installation confirmation.")});
    }
    private async Task<List<Result>> Status(IntegrationSettings cfg)
    {
        bool protocol = IntegrationClient.ProtocolRegistered();
        var result = new List<Result>{Info(protocol ? "Protocol registered" : "Protocol not registered", "Windows updainium:// handler"),
            Info(string.IsNullOrWhiteSpace(cfg.GuiPath) ? "Using registered protocol" : File.Exists(cfg.GuiPath) ? "GUI executable found" : "GUI executable missing","Configure a portable executable in plugin settings.")};
        if (string.IsNullOrWhiteSpace(cfg.CliPath)) result.Add(Info("CLI not configured","Open/add compatibility mode."));
        else
        {
            using var status = Contract.Read(await IntegrationClient.CliAsync(cfg,["status","--json"],lifetimeToken));
            result.Add(Info("CLI contract v1 detected","External JSON queries enabled for this configured executable."));
        }
        return result;
    }
    private async Task<List<Result>> External(View view,IntegrationSettings cfg,Command command)
    {
        using var status = Contract.Read(await IntegrationClient.CliAsync(cfg,["status","--json"],lifetimeToken));
        if (command.Verb == "update")
        {
            string[] args = command.Argument.Length==0 || command.Argument.Equals("all",StringComparison.OrdinalIgnoreCase)
                ? ["refresh","--all"] : ["refresh","--id",command.Argument];
            await IntegrationClient.CliAsync(cfg,args,lifetimeToken);
            return [Info("Refresh request accepted","Check Updainium for completion and review. No installation was requested.")];
        }
        var rows = Contract.Apps(await IntegrationClient.CliAsync(cfg,[command.Verb=="review"?"updates":"list","--json"],lifetimeToken));
        var result = Contract.Filter(rows,command.Argument).Select(x=>Run(view,x.Name,
            (x.InstalledVersion??"Unknown") + " → " + (x.LatestVersion??"Unknown") + " · " +
            (x.UpdateAvailable is true?"Update available":x.UpdateAvailable is false?"No known update":"Status unknown") +
            (x.Portable is true?" · Portable":""),cfg,async ()=>
            {
                await IntegrationClient.CliAsync(cfg,["review","--id",x.Id],lifetimeToken);
                return [Info("Review requested","Complete any installation in Updainium.")];
            })).ToList();
        return result.Count==0 ? [Info("No matching applications","Review the Updainium library or change the filter.")] : result;
    }
}
