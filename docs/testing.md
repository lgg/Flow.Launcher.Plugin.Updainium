# Windows verification

CI runs Core.Tests (actual API v1 fixtures, URL/ID validation, catalog consistency, filter and gate) and Host.Tests (Flow host mock, duplicate dispatch, switching queries, cache invalidation, CLI argument boundaries, timeout/cancellation/overflow, process ownership, late completion recovery, executable discovery, legacy fallback, live WPF theme resources and persistence/corrupt-settings recovery). It packages the plugin and checks version/manifest/ZIP integrity.

Physical smoke tests still required:
1. Install the artifact in Flow Launcher 2.1+, switch light/dark themes with settings open; inspect focus, caret, buttons, icon and scrolling at small window sizes.
2. With no configured executable, run upd status against a registered installed build. Test older open/add fallback; select an extracted portable build with both EXEs and marker and test auto-discovery.
3. Run add with GUI closed, visible, minimized and hidden in tray; confirm one instance, prefilled URL and no automatic install. Test empty add and native settings with API v1.
4. List before first run, with stale/partial catalog and confirmed updates. Check list portable/standard, review, update, launch/remove confirmations. Verify no GUI/network on read-only queries. Confirm app selection uses the real ID.
5. Run installed and portable copies separately; verify dispatch to a different running copy is refused rather than silently targeting the wrong catalog. Test missing/mismatched executables and invalid protocol association.
6. Rapid Enter, typing during operations, query switches, returning to cached results and reloading. Confirm clear feedback and no stale overwrite or UI freeze.
7. Restart Flow; verify selected paths persist per Flow profile. Verify ZIP installs correctly through plugin manager.
