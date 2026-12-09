using Updainium.Integration;
static void Check(bool value,string label){if(!value)throw new Exception(label);}
static void Reject(Action action){try{action();}catch(FormatException){return;}throw new Exception("Expected rejected contract");}
Check(Command.Parse(" INSTALL  owner/repo ").Verb=="add","install alias");
Check(Command.Parse("search my app").Argument=="my app","multiword filter");
Check(Command.Parse("").Verb=="help","empty query");
Check(Command.Parse("refresh all").Verb=="update","refresh alias");
Check(Command.SourceUrl("owner/repo")=="https://github.com/owner/repo","shorthand");
Check(Command.AddLink("owner/repo")=="updainium://action/add?url=https%3A%2F%2Fgithub.com%2Fowner%2Frepo","canonical URI");
foreach(var bad in new[]{"file:///a","http://github.com/a/b","https://u:p@github.com/a/b","https://github.com/a/b?token=abc","https://github.com/a/b#fragment","owner/../repo","https://github.com/a\nb","https://github.com/a","https://github.com/a/b?","https://github.com/a/%2e%2e/b","https://github.com/a\\b"})
    Check(Command.SourceUrl(bad)==null,"reject unsafe source "+bad);
Check(Command.SourceUrl("https://gitlab.example.com/group/subgroup/repo")!=null,"self-hosted nested source");
Check(Command.ValidId("id-1")&&Command.ValidId("-x")&&!Command.ValidId("a/b")&&!Command.ValidId("тест")&&!Command.ValidId(new string('a',129)),"actual upstream ID grammar");
var caps=Contract.ReadCapabilities("""{"apiVersion":1,"appVersion":"1.6.3","scheme":"updainium","readOnly":["list","updates","status"],"interactive":["open","add","review","refresh"],"directExecutable":true}""");
caps.Require("list",true);caps.Require("refresh",false);
Reject(()=>Contract.ReadCapabilities("""{"apiVersion":2}"""));
Reject(()=>Contract.ReadCapabilities("""{"apiVersion":1,"appVersion":"1.6.3","scheme":"updainium","readOnly":["list","list"],"interactive":[],"directExecutable":true}"""));
Reject(()=>Contract.ReadCapabilities("""{"apiVersion":1,"appVersion":"x","scheme":"other","directExecutable":true,"readOnly":[],"interactive":[]}"""));
const string fixture="""{"apiVersion":1,"state":"partial","total":3,"unknown":1,"updateCount":1,"apps":[{"id":"vlc","name":"VLC","sourceUrl":"https://github.com/videolan/vlc","installedVersion":"1","latestVersion":"2","updateState":"update-available","portable":true,"lastCheckedAt":1796803200000,"stale":false},{"id":"r","name":"RustDesk","installedVersion":"1","latestVersion":"1","updateState":"unknown","portable":false,"lastCheckedAt":null,"stale":true},{"id":"n","name":"New","installedVersion":null,"latestVersion":"2","updateState":"not-installed","portable":false,"lastCheckedAt":1796803200000,"stale":false}]}""";
var catalog=Contract.ReadCatalog(fixture,"list");
Check(catalog.Apps[1].EffectiveState=="unknown"&&catalog.Apps[1].Stale,"stale is not up to date");
Check(Contract.Filter(catalog.Apps,"vlc portable").Single().UpdateState=="update-available","portable filter");
Check(Contract.Filter(catalog.Apps,"standard").Count()==2,"standard filter");
Check(Contract.Filter(catalog.Apps,"videolan/vlc").Single().Id=="vlc","repository URL filtering");
Check(catalog.Apps[0].LastCheckedAt==1796803200000L,"timestamp is parsed in milliseconds");
Reject(()=>Contract.ReadCatalog(fixture.Replace("1796803200000","-1"),"list"));
Reject(()=>Contract.ReadCatalog(fixture.Replace("https://github.com/videolan/vlc","https://u:secret@github.com/videolan/vlc"),"list"));
Check(Contract.ReadCatalog("""{"apiVersion":1,"state":"missing","total":0,"unknown":0,"updateCount":0,"apps":[]}""","list").State=="missing","missing catalog");
Check(Contract.ReadCatalog("""{"apiVersion":1,"state":"partial","total":3,"unknown":1,"updateCount":1,"apps":[]}""","status").UpdateCount==1,"status");
Reject(()=>Contract.ReadCatalog(fixture.Replace("\"id\":\"r\"","\"id\":\"vlc\""),"list"));
Reject(()=>Contract.ReadCatalog(fixture.Replace("\"id\":\"r\"","\"id\":\"bad/id\""),"list"));
Reject(()=>Contract.ReadCatalog(fixture.Replace("\"updateCount\":1","\"updateCount\":0"),"list"));
Reject(()=>Contract.ReadCatalog(fixture.Replace("\"stale\":false","\"stale\":true"),"list"));
Reject(()=>Contract.ReadCatalog(fixture,"updates"));
Reject(()=>Contract.ReadCatalog("{broken","list"));
var gate=new OperationGate();int wins=0;
Parallel.For(0,100,_=>{if(gate.TryEnter())Interlocked.Increment(ref wins);});
Check(wins==1&&gate.IsBusy,"single dispatch");gate.Exit();Check(gate.TryEnter(),"release gate");gate.Exit();
Console.WriteLine("Core integration regression checks passed.");
