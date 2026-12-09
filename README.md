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

## Installation

Requires Windows 10/11, Flow Launcher 2.1.0+ and [Updainium](https://github.com/lgg/Updainium). Install the current fork build containing `updainium-cli.exe` next to `updainium.exe`, with the complete Windows API v1 contract.

Download the tested ZIP from the latest successful [Actions build](https://github.com/lgg/Flow.Launcher.Plugin.Updainium/actions/workflows/build.yml) artifact, extract the outer Actions archive, and use `pm install <local plugin ZIP path>` in Flow Launcher. Restart Flow Launcher if prompted. [Releases](https://github.com/lgg/Flow.Launcher.Plugin.Updainium/releases) are available when published.

In Flow Launcher Settings → Plugins → Updainium, leave the single CLI path field empty for automatic discovery of a verified registered installation. For a portable or unregistered copy, select its `updainium-cli.exe`. The adjacent GUI is required; keep the entire distribution together. Run `upd status` to verify.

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

Typing never starts CLI commands. A timed-out process is not considered stopped until its outstanding call has returned; the launcher stays responsive and prevents overlapping requests. Select a result to dispatch an action or load data. One catalog snapshot is shared between list, review and other filtered commands for 60 seconds; explicit Reload reads fresh data. Selected application IDs are revalidated against the current catalog before dispatch. Switching commands never forces Flow back to an old query. Interactive commands and errors invalidate cached results. Updainium remains responsible for confirming installation and catalog changes.

## Compatibility

The plugin implements the actual [external integration API v1](https://github.com/lgg/Updainium/blob/a4605cf35abe69c0e2f2edfd6231a22ff7f35ef1/docs/external-integration.md), using capabilities, state, updateState, stale, counts and stable catalog IDs. See [integration details](docs/integration.md).

All commands require the complete current CLI contract; no direct GUI invocation or alternate command transport is implemented. Installed and portable Updainium copies currently share a single-instance identity: close another copy before issuing interactive commands to the selected installation. No private catalog files or credentials are read.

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
