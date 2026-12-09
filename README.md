<div align="center">
  <img src="docs/assets/logo.svg" width="100" height="100" alt="Updainium launcher plugin">
  <h1>Updainium for Flow Launcher</h1>
  <p><strong>Your apps. Your sources. One shortcut.</strong></p>
  <p>Open, add and manage desktop applications through <a href="https://github.com/lgg/Updainium">Updainium</a>, directly from <a href="https://github.com/Flow-Launcher/Flow.Launcher">Flow Launcher</a>.</p>
  <p>
    <a href="https://github.com/lgg/Flow.Launcher.Plugin.Updainium/releases"><img src="https://img.shields.io/badge/releases-2563eb?style=for-the-badge&logo=github&logoColor=white" alt="Releases"></a>
  </p>
  <p>
    <a href="https://github.com/lgg/Flow.Launcher.Plugin.Updainium/actions/workflows/build.yml"><img src="https://github.com/lgg/Flow.Launcher.Plugin.Updainium/actions/workflows/build.yml/badge.svg" alt="Build and tests"></a>
    <img src="https://img.shields.io/badge/Flow%20Launcher-2.1.0%2B-2563eb" alt="Flow Launcher 2.1.0+">
    <img src="https://img.shields.io/badge/platform-Windows%2010%2F11-0078d4" alt="Windows 10 and 11">
  </p>
  <p><a href="#features">Features</a> · <a href="#installation">Installation</a> · <a href="#commands">Commands</a> · <a href="#compatibility">Compatibility</a> · <a href="#development">Development</a></p>
</div>

---

## Features

- Open Updainium or prefill its native add-source form from Flow Launcher.
- Support registered Windows deep links and an optional explicit executable path for portable installations.
- Native Flow Launcher results and theme-aware settings; no separate window or hard-coded light/dark palette.
- No network calls, installer execution or catalog scanning while typing.
- Asynchronous hand-off with in-flight feedback and duplicate-operation prevention.
- Optional, explicitly configured external CLI adapter for the future versioned JSON interface.
- Updainium remains responsible for source verification, download, asset selection and installation approval.

## Installation

Requires Windows 10/11, Flow Launcher 2.1.0+ and Updainium. Install [Updainium](https://github.com/lgg/Updainium/releases) first.

This repository starts at **0.1.0**. When a tested plugin ZIP is available on [Releases](https://github.com/lgg/Flow.Launcher.Plugin.Updainium/releases), use Flow Launcher `pm install <local ZIP path>` or the published ZIP URL. Until then, build locally using the development instructions below.

For portable Updainium, open Flow Launcher Settings → Plugins → Updainium and select its executable. Leave the CLI field empty unless you have an Updainium build implementing the documented external CLI.

## Commands

| Command | Current behavior |
| --- | --- |
| `upd` / `upd help` | Command menu |
| `upd open` | Open or restore Updainium |
| `upd add <HTTPS URL>` | Open the native add-source form, prefilled |
| `upd install <HTTPS URL>` | Alias for add; installation requires approval in Updainium |
| `upd install owner/repo` | Expand GitHub shorthand and open the add form |
| `upd list [filter]` / `upd search <filter>` | List/search via configured compatible CLI |
| `upd review [filter]` / `upd updates [filter]` | Review available updates via configured compatible CLI |
| `upd update [all|app ID]` | Refresh through configured compatible CLI |
| `upd status` | Explicitly inspect integration status |
| `upd settings` | Instructions for plugin settings |

Queries never execute commands automatically. Select a result to dispatch an action or load data. Current results are refreshed only for their originating query; if you change queries, completion is reported by notification rather than forcing the launcher back to an old query.

## Compatibility

The current Updainium fork (1.6.3, master) accepts `updainium://action/add?url=...` and open deep links. Its frontend handles Add with a nonempty payload. The other parsed deep-link types are not a complete public CLI/API. This plugin does not pretend otherwise: list/review/update require a compatible CLI, and offer an explicit open-app fallback when it is absent.

The optional adapter is an implementation of a **proposed** contract, not a claim that Updainium already provides it. See [integration contract](docs/integration.md) and [Updainium integration issues #2–#6](https://github.com/lgg/Updainium/issues/2). No private catalog files or credentials are read.

## Development

.NET 9 SDK and Windows required for the WPF host project.

```powershell
dotnet run --project tests/Core.Tests/Core.Tests.csproj -c Release
dotnet build src/Plugin/Flow.Launcher.Plugin.Updainium.csproj -c Release
dotnet publish src/Plugin/Flow.Launcher.Plugin.Updainium.csproj -c Release -o package
```

Package the contents of `package/` (not the enclosing directory) into a ZIP. The host API assembly must not be included. The Windows build workflow validates the manifest and package. See [manual verification](docs/testing.md).

## Credits

Thanks to [livrasand](https://github.com/livrasand) for [Updainium](https://github.com/livrasand/Updainium), and the [Flow Launcher](https://github.com/Flow-Launcher/Flow.Launcher) contributors. This is an independent integration, not an official Updainium component. Its UX follows the lessons from [GitHub Plugin Manager](https://github.com/lgg/Flow.Launcher.Plugin.GitHubPluginManager).
