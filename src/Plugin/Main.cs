using System.Windows.Controls;
using Updainium.Integration;

namespace Flow.Launcher.Plugin.Updainium;

public sealed class Main : IAsyncPlugin,ISettingProvider,IResultUpdated,IDisposable
{
    private const string Icon="Images/icon.png";
    private PluginInitContext context=null!;
    private readonly IIntegrationClient client;
    private readonly CancellationTokenSource lifetime=new();
    private readonly OperationGate gate=new();
    private readonly CancellationToken lifetimeToken;
    private readonly TimeSpan operationTimeout;
    private static readonly TimeSpan CacheLifetime=TimeSpan.FromSeconds(60);
    private SettingsStore? store;
    private IntegrationSettings settings=new();
    private string? startupError;
    private sealed record View(Query Query,CancellationToken Token,string Keyword,Command Command,IntegrationSettings Config);
    private sealed record Cached(IntegrationSettings Config,Catalog Catalog,long LoadedAt,Connection Target);
    private sealed record Reply(string Title,string Detail,Catalog? Catalog=null,bool Invalidate=false,Connection? Target=null);
    private View? current;
    private Cached? catalogCache;
    private long serial;
    private int disposed;
    public event ResultUpdatedEventHandler? ResultsUpdated;

    public Main():this(new IntegrationClient()){}
    internal Main(IIntegrationClient client,TimeSpan? timeout=null){this.client=client;lifetimeToken=lifetime.Token;operationTimeout=timeout??TimeSpan.FromSeconds(25);}

    public async Task InitAsync(PluginInitContext ctx)
    {
        context=ctx;
        try
        {
            var directory=ctx.CurrentPluginMetadata.PluginSettingsDirectoryPath;
            if(string.IsNullOrWhiteSpace(directory))throw new InvalidOperationException("Flow did not supply a settings directory.");
            store=new(directory);
            Volatile.Write(ref settings,await Task.Run(store.Load).ConfigureAwait(false));
        }
        catch(Exception ex){Volatile.Write(ref startupError,"Could not load plugin settings. Review and save the CLI path.");Log("Settings load failed",ex);}
    }
    public Control CreateSettingPanel()=>new SettingsPanel(Volatile.Read(ref settings),Save);
    internal async Task Save(IntegrationSettings value)
    {
        lifetimeToken.ThrowIfCancellationRequested();
        if(!gate.TryEnter())throw new InvalidOperationException("An Updainium request is running. Try saving again when it finishes.");
        try
        {
            var target=store??throw new InvalidOperationException("Plugin settings directory is unavailable.");
            await Task.Run(async ()=>{
                if(!string.IsNullOrWhiteSpace(value.CliPath))await Probe(client.Discover(value),lifetimeToken).ConfigureAwait(false);
                lifetimeToken.ThrowIfCancellationRequested();target.Save(value);
            },lifetimeToken).ConfigureAwait(false);
            Volatile.Write(ref settings,value);ClearCache();Volatile.Write(ref startupError,null);
        }
        catch(Exception ex){Log("Settings save failed",ex);throw;}
        finally{gate.Exit();RefreshCurrentSettings();}
    }
    private void RefreshCurrentSettings()
    {
        var old=Volatile.Read(ref current);
        if(old==null||old.Token.IsCancellationRequested||Volatile.Read(ref disposed)!=0)return;
        var fresh=old with{Config=Volatile.Read(ref settings)};
        if(ReferenceEquals(Interlocked.CompareExchange(ref current,fresh,old),old))Publish(fresh,Build);
    }
    public void Dispose()
    {
        if(Interlocked.Exchange(ref disposed,1)!=0)return;
        lifetime.Cancel();ClearCache();Volatile.Write(ref current,null);
    }

    public Task<List<Result>> QueryAsync(Query query,CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if(Volatile.Read(ref disposed)!=0)return Task.FromResult(new List<Result>());
        if(string.IsNullOrWhiteSpace(query.ActionKeyword)||query.ActionKeyword=="*")
        {
            Volatile.Write(ref current,null);
            return Task.FromResult(new List<Result>());
        }
        var keyword=query.ActionKeyword;
        if(query.IsReQuery)ClearCache();
        var view=new View(query,token,keyword,Command.Parse(query.Search),Volatile.Read(ref settings));
        Volatile.Write(ref current,view);
        return Task.FromResult(Build(view));
    }

    private List<Result> Build(View v)
    {
        var cmd=v.Command;
        List<Result> rows;
        if(cmd.Verb!="add"&&(cmd.Argument.Length>1024||cmd.Argument.Any(char.IsControl)))return [Info("Invalid argument","Use a shorter argument without control characters.")];
        if(Volatile.Read(ref startupError) is {} problem&&cmd.Verb!="settings")
            return [Info("Settings unavailable",problem,120),SettingsResult(v)];
        switch(cmd.Verb)
        {
            case "help" when cmd.Argument.Length==0:
                rows=[
                    Interactive(v,"Open Updainium","Open or restore the desktop app.",["open"]),
                    Nav(v,"Add application","Open the form or enter a source URL.","add "),
                    Nav(v,"List applications","Browse and filter the local catalog.","list"),
                    Nav(v,"Review updates","Review confirmed available updates.","review"),
                    Nav(v,"Check updates","Request a refresh, not an installation.","update"),
                    Nav(v,"Launch application","Select a tracked application.","launch "),
                    Nav(v,"Remove source","Requires confirmation in Updainium.","remove "),
                    Nav(v,"Integration status","Inspect CLI and catalog availability.","status"),
                    Nav(v,"Updainium settings","Open native application settings.","appsettings"),
                    SettingsResult(v),
                    Nav(v,"Search in Updainium","Open the native search view.","appsearch "),
                    Nav(v,"Protocol registration status","Inspect the selected installation’s URL association.","protocol")];break;
            case "open" when cmd.Argument.Length==0:
                rows=[Interactive(v,"Open Updainium","Open or restore the desktop app.",["open"])];break;
            case "add":
                if(cmd.Argument.Length==0)
                    rows=[Interactive(v,"Open add application form","Open the native form, or type an HTTPS repository URL.",["add"])];
                else if(Command.SourceUrl(cmd.Argument) is {} url)
                    rows=[Interactive(v,"Add "+url,"Open the native form. Installation requires approval.",["add",url])];
                else rows=[Info("Invalid repository URL","Use an HTTPS repository URL or owner/repo, without credentials, query or fragment.")];
                break;
            case "library" when cmd.Argument.Length==0:
                rows=[Interactive(v,"Open application library","Open Updainium's library.",["library"])];break;
            case "appsettings" when cmd.Argument.Length==0:
                rows=[Interactive(v,"Open Updainium settings","Open the native settings page.",["settings"])];break;
            case "settings" when cmd.Argument.Length==0:
                rows=[SettingsResult(v)];break;
            case "appsearch":
                rows=[Interactive(v,"Search in Updainium",cmd.Argument.Length==0?"Open native search.":"Search for "+cmd.Argument,
                    cmd.Argument.Length==0?["search"]:["search",cmd.Argument])];break;
            case "protocol" when cmd.Argument.Length==0:
                rows=[Run(v,"Check protocol registration","Read the selected copy's URL association without changing it.",ct=>Protocol(v.Config,false,ct)),
                    Run(v,"Register or repair protocol","Explicitly request registration for this copy; conflicts are rejected.",ct=>Protocol(v.Config,true,ct),70)];break;
            case "status" when cmd.Argument.Length==0:
                rows=[Run(v,"Check integration status","Discover the CLI and inspect the local catalog.",ct=>Status(v.Config,ct))];break;
            case "update" when cmd.Argument.Length==0||cmd.Argument.Equals("all",StringComparison.OrdinalIgnoreCase):
                rows=[Interactive(v,"Check all updates","Request a refresh in Updainium. No installation.",["refresh","--all"])];break;
            case "review" when cmd.Argument.Equals("all",StringComparison.OrdinalIgnoreCase):
                rows=[Interactive(v,"Review all updates in Updainium","Open the native updates view.",["review","--all"])];break;
            case "list":case "review":case "update":case "launch":case "remove":
                rows=CatalogRows(v);break;
            default:
                string[] choices=["open","add","install","list","search","review","updates","update","refresh","library","launch","remove","status","appsettings","appsearch","protocol","settings","help"];
                rows=cmd.Argument.Length==0?choices.Where(x=>x.StartsWith(cmd.Verb,StringComparison.OrdinalIgnoreCase))
                    .Select(x=>Nav(v,x,"Complete command",x)).ToList():[];
                if(rows.Count==0)rows.Add(Info("Unknown command or invalid arguments","Type "+v.Keyword+" help."));
                break;
        }
        if(gate.IsBusy)rows.Insert(0,Info("An Updainium request is running","You can keep typing; another request can be sent when it completes.",120));
        return rows;
    }
    private Cached? Cache(View v)
    {
        var cache=Volatile.Read(ref catalogCache);
        return cache!=null&&ReferenceEquals(cache.Config,v.Config)&&System.Diagnostics.Stopwatch.GetElapsedTime(cache.LoadedAt)<CacheLifetime?cache:null;
    }
    private List<Result> CatalogRows(View v)
    {
        bool updates=v.Command.Verb=="review";
        var cache=Cache(v);
        var rows=new List<Result>();
        if(cache!=null)
        {
            var catalog=cache.Catalog;
            if(catalog.State=="missing")rows.Add(Info("No catalog yet","Open Updainium and add your first application."));
            if(catalog.State=="partial"||catalog.Unknown>0)rows.Add(Info("Catalog partially checked",catalog.Unknown+" tracked applications have unknown status; some invalid entries may have been omitted. Refresh in Updainium."));
            var matches=Contract.Filter(updates?catalog.Apps.Where(x=>x.EffectiveState=="update-available"):catalog.Apps,v.Command.Argument).Take(101).ToArray();
            foreach(var app in matches.Take(100))
            {
                var action=v.Command.Verb switch{"update"=>"refresh","launch"=>"launch","remove"=>"remove",_=>"review"};
                var detail=(app.InstalledVersion??"Not detected")+" → "+(app.LatestVersion??"Unknown")+" · "+app.Detail+(app.Portable?" · Portable":" · Standard");
                if(action=="remove")detail+=" · Confirm removal in Updainium";
                if(action=="launch")detail+=" · Confirm launch in Updainium";
                rows.Add(Interactive(v,app.Name,detail,[action,"--id",app.Id],score:100,expected:cache));
            }
            if(matches.Length>100)rows.Add(Info("More than 100 matches","Refine the filter to see other applications."));
            if(matches.Length==0)rows.Add(Info("No matching applications",updates?"No confirmed updates match; unknown entries may need refresh.":"Change the filter or open the library."));
        }
        rows.Add(Run(v,cache==null?(updates?"Load available updates":"Load applications"):"Reload catalog",
            "Read local Updainium data; no network check.",ct=>ReadCatalog(v.Config,ct),cache==null?100:75));
        rows.Add(Interactive(v,"Open Updainium instead","Open the native Updainium library.",["library"],score:40));
        return rows;
    }

    private static Result Info(string title,string detail,int score=60)=>new(){Title=title,SubTitle=detail,IcoPath=Icon,Score=score,Action=_=>false};
    private Result SettingsResult(View v)=>new(){Title="Plugin settings",SubTitle="Open Flow settings → Plugins → Updainium.",IcoPath=Icon,Score=80,
        Action=_=>{if(IsView(v))context.API.OpenSettingDialog();return false;}};
    private Result Nav(View v,string title,string detail,string command)=>new(){Title=title,SubTitle=detail,IcoPath=Icon,Score=80,
        Action=_=>{if(IsView(v))context.API.ChangeQuery(v.Keyword+" "+command,true);return false;}};
    private Result Interactive(View v,string title,string detail,string[] args,int score=100,Cached? expected=null)=>
        Run(v,title,detail,ct=>Dispatch(v.Config,args,expected,ct),score);
    private Result Run(View v,string title,string detail,Func<CancellationToken,Task<Reply>> work,int score=100)
    {
        int accepted=0;
        return new Result
        {
        Title=title,SubTitle=detail,IcoPath=Icon,Score=score,
        Action=actionContext=>
        {
            if(!IsView(v))return false;
            if(Volatile.Read(ref accepted)!=0)return false;
            if(!gate.TryEnter()){Notice("Updainium","A request is already in progress.");return false;}
            if(!IsView(v)||Interlocked.Exchange(ref accepted,1)!=0){gate.Exit();return false;}
            long id=Interlocked.Increment(ref serial);
            _=Execute(v,id,title,work);
            return false;
        }
        };
    }
    private bool IsView(View v)=>Volatile.Read(ref disposed)==0&&!v.Token.IsCancellationRequested&&
        ReferenceEquals(Volatile.Read(ref current),v)&&ReferenceEquals(Volatile.Read(ref settings),v.Config);
    private View? Matching(View original)
    {
        var active=Volatile.Read(ref current);
        return active!=null&&IsView(active)&&ReferenceEquals(active.Config,original.Config)&&
            active.Keyword==original.Keyword&&active.Command==original.Command?active:null;
    }

    private async Task Execute(View v,long id,string title,Func<CancellationToken,Task<Reply>> work)
    {
        using var deadline=CancellationTokenSource.CreateLinkedTokenSource(lifetimeToken);
        deadline.CancelAfter(operationTimeout);
        var token=deadline.Token;
        Reply? reply=null;string? error=null;Task<Reply>? task=null;
        try
        {
            Publish(v,_=>[Info("Working…",title,120)],id);
            task=Task.Run(()=>work(token),token);
            reply=await task.WaitAsync(token).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            if(ReferenceEquals(Volatile.Read(ref settings),v.Config)&&Volatile.Read(ref disposed)==0)
            {
                if(reply.Invalidate)ClearCache();
                if(reply.Catalog is {} catalog&&reply.Target is {} target)
                {
                    var cache=new Cached(v.Config,catalog,System.Diagnostics.Stopwatch.GetTimestamp(),target);
                    Volatile.Write(ref catalogCache,cache);
                }
            }
        }
        catch(Exception ex)
        {
            error=ex is TimeoutException or OperationCanceledException?"Request timed out. Check Updainium before retrying.":
                ex is InvalidOperationException or FormatException or ArgumentException?ex.Message:"Could not contact Updainium. Check the CLI path.";
            if(Volatile.Read(ref disposed)==0)Log("External request failed",ex);
            if(task is {IsCompleted:false})
            {
                // Cancellation cannot retract a Windows process launch already in progress.
                // Keep the operation lease until the worker has actually stopped.
                var pending=Matching(v);
                if(pending!=null)Publish(pending,_=>[Info("Request timed out",error+" Waiting for the outstanding call to return.",120)],id);
                else Notice("Updainium request timed out",error+" An outstanding call is still running.");
                try{await task.ConfigureAwait(false);}catch(Exception late){Log("Outstanding request ended",late);}
            }
            ClearCache();
        }
        finally
        {
            if(task is {IsFaulted:true})_ = task.Exception;
            gate.Exit();
        }
        if(Volatile.Read(ref disposed)!=0||Volatile.Read(ref serial)!=id)return;
        var active=Matching(v);
        if(active!=null)
        {
            Publish(active,fresh=>{
                var rows=Build(fresh);
                if(error!=null)rows.Insert(0,Info("Updainium request failed",error,120));
                else if(reply!=null)rows.Insert(0,Info(reply.Title,reply.Detail,120));
                return rows;
            },id);
        }
        else
        {
            var latest=Volatile.Read(ref current);
            if(latest!=null&&IsView(latest))Publish(latest,Build,id);
            if(!ReferenceEquals(Volatile.Read(ref settings),v.Config)||Volatile.Read(ref serial)!=id)return;
            if(reply?.Catalog!=null&&error==null)ReviewNotice(reply.Title,reply.Detail,v);
            else Notice(error!=null?"Updainium request failed":reply?.Title??"Updainium",error??reply?.Detail??"Request completed.");
        }
    }
    private void Publish(View v,Func<View,List<Result>> build,long? operation=null)
    {
        if(!IsView(v)||(operation.HasValue&&Volatile.Read(ref serial)!=operation.Value))return;
        var fresh=v with {};
        if(!ReferenceEquals(Interlocked.CompareExchange(ref current,fresh,v),v))return;
        try
        {
            var rows=build(fresh);
            if(IsView(fresh)&&(!operation.HasValue||Volatile.Read(ref serial)==operation.Value))ResultsUpdated?.Invoke(this,new ResultUpdatedEventArgs{Query=fresh.Query,Token=fresh.Token,Results=rows});
        }
        catch(Exception ex){Log("Result feedback failed",ex);}
    }
    private void Notice(string title,string detail)
    {
        if(Volatile.Read(ref disposed)!=0)return;
        try{context.API.ShowMsg(title,detail);}catch(Exception ex){Log("Notification failed",ex);}
    }
    private void ReviewNotice(string title,string detail,View v)
    {
        if(Volatile.Read(ref disposed)!=0)return;
        try{context.API.ShowMsgWithButton(title,"Review results",()=>{
            if(Volatile.Read(ref disposed)==0&&ReferenceEquals(Volatile.Read(ref settings),v.Config))
            {
                context.API.ShowMainWindow();
                context.API.ChangeQuery(v.Keyword+" "+v.Query.Search,false);
            }
        },detail);}catch(Exception ex){Log("Review notification failed",ex);Notice(title,detail);}
    }
    private void Log(string message,Exception ex)
    {
        if(Volatile.Read(ref disposed)!=0)return;
        try{context.API.LogWarn(nameof(Main),message+": "+ex.GetType().Name);}catch(Exception loggingError){System.Diagnostics.Trace.TraceWarning(message+": "+ex.GetType().Name+" (host log: "+loggingError.GetType().Name+")");}
    }
    private void ClearCache()=>Volatile.Write(ref catalogCache,null);
    private async Task<Capabilities> Probe(Connection connection,CancellationToken ct)=>
        Contract.ReadCapabilities(await client.Invoke(connection,["capabilities","--json"],false,ct).ConfigureAwait(false));
    private async Task<Reply> Dispatch(IntegrationSettings cfg,string[] args,Cached? expected,CancellationToken ct)
    {
        var connection=client.Discover(cfg);
        if(expected!=null&&(connection!=expected.Target||System.Diagnostics.Stopwatch.GetElapsedTime(expected.LoadedAt)>=CacheLifetime||
            !ReferenceEquals(expected,Volatile.Read(ref catalogCache))))
        {ClearCache();throw new InvalidOperationException("The selected installation or catalog changed. Reload the catalog.");}
        if(!ReferenceEquals(Volatile.Read(ref settings),cfg))throw new InvalidOperationException("Settings changed. Run the command again.");
        var capabilities=await Probe(connection,ct).ConfigureAwait(false);
        capabilities.Require(args[0],false);
        if(expected!=null)
        {
            capabilities.Require("list",true);
            var fresh=Contract.ReadCatalog(await client.Invoke(connection,["list","--json"],false,ct).ConfigureAwait(false),"list");
            var id=args[2];
            var previous=expected.Catalog.Apps.Single(x=>x.Id==id);
            var latest=fresh.Apps.SingleOrDefault(x=>x.Id==id);
            if(latest==null||latest.Name!=previous.Name||latest.SourceUrl!=previous.SourceUrl||latest.Portable!=previous.Portable)
                throw new InvalidOperationException("The selected application changed or disappeared. Reload the catalog.");
        }
        ct.ThrowIfCancellationRequested();
        if(!ReferenceEquals(Volatile.Read(ref settings),cfg)||client.Discover(cfg)!=connection)
            throw new InvalidOperationException("The selected installation changed. Run the command again.");
        if(expected!=null&&!ReferenceEquals(expected,Volatile.Read(ref catalogCache)))
            throw new InvalidOperationException("The catalog changed. Reload it before dispatch.");
        await client.Invoke(connection,args,true,ct).ConfigureAwait(false);
        return new("Request handed to Updainium","Review the native application window. Delivery does not confirm completion.",Invalidate:true);
    }
    private async Task<Reply> ReadCatalog(IntegrationSettings cfg,CancellationToken ct)
    {
        var connection=client.Discover(cfg);
        var caps=await Probe(connection,ct).ConfigureAwait(false);caps.Require("list",true);
        var catalog=Contract.ReadCatalog(await client.Invoke(connection,["list","--json"],false,ct).ConfigureAwait(false),"list");
        return new("Catalog loaded",catalog.Total+" tracked · "+catalog.UpdateCount+" updates · "+catalog.Unknown+" unknown ("+catalog.State+")",catalog,Target:connection);
    }
    private async Task<Reply> Protocol(IntegrationSettings cfg,bool register,CancellationToken ct)
    {
        var connection=client.Discover(cfg);
        await Probe(connection,ct).ConfigureAwait(false);
        var state=Contract.ReadProtocolStatus(await client.Invoke(connection,["protocol-status","--json"],false,ct).ConfigureAwait(false));
        if(register)
        {
            if(state=="conflict")throw new InvalidOperationException("Another association is registered. It was left unchanged.");
            ct.ThrowIfCancellationRequested();
            if(client.Discover(cfg)!=connection)throw new InvalidOperationException("The selected installation changed. Run the command again.");
            if(state!="registered")
                state=Contract.ReadProtocolStatus(await client.Invoke(connection,["register-protocol"],false,ct).ConfigureAwait(false));
            if(state!="registered")throw new InvalidOperationException("Protocol registration did not complete.");
        }
        return new("Protocol: "+state,"Registration is optional; the plugin always communicates through the adjacent CLI.");
    }

    private async Task<Reply> Status(IntegrationSettings cfg,CancellationToken ct)
    {
        var connection=client.Discover(cfg);
        var mode=connection.Portable?"Portable":"Installed";
        var caps=await Probe(connection,ct).ConfigureAwait(false);caps.Require("status",true);
        var catalog=Contract.ReadCatalog(await client.Invoke(connection,["status","--json"],false,ct).ConfigureAwait(false),"status");
        return new("Updainium "+caps.AppVersion+" · "+mode,"API v1 · catalog "+catalog.State+" · "+catalog.Total+" tracked · "+catalog.UpdateCount+" updates · "+catalog.Unknown+" unknown");
    }
}
