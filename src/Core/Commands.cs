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
        return new(verb switch { "install" => "add", "search" => "list", "updates" => "review", _ => verb }, arg);
    }

    public static string? SourceUrl(string input)
    {
        if (input.Length > 2048 || input.Any(char.IsControl)) return null;
        if (Regex.IsMatch(input, @"^[A-Za-z0-9][A-Za-z0-9_.-]*/[A-Za-z0-9][A-Za-z0-9_.-]*$"))
            input = "https://github.com/" + input;
        if (!Uri.TryCreate(input, UriKind.Absolute, out var url) || url.Scheme != "https" ||
            url.Host.Length == 0 || !string.IsNullOrEmpty(url.UserInfo) || !string.IsNullOrEmpty(url.Fragment) ||
            !string.IsNullOrEmpty(url.Query) || url.AbsolutePath == "/") return null;
        return url.AbsoluteUri;
    }

    public static string AddLink(string input)
    {
        var url = SourceUrl(input) ?? throw new ArgumentException("Enter a public HTTPS repository URL or owner/repo.");
        return "updainium://action/add?url=" + Uri.EscapeDataString(url);
    }

    public const string OpenLink = "updainium://action/";
}

public sealed record AppRow(string Id, string Name, string? InstalledVersion, string? LatestVersion, bool? UpdateAvailable, bool? Portable);

public static class Contract
{
    public static JsonDocument Read(string json)
    {
        var document = JsonDocument.Parse(json);
        if (document.RootElement.ValueKind == JsonValueKind.Object &&
            document.RootElement.TryGetProperty("apiVersion", out var version) &&
            version.ValueKind == JsonValueKind.Number && version.TryGetInt32(out int n) && n == 1) return document;
        document.Dispose();
        throw new FormatException("Unsupported external interface version.");
    }

    public static IReadOnlyList<AppRow> Apps(string json)
    {
        using var doc = Read(json);
        if (!doc.RootElement.TryGetProperty("apps", out var apps) || apps.ValueKind != JsonValueKind.Array)
            throw new FormatException("Invalid application list.");
        var rows = new List<AppRow>();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var row in apps.EnumerateArray())
        {
            if (row.ValueKind != JsonValueKind.Object) throw new FormatException("Invalid application record.");
            string? id = String(row,"id"), name = String(row,"name");
            if (string.IsNullOrWhiteSpace(id) || id.Length > 256 || id.StartsWith('-') || id.Any(char.IsControl) ||
                string.IsNullOrWhiteSpace(name) || !ids.Add(id)) throw new FormatException("Invalid or duplicate application ID.");
            rows.Add(new(id, name, String(row,"installedVersion"), String(row,"latestVersion"),
                Bool(row,"updateAvailable"), Bool(row,"portable")));
            if (rows.Count > 10000) throw new FormatException("Application list is too large.");
        }
        return rows;
    }
    private static string? String(JsonElement row,string key) =>
        row.TryGetProperty(key,out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
    private static bool? Bool(JsonElement row,string key) =>
        row.TryGetProperty(key,out var v) && v.ValueKind is JsonValueKind.True or JsonValueKind.False ? v.GetBoolean() : null;

    public static IEnumerable<AppRow> Filter(IEnumerable<AppRow> rows,string query) =>
        rows.Where(x => x.Name.Contains(query,StringComparison.OrdinalIgnoreCase) || x.Id.Contains(query,StringComparison.OrdinalIgnoreCase))
            .OrderBy(x => x.Name,StringComparer.OrdinalIgnoreCase).Take(100);
}
