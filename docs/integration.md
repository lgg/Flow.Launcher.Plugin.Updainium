# Integration contract

Audited fork master at bbf259cadbae99a60f38627e3b8b884567b811c5 (legacy open/add) and feature/windows-portable-management at f19b599664ccdbf783c1c43105c9ceae80a2b7f9 (actual native CLI). The latter documents API v1 in docs/external-integration.md. The plugin probes capabilities of the installed executable.

## API v1
- capabilities --json: apiVersion, appVersion, scheme, readOnly, interactive, directExecutable. Probe and check the requested verb before dispatch.
- list / updates / status --json: apiVersion, state (ready/partial/missing; error exits nonzero), total, unknown, updateCount, apps. Each app has id, name, installedVersion, latestVersion, updateState, portable, stale, lastCheckedAt and optional sourceUrl. Stale/unknown are never shown as up-to-date. IDs follow upstream ASCII grammar (1–128 characters).
- open, library, add [URL], refresh --all/--id ID, review --all/--id ID, launch --id ID, remove --id ID, settings. No silent installation; exit zero means handed to OS, not completed.
- The GUI and CLI must be from the same directory. The CLI automatically resolves adjacent portable marker/app-data. The plugin clears inherited UPDAINIUM_CONFIG_DIR and explicitly supplies the selected GUI path; it does not read private settings. It refuses to dispatch when another identifiable Updainium copy is running.

## Legacy
When a CLI is not present, open uses existing legacy open behavior and add uses updainium://action/add?url=<percent-encoded HTTPS URL>. A manually configured GUI path is invoked directly; otherwise a recognized registered handler supplies the executable or the registered protocol is opened. Other commands need API v1. Cold start on old builds retains their existing deep-link limitations.

## Host contract
Query generation is local and cheap, and explicit actions run off the UI thread. One operation at a time; per-process 10-second and overall 25-second deadlines, bounded output, cancellation, no shell argument interpolation and no killing GUI descendants. On a pathological blocked OS process-start call the overall deadline frees the UI; a late completion cannot publish results. Result feedback uses the current matching Flow query and token; switched queries get a notification with review action for catalog reads. Catalog results are cached for 60 seconds by settings instance, not across settings changes; interactive catalog actions invalidate them. Native Flow profile settings are written atomically, with legacy settings read only as migration fallback.
