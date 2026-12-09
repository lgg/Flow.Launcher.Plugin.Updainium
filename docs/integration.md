# Integration contract

## Current compatibility
Updainium master 1.6.3 implements a Tauri deep-link parser and single-instance activation; its frontend handles only nonempty Add. The canonical link used here is updainium://action/add?url=<percent-encoded HTTPS URL>. A nonempty authority and /add path match the existing parser. Opening uses updainium://action/. Portable direct launch forwards the link as a separate argument; registration and cold-start behavior require Windows verification.

## Proposed CLI v1 (explicit opt-in)
Configure a trusted CLI executable in plugin settings only if that build implements the following:
- status --json: JSON object with apiVersion: 1.
- list --json / updates --json: object with apiVersion: 1 and apps array. Stable unique id and name are required; installedVersion, latestVersion, updateAvailable and portable may be null/absent. updates returns available/eligible updates only.
- refresh --all / refresh --id ID: explicitly requested refresh, exit zero means accepted, not installed.
- review --id ID: opens native review UI, exit zero means accepted.
- JSON stdout only; diagnostics stderr; nonzero exit means failure. No credentials in outputs. Read commands must not activate GUI or fetch network data.
The plugin does not assume this exists in the current fork. It validates contract version before use. Updainium owns confirmation and installation. Contract evolution is tracked in the fork's issues #2–#6.

## Host behavior
Only selection triggers I/O. Query generation is local and cheap. One request at a time, bounded CLI timeout and output, no shell interpolation, result updates scoped to the originating Flow query/token; switched queries get completion notifications. No direct read of Updainium's settings or private catalog.
