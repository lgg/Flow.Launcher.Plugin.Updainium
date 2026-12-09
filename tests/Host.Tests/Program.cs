using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text;
using System.Windows.Controls;
using System.Windows.Media;
using Flow.Launcher.Plugin;
using Flow.Launcher.Plugin.Updainium;
using Updainium.Integration;

if(args.Length>0)
{
    Console.OutputEncoding=Encoding.UTF8;
    switch(args[0])
    {
        case "echo":Console.Write(args[1]);return;
        case "fail":Environment.ExitCode=4;return;
        case "hang":await Task.Delay(30000);return;
        case "overflow":Console.Error.Write(new string('x',70000));return;
        case "capabilities":case "list":case "status":case "add":
            if(Environment.GetEnvironmentVariable("UPDAINIUM_CONFIG_DIR")!=null||Environment.GetEnvironmentVariable("UPDAINIUM_GUI")!=null||!File.Exists(Path.Combine(Environment.CurrentDirectory,"updainium.portable")))
                throw new InvalidOperationException("Integration process inherited wrong environment or working directory.");
            if(args.SequenceEqual(new[]{"capabilities","--json"}))Console.Write(Fixtures.Capabilities);
            else if(args.SequenceEqual(new[]{"list","--json"}))Console.Write(Fixtures.Catalog);
            else if(args.SequenceEqual(new[]{"status","--json"}))Console.Write(Fixtures.Status);
            else if(args.SequenceEqual(new[]{"add","https://github.com/owner/repo"}))File.WriteAllText("fixture-request.txt",args[1]);
            else throw new InvalidOperationException("Unexpected CLI fixture arguments.");
            return;
        default:throw new InvalidOperationException("Unexpected test process mode.");
    }
}
static void Check(bool ok,string message){if(!ok)throw new Exception(message);}
var dir=Path.Combine(Path.GetTempPath(),"upd-host-"+Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(dir);
try
{
    var store=new SettingsStore(dir);
    store.Save(new("cli"));
    Check(store.Load()==new IntegrationSettings("cli"),"profile-scoped persistence");
    File.WriteAllText(Path.Combine(dir,"updainium-integration.json"),"""{"CliPath":null}""");
    try{store.Load();throw new Exception("null CLI path accepted");}catch(FormatException){}
    store.Save(new());
    var install=Path.Combine(dir,"portable with spaces");
    Directory.CreateDirectory(install);
    var gui=Path.Combine(install,"updainium.exe");
    var cli=Path.Combine(install,"updainium-cli.exe");
    File.WriteAllBytes(gui,Array.Empty<byte>());File.WriteAllBytes(cli,Array.Empty<byte>());
    File.WriteAllText(Path.Combine(install,"updainium.portable"),"""{"schema":1,"sourceUrl":"https://github.com/lgg/Updainium"}""");
    var real=new IntegrationClient();
    var connection=real.Discover(new(cli));
    Check(connection.Gui==gui&&connection.Cli==cli&&connection.Portable,"adjacent portable companion discovery");
    Check(real.Discover(new(cli))==connection,"CLI selection resolves adjacent GUI");
    Check(IntegrationClient.RegisteredExecutable("\""+gui+"\" \"%1\"")==gui,"quoted protocol executable");
    Check(IntegrationClient.RegisteredExecutable("\""+gui+"\" \"%1\" extra")==null,"reject unrelated protocol arguments");
    Check(IntegrationClient.RegisteredExecutable("cmd.exe /c %1")==null,"reject shell handlers");
    var other=Path.Combine(dir,"other");Directory.CreateDirectory(other);
    var otherCli=Path.Combine(other,"updainium-cli.exe");File.WriteAllBytes(otherCli,Array.Empty<byte>());
    var themeResult=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
    var themeThread=new Thread(()=>
    {
        try
        {
            var panel=new SettingsPanel(new(),_=>Task.CompletedTask);
            var input=(TextBox)panel.FindName("Cli");
            var button=(Button)panel.FindName("SaveButton");
            void Theme(Brush foreground,Brush background)
            {
                panel.Resources["Color05B"]=foreground;
                panel.Resources["Color02B"]=background;
                panel.Resources["Color04B"]=foreground;
                panel.Resources["Color14B"]=foreground;
                Check(Equals(input.Foreground,foreground)&&Equals(input.Background,background)&&Equals(input.CaretBrush,foreground),"input follows theme resources");
                Check(Equals(button.Foreground,foreground)&&Equals(button.Background,background),"button follows theme resources");
            }
            Theme(Brushes.Black,Brushes.White);Theme(Brushes.White,Brushes.Black);
            themeResult.SetResult(true);
        }
        catch(Exception ex){themeResult.SetException(ex);}
    });
    themeThread.SetApartmentState(ApartmentState.STA);
    themeThread.IsBackground=true;themeThread.Start();
    await themeResult.Task.WaitAsync(TimeSpan.FromSeconds(15));
    var exe=Environment.ProcessPath!;
    ProcessStartInfo Start(params string[] args)
    {
        var p=new ProcessStartInfo(exe){UseShellExecute=false,RedirectStandardOutput=true,RedirectStandardError=true,CreateNoWindow=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8};
        if(Path.GetFileNameWithoutExtension(exe).Equals("dotnet",StringComparison.OrdinalIgnoreCase))p.ArgumentList.Add(Assembly.GetExecutingAssembly().Location);
        foreach(var arg in args)p.ArgumentList.Add(arg);
        return p;
    }
    Check(await IntegrationClient.RunProcess(Start("echo","тест space & quote"),TimeSpan.FromSeconds(5),default)=="тест space & quote","argument boundary");
    async Task Reject(Func<Task> action,Type type)
    {
        try{await action();}catch(Exception e) when(type.IsInstanceOfType(e)){return;}
        throw new Exception("Expected "+type.Name);
    }
    var markerPath=Path.Combine(install,"updainium.portable");
    var markerJson=File.ReadAllText(markerPath);
    File.Delete(markerPath);
    Check(!real.Discover(new(cli)).Portable,"installed distribution requires no portable marker");
    File.WriteAllText(markerPath,"1");
    await Reject(()=>Task.Run(()=>real.Discover(new(cli))),typeof(FormatException));
    File.WriteAllText(markerPath,markerJson);
    connection=real.Discover(new(cli));
    await Reject(()=>Task.Run(()=>real.Discover(new(otherCli))),typeof(InvalidOperationException));
    await Reject(()=>Task.Run(()=>real.Discover(new(Path.Combine(install,"missing","updainium-cli.exe")))),typeof(InvalidOperationException));
    await Reject(()=>IntegrationClient.RunProcess(Start("fail"),TimeSpan.FromSeconds(5),default),typeof(InvalidOperationException));
    await Reject(()=>IntegrationClient.RunProcess(Start("hang"),TimeSpan.FromMilliseconds(250),default),typeof(TimeoutException));
    await Reject(()=>IntegrationClient.RunProcess(Start("overflow"),TimeSpan.FromSeconds(5),default),typeof(FormatException));
    using(var cancelled=new CancellationTokenSource(100))
        await Reject(()=>IntegrationClient.RunProcess(Start("hang"),TimeSpan.FromSeconds(10),cancelled.Token),typeof(OperationCanceledException));

    foreach(var file in Directory.EnumerateFiles(AppContext.BaseDirectory,"*",SearchOption.AllDirectories))
    {
        var destination=Path.Combine(install,Path.GetRelativePath(AppContext.BaseDirectory,file));
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        File.Copy(file,destination,true);
    }
    File.Copy(Path.Combine(AppContext.BaseDirectory,"Updainium.Host.Tests.exe"),cli,true);
    await Reject(()=>real.Invoke(connection,["capabilities","--json"],false,default),typeof(InvalidOperationException));
    connection=real.Discover(new(cli));
    var oldConfig=Environment.GetEnvironmentVariable("UPDAINIUM_CONFIG_DIR");
    var oldGui=Environment.GetEnvironmentVariable("UPDAINIUM_GUI");
    try
    {
        Environment.SetEnvironmentVariable("UPDAINIUM_CONFIG_DIR",Path.Combine(dir,"wrong-catalog"));
        Environment.SetEnvironmentVariable("UPDAINIUM_GUI",Path.Combine(dir,"wrong-gui.exe"));
        var actualCaps=Contract.ReadCapabilities(await real.Invoke(connection,["capabilities","--json"],false,default));
        actualCaps.Require("list",true);
        Check(Contract.ReadCatalog(await real.Invoke(connection,["list","--json"],false,default),"list").Apps.Single().Id=="vlc","real CLI process boundary reads catalog");
        Check(Contract.ReadCatalog(await real.Invoke(connection,["status","--json"],false,default),"status").UpdateCount==1,"real CLI process boundary reads status");
        await real.Invoke(connection,["add","https://github.com/owner/repo"],true,default);
        Check(File.ReadAllText(Path.Combine(install,"fixture-request.txt"))=="https://github.com/owner/repo","real CLI receives interactive command as separate arguments");
    }
    finally
    {
        Environment.SetEnvironmentVariable("UPDAINIUM_CONFIG_DIR",oldConfig);
        Environment.SetEnvironmentVariable("UPDAINIUM_GUI",oldGui);
    }

    var api=DispatchProxy.Create<IPublicAPI,FakeFlow>();
    var flow=(FakeFlow)(object)api;
    var metadata=new PluginMetadata{ID="f5f8c3d1-1b9a-4a46-851c-28cd6e57a32d",Name="Updainium",Version="0.4.0"};
    typeof(PluginMetadata).GetProperty(nameof(PluginMetadata.PluginSettingsDirectoryPath))!.SetValue(metadata,dir);
    var client=new FakeClient();
    using var plugin=new Main(client);
    await plugin.InitAsync(new PluginInitContext(metadata,api));
    var changes=new System.Collections.Concurrent.ConcurrentQueue<ResultUpdatedEventArgs>();
    plugin.ResultsUpdated+=(_,e)=>changes.Enqueue(e);
    Query Q(string search)
    {
        var q=new Query{ActionKeyword="upd",SearchTerms=search.Split(' ')};
        typeof(Query).GetProperty(nameof(Query.Search))!.SetValue(q,search);
        typeof(Query).GetProperty(nameof(Query.OriginalQuery))!.SetValue(q,"upd "+search);
        return q;
    }
    async Task Until(Func<bool> done)
    {
        var deadline=DateTime.UtcNow.AddSeconds(10);
        while(!done()&&DateTime.UtcNow<deadline)await Task.Delay(20);
        Check(done(),"operation did not complete");
    }
    var list=await plugin.QueryAsync(Q("list"),default);
    Check(client.Calls==0,"typing does not call CLI");
    var select=list.First(x=>x.Title=="Load applications");
    select.Action(new ActionContext());select.Action(new ActionContext());
    await Until(()=>client.Entered.Task.IsCompleted);
    var switched=Q("help");
    await plugin.QueryAsync(switched,default);
    client.Release.TrySetResult(true);
    await Until(()=>Volatile.Read(ref flow.Reviews)>0);
    Check(!changes.Any(x=>ReferenceEquals(x.Query,switched)&&x.Results.Any(r=>r.Title=="VLC"||r.Title=="Catalog loaded")),"no stale query overwrite");
    Check(changes.Any(x=>ReferenceEquals(x.Query,switched)&&!x.Results.Any(r=>r.Title=="An Updainium request is running")),"busy status cleared");
    Check(flow.ReviewAction!=null,"review notification has actionable callback");
    flow.ReviewAction!();
    Check(flow.Shown==1&&flow.LastQuery=="upd list","review notification restores launcher and original query");
    var cached=await plugin.QueryAsync(Q("list VLC"),default);
    Check(cached.Any(x=>x.Title=="VLC")&&client.Calls==2,"returning query uses cached catalog and duplicate action coalesced");
    var app=cached.First(x=>x.Title=="VLC");
    app.Action(new ActionContext());
    await Until(()=>client.LastArgs?.SequenceEqual(new[]{"review","--id","vlc"})==true);
    await Until(()=>changes.Any(e=>e.Results.Any(r=>r.Title=="Request handed to Updainium")));
    int calls=client.Calls;
    app.Action(new ActionContext());
    Check(client.Calls==calls,"obsolete selected row cannot dispatch again");
    var after=await plugin.QueryAsync(Q("list"),default);
    Check(!after.Any(x=>x.Title=="VLC"),"interactive review invalidates stale cache");

    var blocked=new FakeClient{IgnoreCancellation=true};
    using var timeoutPlugin=new Main(blocked,TimeSpan.FromSeconds(1));
    await timeoutPlugin.InitAsync(new PluginInitContext(metadata,api));
    var timed=new System.Collections.Concurrent.ConcurrentQueue<ResultUpdatedEventArgs>();
    timeoutPlugin.ResultsUpdated+=(_,e)=>timed.Enqueue(e);
    var timeoutQuery=Q("list");
    var initial=await timeoutPlugin.QueryAsync(timeoutQuery,default);
    initial.First(x=>x.Title=="Load applications").Action(new ActionContext());
    await Until(()=>blocked.Entered.Task.IsCompleted);
    await Until(()=>timed.Any(e=>e.Results.Any(x=>x.Title=="Request timed out")));
    var during=await timeoutPlugin.QueryAsync(Q("open"),default);
    Check(during.Any(x=>x.Title=="An Updainium request is running"),"timed out worker retains operation lease");
    during.First(x=>x.Title=="Open Updainium").Action(new ActionContext());
    Check(blocked.Calls==2,"no overlapping CLI call while worker unwinds");
    await Reject(()=>timeoutPlugin.Save(new(cli)),typeof(InvalidOperationException));
    blocked.Release.TrySetResult(true);
    await Until(()=>timed.Any(e=>e.Results.Any(x=>x.Title=="Open Updainium")&&!e.Results.Any(x=>x.Title=="An Updainium request is running")));
    var recovered=await timeoutPlugin.QueryAsync(Q("list"),default);
    Check(!recovered.Any(x=>x.Title=="VLC"),"late result cannot populate cache");
    recovered.First(x=>x.Title=="Load applications").Action(new ActionContext());
    await Until(()=>timed.Any(e=>e.Results.Any(x=>x.Title=="VLC")));
    Check(blocked.Calls==4,"fresh request works after timeout");

    var missingClient=new FakeClient{Missing=true};
    using var missingPlugin=new Main(missingClient);
    await missingPlugin.InitAsync(new PluginInitContext(metadata,api));
    var missingEvents=new System.Collections.Concurrent.ConcurrentQueue<ResultUpdatedEventArgs>();
    missingPlugin.ResultsUpdated+=(_,e)=>missingEvents.Enqueue(e);
    var open=await missingPlugin.QueryAsync(Q("open"),default);
    open.First(x=>x.Title=="Open Updainium").Action(new ActionContext());
    await Until(()=>missingEvents.Any(e=>e.Results.Any(r=>r.Title=="Updainium request failed")));
    Check(missingClient.Calls==0,"missing CLI prevents dispatch");
    var changedClient=new FakeClient();
    changedClient.Release.TrySetResult(true);
    using var changedPlugin=new Main(changedClient);
    await changedPlugin.InitAsync(new PluginInitContext(metadata,api));
    var changedEvents=new System.Collections.Concurrent.ConcurrentQueue<ResultUpdatedEventArgs>();
    changedPlugin.ResultsUpdated+=(_,e)=>changedEvents.Enqueue(e);
    var initialChanged=await changedPlugin.QueryAsync(Q("list"),default);
    initialChanged.First(x=>x.Title=="Load applications").Action(new ActionContext());
    await Until(()=>changedEvents.Any(e=>e.Results.Any(r=>r.Title=="VLC")));
    var review=await changedPlugin.QueryAsync(Q("review"),default);
    Check(review.Any(x=>x.Title=="VLC")&&changedClient.Calls==2,"review reuses same catalog snapshot");
    changedClient.Removed=true;
    review.First(x=>x.Title=="VLC").Action(new ActionContext());
    await Until(()=>changedEvents.Any(e=>e.Results.Any(r=>r.Title=="Updainium request failed")));
    Check(changedClient.Calls==4&&changedClient.LastArgs!.SequenceEqual(new[]{"list","--json"}),"removed application never dispatched");
    var input=await changedPlugin.QueryAsync(Q("add owner/repo"),default);
    input.First(x=>x.Title.StartsWith("Add https://")).Action(new ActionContext());
    await Until(()=>changedEvents.Any(e=>e.Results.Any(r=>r.Title=="Request handed to Updainium")));
    Check(changedClient.LastArgs!.SequenceEqual(new[]{"add","https://github.com/owner/repo"}),"add uses current CLI directly");
    var global=new Query{ActionKeyword="*",SearchTerms=[]};
    Check((await changedPlugin.QueryAsync(global,default)).Count==0,"no unsolicited global results");

    File.WriteAllText(Path.Combine(dir,"updainium-integration.json"),"{broken");
    var badClient=new FakeClient();
    using var badPlugin=new Main(badClient);
    await badPlugin.InitAsync(new PluginInitContext(metadata,api));
    var bad=await badPlugin.QueryAsync(Q("open"),default);
    Check(bad.Any(x=>x.Title=="Settings unavailable")&&!bad.Any(x=>x.Title=="Open Updainium")&&badClient.Calls==0,"corrupt settings fail closed");
    await badPlugin.Save(new());
    Check((await badPlugin.QueryAsync(Q("open"),default)).Any(x=>x.Title=="Open Updainium"),"explicit settings repair restores commands");
    var settingRows=await badPlugin.QueryAsync(Q("settings"),default);
    settingRows.Single(x=>x.Title=="Plugin settings").Action(new ActionContext());
    Check(flow.SettingsOpened==1,"settings command opens the host settings window");
    var nativeClient=new FakeClient();
    using var nativePlugin=new Main(nativeClient);
    await nativePlugin.InitAsync(new PluginInitContext(metadata,api));
    var nativeEvents=new System.Collections.Concurrent.ConcurrentQueue<ResultUpdatedEventArgs>();
    nativePlugin.ResultsUpdated+=(_,e)=>nativeEvents.Enqueue(e);
    var search=await nativePlugin.QueryAsync(Q("appsearch тест"),default);
    search.Single(x=>x.Title=="Search in Updainium").Action(new ActionContext());
    await Until(()=>nativeEvents.Any(e=>e.Results.Any(r=>r.Title=="Request handed to Updainium")));
    Check(nativeClient.LastArgs!.SequenceEqual(new[]{"search","тест"}),"native search uses CLI");
    var protocol=await nativePlugin.QueryAsync(Q("protocol"),default);
    protocol.Single(x=>x.Title=="Check protocol registration").Action(new ActionContext());
    await Until(()=>nativeEvents.Any(e=>e.Results.Any(r=>r.Title=="Protocol: missing")));
    Check(nativeClient.Registrations==0,"read-only protocol status does not register");
    protocol=await nativePlugin.QueryAsync(Q("protocol"),default);
    protocol.Single(x=>x.Title=="Register or repair protocol").Action(new ActionContext());
    await Until(()=>nativeEvents.Any(e=>e.Results.Any(r=>r.Title=="Protocol: registered")));
    Check(nativeClient.Registrations==1,"explicit protocol registration");
    nativeClient.ProtocolState="conflict";
    protocol=await nativePlugin.QueryAsync(Q("protocol"),default);
    protocol.Single(x=>x.Title=="Register or repair protocol").Action(new ActionContext());
    await Until(()=>nativeEvents.Any(e=>e.Results.Any(r=>r.Title=="Updainium request failed")));
    Check(nativeClient.Registrations==1,"conflicting handler never overwritten");
    Check(flow.UnexpectedCalls==0,"no unexpected Flow API calls were hidden by error handling");
    Check(new[]{client,blocked,missingClient,changedClient,badClient,nativeClient}.All(x=>x.UnexpectedCalls==0),"no unexpected CLI calls were hidden by error handling");
    Console.WriteLine("Host, process and command feedback regression checks passed.");
}
finally{Directory.Delete(dir,true);}

public class FakeFlow:DispatchProxy
{
    public int Reviews;
    public int SettingsOpened;
    public int UnexpectedCalls;
    public int Shown;
    public Action? ReviewAction;
    public string? LastQuery;
    protected override object? Invoke(MethodInfo? targetMethod,object?[]? args)
    {
        switch(targetMethod?.Name)
        {
            case "ShowMsgWithButton":ReviewAction=(Action)args![2]!;Interlocked.Increment(ref Reviews);return null;
            case "OpenSettingDialog":Interlocked.Increment(ref SettingsOpened);return null;
            case "ShowMainWindow":Interlocked.Increment(ref Shown);return null;
            case "ChangeQuery":LastQuery=(string)args![0]!;return null;
            case "ShowMsg":case "LogWarn":return null;
            default:Interlocked.Increment(ref UnexpectedCalls);throw new InvalidOperationException("Unexpected Flow API: "+targetMethod?.Name);
        }
    }
}
internal sealed class FakeClient:IIntegrationClient
{
    public int Calls;
    public bool IgnoreCancellation;
    public bool Missing;
    public bool Removed;
    public int Registrations;
    public int UnexpectedCalls;
    public string ProtocolState="missing";
    public string[]? LastArgs;
    public TaskCompletionSource<bool> Entered=new(TaskCreationOptions.RunContinuationsAsynchronously);
    public TaskCompletionSource<bool> Release=new(TaskCreationOptions.RunContinuationsAsynchronously);
    public Connection Discover(IntegrationSettings settings)=>Missing?throw new InvalidOperationException("CLI not found"):new("gui","cli",default,default,null);
    public async Task<string> Invoke(Connection connection,IReadOnlyList<string> args,bool interactive,CancellationToken token)
    {
        Interlocked.Increment(ref Calls);LastArgs=args.ToArray();
        if(!interactive&&args.SequenceEqual(new[]{"capabilities","--json"}))return Fixtures.Capabilities;
        if(!interactive&&args.SequenceEqual(new[]{"list","--json"}))
        {
            Entered.TrySetResult(true);if(IgnoreCancellation)await Release.Task;else await Release.Task.WaitAsync(token);
            if(Removed)return """{"apiVersion":1,"state":"ready","total":0,"unknown":0,"updateCount":0,"apps":[]}""";
            return Fixtures.Catalog;
        }
        if(args.SequenceEqual(new[]{"review","--id","vlc"})&&interactive)return "";
        if(args.SequenceEqual(new[]{"open"})&&interactive)return "";
        if(args.SequenceEqual(new[]{"search","тест"})&&interactive)return "";
        if(!interactive&&args.SequenceEqual(new[]{"protocol-status","--json"}))return System.Text.Json.JsonSerializer.Serialize(new{apiVersion=1,state=ProtocolState});
        if(!interactive&&args.SequenceEqual(new[]{"register-protocol"})){Registrations++;ProtocolState="registered";return """{"apiVersion":1,"state":"registered"}""";}
        if(args.SequenceEqual(new[]{"add","https://github.com/owner/repo"})&&interactive)return "";
        Interlocked.Increment(ref UnexpectedCalls);
        throw new InvalidOperationException("Unexpected fixture arguments: "+string.Join(" ",args));
    }
}

internal static class Fixtures
{
    public const string Capabilities="""{"apiVersion":1,"appVersion":"1.7.0","scheme":"updainium","readOnly":["list","updates","status"],"interactive":["open","library","add","search","refresh","review","launch","remove","settings"],"directExecutable":true,"portable":true,"protocolRegistration":true,"requiresConfirmation":["launch","remove"]}""";
    public const string Catalog="""{"apiVersion":1,"state":"ready","total":1,"unknown":0,"updateCount":1,"apps":[{"id":"vlc","name":"VLC","installedVersion":"1","latestVersion":"2","updateState":"update-available","portable":true,"stale":false,"lastCheckedAt":1796803200000}]}""";
    public const string Status="""{"apiVersion":1,"state":"ready","total":1,"unknown":0,"updateCount":1,"apps":[]}""";
}
