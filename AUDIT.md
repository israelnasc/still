# Still 1.0.1: safety and performance review

Reviewed 23 December 2026. This is a source review and local functional verification by the app's implementing assistant, not an independent security audit, penetration test, antivirus verdict, or certification.

## Scope and observed behavior

- The app runs as the current user. Its manifest requests `asInvoker`, with no elevated UI access.
- Source inspection found no network client, telemetry, remote update mechanism, subprocess launching, keyboard hook, input-blocking API, process killing, or shutdown/reboot operation.
- Foreground application detection reads process names. The program picker also reads executable paths and product names. It does not read web pages or browsing contents.
- User settings, reminders, selected applications, exit reasons, practice progress, and history stay in the local user profile. JSON is plaintext and accessible to other software running as that user.
- The only startup registration is Still's own per-user Run entry while a session is active and sign-in resume is enabled. Matching is restricted to the exact command owned by this app.
- Existing applications remain open. Selected-program mode may minimize a distracting window when explicitly requested. Windows security and recovery controls remain available.

## Changes made during review

| Finding | Resolution |
| --- | --- |
| Moving the system clock backward could prolong a running lock | Added an independent monotonic elapsed-time limit. Clock movement does not supply observed practice minutes. |
| Saved deadline fields could disagree with the stated duration | Validate the deadline interval before creating any UI overlays. |
| Main-window cleanup depended on a normal FormClosed event | Dispose timers, overlays, tray resources, and owned icon/image resources during disposal as well. |
| WinForms could present its default UI exception dialog with overlays still alive | Let UI exceptions unwind through disposal; then remove Still's owned startup entry and report the failure after overlays are released. |
| History grew without a bound | Retain the latest 1,000 sessions without resetting lifetime practice progress. Restore trimmed records if saving fails. |
| Corrupt history or excessively large state could fail late during UI construction | Validate history and cap state reads at 4 MiB; preserve existing files and attempt the backup. |
| Missing primary state ignored an available backup | Recover a valid backup when the primary file is missing. |
| Idle polling and countdown redraws ran four times per second | Idle polling and overlay countdown redraws now run once per second. Foreground enforcement remains four times per second for responsiveness. Unchanged progress values do not trigger redraws. |
| Short displays could put lock-screen buttons outside the visible area | Keep the panel origin visible and allow scrolling on displays smaller than the panel. |

The existing release-before-persistence behavior is retained: an expired timer releases overlays before saving history, including when a save fails.

## Verification

- Core regression tests cover session deadlines, clock changes, sleep/closed-app credit rules, daily progression, invalid state, backup recovery, atomic saves, bounded history, and rollback after failed writes.
- Integration tests use injected foreground applications and off-screen, non-activating windows for both timer modes, monitor changes, repeated overlay creation/disposal, and GUI-resource bounds.
- A separate test injects an unexpected UI exception and checks that the main form is disposed, all overlays are released, and no orphan forms remain.
- Rendering checks cover the main pages, both themes, help, an active timer, and the lock-screen preview. No real user timer is started by these tests.

## Resource measurement

On the user's Windows PC, an idle visible instance measured approximately **48.4 MiB working set**, **28.7 MiB private memory**, and **0.025% of one CPU core** over **127.4 seconds** during the review. These were measurements of the pre-review build; the revised build reduces idle timer frequency further. This is a point-in-time idle measurement, not a guarantee for every PC or a full active-session benchmark.

## Remaining limits

- The executable is unsigned. Its publisher identity has not been established by an Authenticode certificate.
- This is a self-managed soft lock, not a security boundary against the computer's owner. Stopping the process, editing files, changing startup settings, and other deliberate Windows actions can bypass it.
- The app cannot verify that a person avoided another screen, chose genuinely distracting programs, or followed a clinical treatment plan.
- No long-duration soak test, exhaustive accessibility/high-DPI/hardware matrix, external dependency vulnerability audit, or third-party security certification was performed. It uses Windows and the installed .NET Framework; their security maintenance remains external to this project.
- A saved session interrupted by closing or sleeping can expire normally without earning practice credit; closed-app time does not count toward the observed-runtime requirement.

Passing these checks supports the described behavior. It does not establish that the software is free of all bugs or vulnerabilities.
