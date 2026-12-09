using System.Diagnostics;
using System.IO;
using Microsoft.Win32;
using Updainium.Integration;

namespace Flow.Launcher.Plugin.Updainium;

internal sealed record IntegrationSettings(string GuiPath = "", string CliPath = "");

internal sealed class IntegrationClient
{
    internal static bool ProtocolRegistered()
    {
        using var key = Registry.ClassesRoot.OpenSubKey(@"updainium\shell\open\command");
        return key?.GetValue(null) is string command && !string.IsNullOrWhiteSpace(command);
    }

    internal static string RequireExe(string value)
    {
        if (!Path.IsPathFullyQualified(value) || !value.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || !File.Exists(value))
            throw new InvalidOperationException("Select an existing absolute executable path in plugin settings.");
        return value;
    }

    internal static void Open(IntegrationSettings settings, string link)
    {
        if (string.IsNullOrWhiteSpace(settings.GuiPath))
        {
            if (!ProtocolRegistered()) throw new InvalidOperationException("Updainium protocol is not registered. Install Updainium or select its executable in plugin settings.");
            using var proc = Process.Start(new ProcessStartInfo(link) { UseShellExecute = true });
        }
        else
        {
            var info = new ProcessStartInfo(RequireExe(settings.GuiPath)) { UseShellExecute = false };
            if (link != Command.OpenLink) info.ArgumentList.Add(link);
            using var proc = Process.Start(info) ?? throw new InvalidOperationException("Could not launch Updainium.");
        }
    }

    internal static async Task<string> CliAsync(IntegrationSettings settings, IReadOnlyList<string> args, CancellationToken token)
    {
        if (string.IsNullOrWhiteSpace(settings.CliPath)) throw new InvalidOperationException("No compatible CLI configured. Current Updainium builds support open/add via deep links.");
        var info = new ProcessStartInfo(RequireExe(settings.CliPath)) {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true
        };
        foreach (var arg in args) info.ArgumentList.Add(arg);
        using var process = Process.Start(info) ?? throw new InvalidOperationException("Could not start Updainium CLI.");
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(TimeSpan.FromSeconds(12));
        var ct = deadline.Token;
        try
        {
            var stdout = ReadBounded(process.StandardOutput, 2 * 1024 * 1024, ct);
            var stderr = ReadBounded(process.StandardError, 64 * 1024, ct);
            var exit = process.WaitForExitAsync(ct);
            // A failed reader must terminate the child rather than waiting for its blocked pipe.
            var pending = new List<Task> { stdout, stderr, exit };
            while (pending.Count != 0)
            {
                var finished = await Task.WhenAny(pending).ConfigureAwait(false);
                await finished.ConfigureAwait(false);
                pending.Remove(finished);
            }
            if (process.ExitCode != 0) throw new InvalidOperationException("Updainium CLI returned exit code " + process.ExitCode + ".");
            return await stdout.ConfigureAwait(false);
        }
        catch
        {
            try { if (!process.HasExited) process.Kill(entireProcessTree: true); } catch { }
            throw;
        }
    }

    private static async Task<string> ReadBounded(StreamReader reader,int max,CancellationToken token)
    {
        var buffer = new char[4096];
        var text = new System.Text.StringBuilder();
        int n;
        while ((n = await reader.ReadAsync(buffer.AsMemory(),token).ConfigureAwait(false)) > 0)
        {
            if (text.Length + n > max) throw new FormatException("External command output is too large.");
            text.Append(buffer,0,n);
        }
        return text.ToString();
    }
}
