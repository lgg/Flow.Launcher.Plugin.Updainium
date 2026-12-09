# Windows smoke test

After automated build and core checks pass, install the resulting ZIP in Flow Launcher 2.1+ and test:
1. Switch Flow Launcher between light and dark themes with settings open; confirm foreground, text box, caret, buttons and result icon remain legible.
2. Open upd, type partial commands, change keyword, clear query; no child process or network request should start.
3. Select open/add with Updainium closed, in tray, minimized and visible. Confirm one instance and a prefilled URL. Test Unicode and spaces; malformed/credential-bearing URLs must be rejected.
4. Configure a portable GUI executable, repeat; if unregistered cold launch cannot consume a URL, record the upstream gap.
5. Without a CLI, list/review/update explain compatibility and offer native fallback. With a trusted compatible CLI, test status, list/filter, review and refresh; verify no auto-install.
6. Rapidly press Enter and switch queries during a slow command. Confirm only one dispatch, no stale result replacement, meaningful notification, no freeze. Test missing executables, failing CLI, huge output and timeout. Verify Flow Launcher stays responsive and can retry when the prior operation ends.
7. Restart Flow and verify paths persist; remove paths and verify protocol mode returns.

No actual desktop smoke test is implied by passing the build workflow.
