<div align="center">
  <img src="docs/assets/logo.svg" width="100" height="100" alt="Updainium launcher plugin">
  <h1>Updainium for Flow Launcher</h1>
  <p><strong>Your apps. Your sources. One shortcut.</strong></p>
  <p>Manage desktop application sources through <a href="https://github.com/lgg/Updainium">Updainium</a>, directly from <a href="https://github.com/Flow-Launcher/Flow.Launcher">Flow Launcher</a>.</p>
  <p><a href="https://github.com/lgg/Flow.Launcher.Plugin.Updainium/actions/workflows/build.yml"><img src="https://github.com/lgg/Flow.Launcher.Plugin.Updainium/actions/workflows/build.yml/badge.svg" alt="Build and tests"></a> <img src="https://img.shields.io/badge/Flow%20Launcher-2.1.0%2B-2563eb" alt="Flow Launcher 2.1.0+"> <img src="https://img.shields.io/badge/platform-Windows%2010%2F11-0078d4" alt="Windows 10 and 11"></p>
  <p><a href="#features">Features</a> · <a href="#installation">Installation</a> · <a href="#commands">Commands</a> · <a href="#compatibility">Compatibility</a> · <a href="#development">Development</a></p>
</div>

---

## Features

- Native Updainium API v1 integration, with automatic discovery of the adjacent Windows CLI.
- Installed and portable copies; select a specific trusted installation in plugin settings.
- List/search tracked applications, filter portable/standard sources and review confirmed updates.
- Open, add, check updates, review, launch and remove through Updainium's own interface. No unattended installations or uninstalls.
- Native light/dark Flow Launcher resources, responsive queries, explicit asynchronous operations, bounded process I/O, safe timeout recovery and stale-query protection.
- Cached catalog results can be filtered without repeatedly spawning processes; missing and stale statuses remain distinct.
- Legacy open/add URL compatibility for builds without the CLI.

## Installation

Requires Windows 10/11, Flow Launcher 2.1.0+ and [Updainium](https://github.com/lgg/Updainium). To use full functionality, install a fork build containing `updainium-cli.exe` next to `updainium.exe`. The plugin targets the API v1 implementation in the fork's portable-management branch; old master builds do not yet provide it.

Download the tested ZIP from the latest successful [Actions build](https://github.com/lgg/Flow.Launcher.Plugin.Updainium/actions/workflows/build.yml) artifact, extract the outer Actions archive, and use `pm install <local plugin ZIP path>` in Flow Launcher. Restart Flow Launcher if prompted. [Releases](https://github.com/lgg/Flow.Launcher.Plugin.Updainium/releases) are available when published.

In Flow Launcher Settings → Plugins → Updainium, leave both executable fields empty for automatic discovery of a verified registered Updainium executable. If the registration cannot be verified, select the executable manually. For a portable copy, select its `updainium.exe`; the plugin discovers the adjacent `updainium-cli.exe`. You may explicitly select the CLI in the same directory. Run `upd status` to verify.

## Commands

| Command | Action |
| --- | --- |
| `upd` / `upd help` | Command menu |
| `upd open` | Open or restore Updainium |
| `upd add` | Open native add form (API v1) |
| `upd install owner/repo` / `upd add HTTPS_URL` | Prefill native add form |
| `upd list [filter]` / `upd search [filter]` | Browse cached catalog; select Load/Reload to read it |
| `upd list portable` / `upd list standard` | Filter installation type |
| `upd review [filter]` / `upd updates [filter]` | List confirmed updates; select an app to review |
| `upd review all` | Open native updates view |
| `upd update` / `upd update all` | Request refresh of all tracked apps |
| `upd update <filter>` | Pick an app to refresh |
| `upd launch [filter]` / `upd remove [filter]` | Pick an app; confirmation in Updainium |
| `upd library` / `upd appsettings` | Native library or settings |
| `upd status` / `upd settings` | Integration status / plugin settings instructions |

Typing never starts CLI commands. A timed-out process is not considered stopped until its outstanding call has returned; the launcher stays responsive and prevents overlapping requests. Select a result to dispatch an action or load data. Successful catalog reads are retained for 60 seconds for local filtering; explicit Reload reads fresh data. Switching commands never forces Flow back to an old query. Refresh, review, add and removal invalidate cached results. Updainium remains responsible for confirming installation and catalog changes.

## Compatibility

The plugin implements the actual [external integration API v1](https://github.com/lgg/Updainium/blob/f19b599664ccdbf783c1c43105c9ceae80a2b7f9/docs/external-integration.md), using capabilities, state, updateState, stale, counts and stable catalog IDs. See [integration details](docs/integration.md).

Older Updainium builds without CLI support can open the GUI and add a nonempty repository URL via legacy deep links (subject to the old build's delivery limitations). Other actions clearly report that the CLI is required. Installed and portable Updainium copies currently share a single-instance identity: close another copy before issuing interactive commands to the selected installation. No private catalog files or credentials are read.

## Development

.NET 9 SDK and Windows required for the WPF plugin and host tests.

```powershell
dotnet run --project tests/Core.Tests/Core.Tests.csproj -c Release
dotnet run --project tests/Host.Tests/Host.Tests.csproj -c Release
dotnet publish src/Plugin/Flow.Launcher.Plugin.Updainium.csproj -c Release -o package
```

Package the contents of `package/`, not the enclosing directory. The host API assembly must not be included. CI validates the manifest, runs core/host/process regression tests and produces the tested ZIP plus SHA-256. See [manual Windows verification](docs/testing.md).

## Credits

Thanks to [livrasand](https://github.com/livrasand) for [Updainium](https://github.com/livrasand/Updainium), and the [Flow Launcher](https://github.com/Flow-Launcher/Flow.Launcher) contributors. This is an independent integration. The UX follows lessons from [GitHub Plugin Manager](https://github.com/lgg/Flow.Launcher.Plugin.GitHubPluginManager).
