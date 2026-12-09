using System.Text.RegularExpressions;
using System.Text.Json;

namespace Updainium.Integration;

public sealed record Command(string Verb, string Argument)
{
    public static Command Parse(string? input)
    {
        var value = (input ?? "").Trim();
        if (value.Length == 0) return new("help", "");
        var split = value.IndexOfAny([' ', '\t', '\r', '\n']);
        var verb = (split < 0 ? value : value[..split]).ToLowerInvariant();
        var arg = split < 0 ? "" : value[(split + 1)..].Trim();
        return new(verb switch { "install" => "add", "search" => "list", "updates" => "review", "refresh" => "update", _ => verb }, arg);
    }

    public static string? SourceUrl(string input)
    {
        if (input.Length > 4096 || input.Any(x=>char.IsControl(x)||char.IsWhiteSpace(x)) || input.Contains('\\')) return null;
        if (Regex.IsMatch(input, @"^[A-Za-z0-9][A-Za-z0-9_.-]*/[A-Za-z0-9][A-Za-z0-9_.-]*$"))
            input = "https://github.com/" + input;
        if (!input.StartsWith("https://",StringComparison.OrdinalIgnoreCase) || !Uri.TryCreate(input, UriKind.Absolute, out var url) || url.Scheme != "https" ||
            url.Host.Length == 0 || !string.IsNullOrEmpty(url.UserInfo) || !string.IsNullOrEmpty(url.Fragment) ||
            !string.IsNullOrEmpty(url.Query) || url.AbsolutePath.Split('/',StringSplitOptions.RemoveEmptyEntries).Length < 2 || input.Contains('?') || input.Contains('#') || input.Split('/').Any(s=>Uri.UnescapeDataString(s) is "." or "..") || System.Text.Encoding.UTF8.GetByteCount(url.AbsoluteUri)>4096) return null;
        return url.AbsoluteUri;
    }

    public static bool ValidId(string? id)=>id is {Length:>0 and <=128} && id.All(c=>char.IsAsciiLetterOrDigit(c)||c is '-' or '_' or '.');
}

public sealed record AppRow(string Id,string Name,string? InstalledVersion,string? LatestVersion,string UpdateState,bool Portable,bool Stale,string? SourceUrl=null,long? LastCheckedAt=null)
{
    public string EffectiveState=>Stale?"unknown":UpdateState;
    public string Detail=>EffectiveState switch{"update-available"=>"Update available","up-to-date"=>"Up to date","not-installed"=>"Not installed",_=>Stale?"Stale — refresh in Updainium":"Unknown"};
}
public sealed record Catalog(string State,int Total,int Unknown,int UpdateCount,IReadOnlyList<AppRow> Apps);
public sealed record Capabilities(string AppVersion,IReadOnlySet<string> ReadOnly,IReadOnlySet<string> Interactive,IReadOnlySet<string> RequiresConfirmation)
{
    public void Require(string verb,bool read)
    {
        if (!(read?ReadOnly:Interactive).Contains(verb)) throw new InvalidOperationException("CLI does not support "+verb+".");
    }
}
public static class Contract
{
    public const string MinimumAppVersion="1.7.0";
    private static JsonDocument Read(string json)
    {
        JsonDocument doc;
        try{doc=JsonDocument.Parse(json);}catch(JsonException){throw new FormatException("Invalid CLI JSON.");}
        if(doc.RootElement.ValueKind==JsonValueKind.Object&&UniqueProperties(doc.RootElement)&&doc.RootElement.TryGetProperty("apiVersion",out var version)&&version.ValueKind==JsonValueKind.Number&&version.TryGetInt32(out int n)&&n==1)return doc;
        doc.Dispose();throw new FormatException("Unsupported or ambiguous external interface payload.");
    }
    private static bool UniqueProperties(JsonElement row)
    {
        var names=new HashSet<string>(StringComparer.Ordinal);
        return row.EnumerateObject().All(x=>names.Add(x.Name));
    }
    private static string? Text(JsonElement row,string key,int max)
    {
        if(!row.TryGetProperty(key,out var v)||v.ValueKind==JsonValueKind.Null)return null;
        if(v.ValueKind!=JsonValueKind.String||v.GetString() is not {} s||s.Length==0||s.Length>max||s.Any(char.IsControl))throw new FormatException("Invalid field: "+key);
        return s;
    }
    private static bool Bool(JsonElement row,string key)=>row.TryGetProperty(key,out var v)&&v.ValueKind is JsonValueKind.True or JsonValueKind.False?v.GetBoolean():throw new FormatException("Invalid boolean: "+key);
    private static int Count(JsonElement row,string key)=>row.TryGetProperty(key,out var v)&&v.ValueKind==JsonValueKind.Number&&v.TryGetInt32(out int n)&&n>=0&&n<=10000?n:throw new FormatException("Invalid count: "+key);
    private static IReadOnlySet<string> Verbs(JsonElement root,string key)
    {
        if(!root.TryGetProperty(key,out var v)||v.ValueKind!=JsonValueKind.Array||v.GetArrayLength()>64)throw new FormatException("Invalid capability list.");
        var result=new HashSet<string>(StringComparer.Ordinal);
        foreach(var x in v.EnumerateArray())if(x.ValueKind!=JsonValueKind.String||x.GetString() is not {Length:>0 and <=64} verb||!verb.All(c=>char.IsAsciiLetterLower(c)||c=='-')||!result.Add(verb))throw new FormatException("Invalid capability.");
        return result;
    }
    public static Capabilities ReadCapabilities(string json)
    {
        using var doc=Read(json);var r=doc.RootElement;
        if(Text(r,"scheme",64)!="updainium"||!Bool(r,"directExecutable")||!Bool(r,"portable"))throw new FormatException("Not a compatible Updainium CLI.");
        var read=Verbs(r,"readOnly");
        var interactive=Verbs(r,"interactive");
        var confirmation=Verbs(r,"requiresConfirmation");
        if(!read.IsSupersetOf(new[]{"list","updates","status"})||
            !interactive.IsSupersetOf(new[]{"open","library","add","search","refresh","review","launch","remove","settings"})||
            !confirmation.IsSupersetOf(new[]{"launch","remove"})||!confirmation.IsSubsetOf(interactive))
            throw new FormatException("CLI does not provide the required current API v1 capabilities.");
        var version=Text(r,"appVersion",128)??throw new FormatException("Missing CLI version.");
        if(!Version.TryParse(version,out var parsed)||parsed.Build<0||parsed.Revision!=-1||parsed<Version.Parse(MinimumAppVersion))
            throw new FormatException("Updainium "+MinimumAppVersion+" or newer stable build with API v1 is required.");
        if(!Bool(r,"protocolRegistration"))throw new FormatException("Windows CLI protocol support is missing.");
        return new(version,read,interactive,confirmation);
    }
    public static string ReadProtocolStatus(string json)
    {
        using var doc=Read(json);
        var state=Text(doc.RootElement,"state",32);
        return state is "registered" or "missing" or "repairable" or "conflict"?state:throw new FormatException("Invalid Windows protocol status.");
    }
    public static Catalog ReadCatalog(string json,string verb)
    {
        if(verb is not ("list" or "updates" or "status"))throw new ArgumentException("Invalid catalog query.");
        using var doc=Read(json);var r=doc.RootElement;var state=Text(r,"state",32);
        if(state is not ("ready" or "partial" or "missing"))throw new FormatException("Catalog unavailable or incompatible.");
        int total=Count(r,"total"),unknown=Count(r,"unknown"),updates=Count(r,"updateCount");
        if(unknown+updates>total||(state=="missing"&&total!=0)||(state=="ready"&&unknown!=0))throw new FormatException("Invalid summary.");
        if(!r.TryGetProperty("apps",out var apps)||apps.ValueKind!=JsonValueKind.Array)throw new FormatException("Invalid application list.");
        var rows=new List<AppRow>();var ids=new HashSet<string>(StringComparer.Ordinal);
        foreach(var row in apps.EnumerateArray())
        {
            if(row.ValueKind!=JsonValueKind.Object||!UniqueProperties(row))throw new FormatException("Invalid or ambiguous application record.");
            var id=Text(row,"id",128);var name=Text(row,"name",1024);var update=Text(row,"updateState",32);
            if(!Command.ValidId(id)||name==null||!ids.Add(id!)||update is not ("unknown" or "not-installed" or "up-to-date" or "update-available"))throw new FormatException("Invalid or duplicate app.");
            if(!row.TryGetProperty("installedVersion",out _)||!row.TryGetProperty("latestVersion",out _)||!row.TryGetProperty("lastCheckedAt",out _))throw new FormatException("Missing catalog fields.");
            var installed=Text(row,"installedVersion",256);var latest=Text(row,"latestVersion",256);
            if((update is "up-to-date" or "update-available")&&(installed==null||latest==null))throw new FormatException("Missing versions.");
            if(update=="not-installed"&&installed!=null)throw new FormatException("Invalid installed state.");
            var source=Text(row,"sourceUrl",4096);
            if(source!=null && !IsPublicCatalogSource(source))throw new FormatException("Invalid catalog source URL.");
            long? checkedAt=null;
            if(row.TryGetProperty("lastCheckedAt",out var timestamp)&&timestamp.ValueKind!=JsonValueKind.Null)
            {
                if(timestamp.ValueKind!=JsonValueKind.Number||!timestamp.TryGetInt64(out long n)||n<0||n>253402300799999)
                    throw new FormatException("Invalid check timestamp.");
                checkedAt=n;
            }
            var stale=Bool(row,"stale");
            if(stale&&update!="unknown")throw new FormatException("Stale records must have unknown update state.");
            if(!stale&&checkedAt==null)throw new FormatException("Fresh records require a release check timestamp.");
            rows.Add(new(id!,name,installed,latest,update,Bool(row,"portable"),stale,source,checkedAt));
            if(rows.Count>10000)throw new FormatException("Catalog too large.");
        }
        int expected=verb=="list"?total:verb=="updates"?updates:0;
        if(rows.Count!=expected||(verb=="updates"&&rows.Any(x=>x.EffectiveState!="update-available"))||
           (verb=="list"&&(rows.Count(x=>x.EffectiveState=="update-available")!=updates||rows.Count(x=>x.EffectiveState=="unknown")!=unknown)))throw new FormatException("Catalog summary and records disagree.");
        return new(state,total,unknown,updates,rows.AsReadOnly());
    }
    private static bool IsPublicCatalogSource(string source)
    {
        if(Command.SourceUrl(source)==null||!Uri.TryCreate(source,UriKind.Absolute,out var uri)||
            uri.Host is not ("github.com" or "gitlab.com" or "codeberg.org")||!uri.IsDefaultPort)return false;
        var segments=uri.AbsolutePath.Split('/').Skip(1).ToArray();
        return segments.Length==2&&segments.All(x=>x.Length>0&&x.All(c=>char.IsAsciiLetterOrDigit(c)||c is '-' or '_' or '.'));
    }
    public static IEnumerable<AppRow> Filter(IEnumerable<AppRow> rows,string query)
    {
        var words=query.Split(' ',StringSplitOptions.RemoveEmptyEntries).ToList();
        bool portable=words.RemoveAll(x=>x.Equals("portable",StringComparison.OrdinalIgnoreCase))>0;
        bool standard=words.RemoveAll(x=>x.Equals("standard",StringComparison.OrdinalIgnoreCase))>0;
        string filter=string.Join(" ",words);
        return rows.Where(x=>(!portable||x.Portable)&&(!standard||!x.Portable)&&(x.Name.Contains(filter,StringComparison.OrdinalIgnoreCase)||x.Id.Contains(filter,StringComparison.OrdinalIgnoreCase)||(x.SourceUrl?.Contains(filter,StringComparison.OrdinalIgnoreCase)??false))).OrderBy(x=>x.Name,StringComparer.OrdinalIgnoreCase).ThenBy(x=>x.Id,StringComparer.Ordinal);
    }
}
