# Integration contract

Audited current fork implementation: [a4605cf](https://github.com/lgg/Updainium/tree/a4605cf35abe69c0e2f2edfd6231a22ff7f35ef1), including native CLI, portable marker and catalog projection.

## CLI
- capabilities --json: API version 1, appVersion, scheme updainium, all current read-only and interactive verbs, directExecutable, portable, requiresConfirmation (launch/remove). Incomplete or incompatible implementations are rejected.
- list/status --json: state, counts and apps. list includes all entries; review filters confirmed updates from that same snapshot. status includes counts with empty apps. Required versions and lastCheckedAt may be null; optional sourceUrl is restricted to public simple repository URLs. Stale entries have unknown status.
- Interactive commands: open, library, add [URL], refresh --all/--id ID, review --all/--id ID, launch/remove --id ID, settings. Exit zero means OS handoff, not GUI completion.
- Select the CLI or discover its location from a verified registered GUI. Both executables must be adjacent; the CLI resolves its own GUI and portable data directory. Clear inherited UPDAINIUM_CONFIG_DIR and UPDAINIUM_GUI overrides. No private settings reads, protocol writes or alternate dispatch mechanism.

## Lifecycle
Queries do no process or network I/O. Explicit actions run off the UI thread, with one operation lease, per-process 10-second and overall 25-second deadlines, bounded output and cancellation. The lease remains held until the worker and CLI stop; an indefinitely blocked system call must return (or Flow must be restarted) before another dispatch is allowed. Only the CLI is terminated on timeout, not the user-owned GUI. Expired and obsolete result callbacks cannot dispatch; current application identity is checked again by reading the catalog before an ID-based action. The GUI remains responsible for confirming actions. Installed and portable copies share the upstream single-instance identity; close the other copy before dispatching.

One 60-second catalog snapshot serves every filtered command; reload, forced requery, interactive operations and errors invalidate it. Notifications and result publications are scoped to current settings and query. Native Flow profile settings contain only the selected CLI path and are written atomically; unreadable settings fail closed until explicitly repaired.
