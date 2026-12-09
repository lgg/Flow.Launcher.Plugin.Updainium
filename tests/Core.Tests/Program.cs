using Updainium.Integration;
static void Check(bool value,string label){if(!value)throw new Exception(label);}
static void Reject(Action action){try{action();}catch(FormatException){return;}throw new Exception("Expected rejected contract");}
Check(Command.Parse(" INSTALL  owner/repo ").Verb=="add","install alias");
Check(Command.Parse("search my app").Argument=="my app","multiword filter");
Check(Command.Parse("").Verb=="help","empty query");
Check(Command.SourceUrl("owner/repo")=="https://github.com/owner/repo","shorthand");
Check(Command.AddLink("owner/repo")=="updainium://action/add?url=https%3A%2F%2Fgithub.com%2Fowner%2Frepo","canonical URI");
foreach(var bad in new[]{"file:///a","http://github.com/a/b","https://u:p@github.com/a/b","https://github.com/a/b?token=abc","https://github.com/a/b#fragment","owner/../repo","https://github.com/a\nb"})Check(Command.SourceUrl(bad)==null,"reject unsafe source");
using(var doc=Contract.Read("""{"apiVersion":1}"""))Check(doc.RootElement.GetProperty("apiVersion").GetInt32()==1,"version");
Reject(()=>Contract.Read("""{"apiVersion":2}"""));
Reject(()=>Contract.Apps("""{"apiVersion":1,"apps":[{"id":"-flag","name":"Unsafe"}]}"""));
Reject(()=>Contract.Apps("""{"apiVersion":1,"apps":[{"id":"x","name":"A"},{"id":"x","name":"B"}]}"""));
var rows=Contract.Apps("""{"apiVersion":1,"apps":[{"id":"vlc","name":"VLC"},{"id":"r","name":"RustDesk","updateAvailable":true,"portable":true}]}""");
Check(rows[0].UpdateAvailable==null,"unknown state");
Check(Contract.Filter(rows,"rust").Single().Portable==true,"filter");
var gate=new OperationGate();
int wins=0;
Parallel.For(0,100,_=>{if(gate.TryEnter())Interlocked.Increment(ref wins);});
Check(wins==1&&gate.IsBusy,"single dispatch");
gate.Exit();
Check(gate.TryEnter(),"release gate");gate.Exit();
Console.WriteLine("Core integration regression checks passed.");
