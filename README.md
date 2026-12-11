<div align="center">
  <img src="docs/assets/logo.svg" width="100" height="100" alt="Updainium launcher plugin">
  <h1>Updainium for Flow Launcher</h1>
  <p><strong>Your apps. Your sources. One shortcut.</strong></p>
  <p>Manage desktop application sources through <a href="https://github.com/lgg/Updainium">Updainium</a>, directly from <a href="https://github.com/Flow-Launcher/Flow.Launcher">Flow Launcher</a>.</p>
  <p>
    <a href="https://github.com/lgg/Flow.Launcher.Plugin.Updainium/releases/latest/download/Flow.Launcher.Plugin.Updainium.zip"><img src="https://img.shields.io/badge/DOWNLOAD-2563eb?style=for-the-badge&logo=github&logoColor=white" alt="Download latest release"></a>
  </p>
  <p>
    <a href="https://github.com/lgg/Flow.Launcher.Plugin.Updainium/releases/latest"><img src="https://img.shields.io/github/v/release/lgg/Flow.Launcher.Plugin.Updainium?color=2563eb" alt="Latest release"></a>
    <a href="https://github.com/lgg/Flow.Launcher.Plugin.Updainium/actions/workflows/build.yml"><img src="https://img.shields.io/github/actions/workflow/status/lgg/Flow.Launcher.Plugin.Updainium/build.yml?branch=master&amp;label=CI&amp;logo=github&amp;logoColor=white" alt="CI status"></a>
    <a href="LICENSE"><img src="https://img.shields.io/badge/license-MIT-2563eb" alt="MIT License"></a>
    <img src="https://img.shields.io/badge/Flow%20Launcher-2.1.4%2B-2563eb" alt="Flow Launcher 2.1.4 or later">
    <img src="https://img.shields.io/badge/platform-Windows%2010%2F11-0078d4" alt="Windows 10 and 11">
  </p>
  <p>
    <a href="#features">Features</a> ·
    <a href="#commands">Commands</a> ·
    <a href="#installation">Installation</a> ·
    <a href="#compatibility">Compatibility</a> ·
    <a href="#development">Development</a>
  </p>
</div>

---

<div align="center">
  <p><a id="quick-installation"></a><strong>Quick installation</strong></p>
  <p>Requires <a href="https://github.com/lgg/Updainium">Updainium</a> 1.7.0+ with Windows API v1.</p>
  <p>Open Flow Launcher, paste the command below and select the install result.</p>
</div>

```text
pm install https://github.com/lgg/Flow.Launcher.Plugin.Updainium/releases/latest/download/Flow.Launcher.Plugin.Updainium.zip
```

<p align="center">For easier installation and updates, we recommend <a href="https://github.com/lgg/Flow.Launcher.Plugin.GitHubPluginManager">GitHub Plugin Manager</a>. With the manager installed, run:</p>

```text
ghpm install lgg/Flow.Launcher.Plugin.Updainium
```

---

<h2 align="center">Features</h2>

<table width="100%">
  <thead>
    <tr>
      <th width="300">Feature</th>
      <th width="740">What you can do</th>
    </tr>
  </thead>
  <tbody>
    <tr>
      <td><strong>Native integration</strong></td>
      <td>Connect through Updainium API v1 and automatically discover the adjacent Windows CLI.</td>
    </tr>
    <tr>
      <td><strong>Installed and portable apps</strong></td>
      <td>Select a trusted installed or portable Updainium copy.</td>
    </tr>
    <tr>
      <td><strong>Catalog and updates</strong></td>
      <td>List and search tracked applications, filter sources and review confirmed updates.</td>
    </tr>
    <tr>
      <td><strong>Application actions</strong></td>
      <td>Open, add, check updates, review, launch and remove through Updainium; no unattended installs or uninstalls.</td>
    </tr>
    <tr>
      <td><strong>Native interface</strong></td>
      <td>Use Flow Launcher light/dark themes and responsive asynchronous actions with timeout recovery.</td>
    </tr>
    <tr>
      <td><strong>Cached results</strong></td>
      <td>Filter catalog results without repeatedly starting processes; distinguish missing and stale statuses.</td>
    </tr>
  </tbody>
</table>

---

<h2 align="center">Commands</h2>

<table width="100%">
  <thead>
    <tr>
      <th width="480">Command</th>
      <th width="560">Action</th>
    </tr>
  </thead>
  <tbody>
    <tr>
      <td><code>upd</code> / <code>upd help</code></td>
      <td>Command menu</td>
    </tr>
    <tr>
      <td><code>upd open</code></td>
      <td>Open or restore Updainium</td>
    </tr>
    <tr>
      <td><code>upd add</code></td>
      <td>Open native add form (API v1)</td>
    </tr>
    <tr>
      <td><code>upd install owner/repo</code> / <code>upd add HTTPS_URL</code></td>
      <td>Prefill native add form</td>
    </tr>
    <tr>
      <td><code>upd list [filter]</code> / <code>upd search [filter]</code></td>
      <td>Browse cached catalog; select Load/Reload to read it</td>
    </tr>
    <tr>
      <td><code>upd list portable</code> / <code>upd list standard</code></td>
      <td>Filter installation type</td>
    </tr>
    <tr>
      <td><code>upd review [filter]</code> / <code>upd updates [filter]</code></td>
      <td>List confirmed updates; select an app to review</td>
    </tr>
    <tr>
      <td><code>upd review all</code></td>
      <td>Open native updates view</td>
    </tr>
    <tr>
      <td><code>upd update</code> / <code>upd update all</code></td>
      <td>Request refresh of all tracked apps</td>
    </tr>
    <tr>
      <td><code>upd update &lt;filter&gt;</code></td>
      <td>Pick an app to refresh</td>
    </tr>
    <tr>
      <td><code>upd launch [filter]</code> / <code>upd remove [filter]</code></td>
      <td>Pick an app; confirmation in Updainium</td>
    </tr>
    <tr>
      <td><code>upd library</code> / <code>upd appsettings</code></td>
      <td>Native library or settings</td>
    </tr>
    <tr>
      <td><code>upd appsearch [query]</code></td>
      <td>Open native Updainium search</td>
    </tr>
    <tr>
      <td><code>upd protocol</code></td>
      <td>Inspect URL protocol registration; explicitly register/repair if desired</td>
    </tr>
    <tr>
      <td><code>upd status</code> / <code>upd settings</code></td>
      <td>Integration status / open Flow settings</td>
    </tr>
  </tbody>
</table>

Typing never starts CLI commands; select a result to run an action. Catalog results are cached for 60 seconds; use Reload for fresh data. Operations cannot overlap, and Updainium confirms installation and catalog changes. Protocol registration requires explicit approval. See [integration details](docs/integration.md) for process handling and safeguards.

---

<h2 align="center">Installation</h2>

**Requirements:** Windows 10/11, Flow Launcher **2.1.4+** and [Updainium](https://github.com/lgg/Updainium) **1.7.0+** (stable build with Windows API v1).

1. Download the [latest plugin ZIP](https://github.com/lgg/Flow.Launcher.Plugin.Updainium/releases/latest/download/Flow.Launcher.Plugin.Updainium.zip).
2. Keep the ZIP intact and open Flow Launcher.
3. Enter `pm install` followed by the ZIP's local path, then select the install result. Restart Flow Launcher if prompted.

Alternatively, use either command in [Quick installation](#quick-installation).

### Configuration

Open **Flow Launcher Settings → Plugins → Updainium**.

- **Installed copy:** leave the CLI path empty for automatic discovery.
- **Portable or unregistered copy:** select `updainium-cli.exe` manually.

Keep `updainium-cli.exe` and `updainium.exe` together in the original distribution. Run `upd status` to verify the connection.

---

<h2 align="center">Compatibility</h2>

- Requires the complete [Updainium Windows API v1](https://github.com/lgg/Updainium/blob/2138c52cef3759fae8209bef1c6dbacc210b5970/docs/external-integration.md) contract and the schema-1 marker for portable copies.
- Installed and portable copies share a single-instance identity. Close the other copy before using the selected installation.
- Uses Flow Launcher SDK 5.3.2 and .NET 9. No private catalog files or credentials are read.

See [integration details](docs/integration.md) for the full contract and verified source revision.

---

<h2 align="center">Development</h2>

**Requirements:** Windows and .NET 9 SDK.

```powershell
dotnet run --project tests/Core.Tests/Core.Tests.csproj -c Release
dotnet run --project tests/Host.Tests/Host.Tests.csproj -c Release
dotnet publish src/Plugin/Flow.Launcher.Plugin.Updainium.csproj -c Release -o package
```

- **Packaging:** ZIP the contents of `package/`, excluding the host API assembly.
- **Releases:** CI validates the manifest, runs regression tests and publishes the verified ZIP and SHA-256 checksum on a successful master version bump.

See [manual Windows verification](docs/testing.md).

---

<h2 align="center">Credits &amp; license</h2>

Thanks to [livrasand](https://github.com/livrasand) for [Updainium](https://github.com/livrasand/Updainium), and the [Flow Launcher](https://github.com/Flow-Launcher/Flow.Launcher) contributors. This is an independent integration. The UX follows lessons from [GitHub Plugin Manager](https://github.com/lgg/Flow.Launcher.Plugin.GitHubPluginManager).

This plugin is licensed under the [MIT License](LICENSE). Updainium itself retains its own GPL-3.0 license.

