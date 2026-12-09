using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text;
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
    }
}
static void Check(bool ok,string message){if(!ok)throw new Exception(message);}
var dir=Path.Combine(Path.GetTempPath(),"upd-host-"+Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(dir);
try
{
    var store=new SettingsStore(dir);
    store.Save(new("gui","cli"));
    Check(store.Load()==new IntegrationSettings("gui","cli"),"profile-scoped persistence");
    File.WriteAllText(Path.Combine(dir,"updainium-integration.json"),"""{"GuiPath":null,"CliPath":null}""");
    Check(store.Load()==new IntegrationSettings(),"null settings normalized");
    store.Save(new());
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
    await Reject(()=>IntegrationClient.RunProcess(Start("fail"),TimeSpan.FromSeconds(5),default),typeof(InvalidOperationException));
    await Reject(()=>IntegrationClient.RunProcess(Start("hang"),TimeSpan.FromMilliseconds(250),default),typeof(TimeoutException));
    await Reject(()=>IntegrationClient.RunProcess(Start("overflow"),TimeSpan.FromSeconds(5),default),typeof(FormatException));
    using(var cancelled=new CancellationTokenSource(100))
        await Reject(()=>IntegrationClient.RunProcess(Start("hang"),TimeSpan.FromSeconds(10),cancelled.Token),typeof(OperationCanceledException));

    var api=DispatchProxy.Create<IPublicAPI,FakeFlow>();
    var flow=(FakeFlow)(object)api;
    var metadata=new PluginMetadata{ID="f5f8c3d1-1b9a-4a46-851c-28cd6e57a32d",Name="Updainium",Version="0.2.0"};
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
        return q;
    }
    async Task Until(Func<bool> done)
    {
        var deadline=DateTime.UtcNow.AddSeconds(5);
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
    var cached=await plugin.QueryAsync(Q("list VLC"),default);
    Check(cached.Any(x=>x.Title=="VLC")&&client.Calls==2,"returning query uses cached catalog and duplicate action coalesced");
    var app=cached.First(x=>x.Title=="VLC");
    app.Action(new ActionContext());
    await Until(()=>client.LastArgs?.SequenceEqual(new[]{"review","--id","vlc"})==true);
    await Until(()=>changes.Any(e=>e.Results.Any(r=>r.Title=="Request handed to Updainium")));
    var after=await plugin.QueryAsync(Q("list"),default);
    Check(!after.Any(x=>x.Title=="VLC"),"interactive review invalidates stale cache");
    Console.WriteLine("Host, process and command feedback regression checks passed.");
}
finally{Directory.Delete(dir,true);}

public class FakeFlow:DispatchProxy
{
    public int Reviews;
    protected override object? Invoke(MethodInfo? targetMethod,object?[]? args)
    {
        if(targetMethod?.Name=="ShowMsgWithButton")Interlocked.Increment(ref Reviews);
        var type=targetMethod?.ReturnType;
        return type==null||type==typeof(void)||!type.IsValueType?null:Activator.CreateInstance(type);
    }
}
internal sealed class FakeClient:IIntegrationClient
{
    public int Calls;
    public string[]? LastArgs;
    public TaskCompletionSource<bool> Entered=new(TaskCreationOptions.RunContinuationsAsynchronously);
    public TaskCompletionSource<bool> Release=new(TaskCreationOptions.RunContinuationsAsynchronously);
    public Connection Discover(IntegrationSettings settings)=>new("gui","cli",false);
    public Task OpenLegacy(Connection connection,string link,CancellationToken token)=>Task.CompletedTask;
    public async Task<string> Invoke(Connection connection,IReadOnlyList<string> args,bool interactive,CancellationToken token)
    {
        Interlocked.Increment(ref Calls);LastArgs=args.ToArray();
        if(args[0]=="capabilities")return """{"apiVersion":1,"appVersion":"1.6.3","scheme":"updainium","readOnly":["list","updates","status"],"interactive":["review","open","add"],"directExecutable":true}""";
        if(args[0]=="list")
        {
            Entered.TrySetResult(true);await Release.Task.WaitAsync(token);
            return """{"apiVersion":1,"state":"ready","total":1,"unknown":0,"updateCount":1,"apps":[{"id":"vlc","name":"VLC","installedVersion":"1","latestVersion":"2","updateState":"update-available","portable":true,"stale":false,"lastCheckedAt":null}]}""";
        }
        return "";
    }
}
