# Still - Focus Timer

<img src="still-icon.png" alt="Still hourglass icon" width="80" height="80">

A small native Windows productivity app with a Windows XP-style interface. Everything runs locally. No account, network service, subscription, or additional download is needed.

## Use

Build with `build.ps1`, then open `artifacts\build\Still.exe`. To create Desktop and Start-menu shortcuts, run `install.ps1 -InstallDirectory <your-install-folder>`.

Click **?** (or press F1) for instructions. Use the **Dark** checkbox at the top to switch themes; your choice is saved. The main screens keep explanatory text to a minimum.

1. Choose **Entire computer** for a break covering all displays, or **Selected programs** to pause distracting applications while your other work stays accessible.
2. In selected-program mode, use **Choose programs...** to select running applications or browse to an executable. Windows security tools are excluded.
3. Start with the daily minimum, initially **10 minutes**. You can choose longer sessions. Timers shorter than your current level are rejected.
4. Optionally write what you will do instead. Press **Start timer** and confirm the five-second countdown.

Your programs stay open. For selected-program mode, the overlay appears when a chosen program has focus. **Switch to a work program** minimizes the distracting window.

The **Practice plan** tab shows the schedule: 10 -> 15 -> 20 -> 30 -> 45 -> 60 minutes. Each level requires five completed days; the next minimum applies the following day. At most one day is earned per calendar date. Early exits earn no day; extra sessions cannot speed up advancement. Missing a day pauses progress without erasing it. Clearing the history does not clear the practice plan.

The schedule is an app design choice, not a medically established progression. See [RESEARCH.md](RESEARCH.md) for evidence, sources, and limitations.

## Ending and recovering

Timers release automatically at the saved deadline, including after sleep or reopening. Closing the main window during a timer sends it to the notification area. Double-click the hourglass there to reopen it.

**End early...** remains available. It requires a ten-second wait and a reason of at least eight characters. This does not earn a practice day. Windows security controls remain available.

Practice credit needs the current minimum of observed app runtime in a completed session. Sleeping, closing the app, or advancing the system clock cannot supply those minutes. An interrupted session can therefore finish and unlock normally without earning a practice day. Use an uninterrupted session for reliable credit.

In Options, **Resume running timers when I sign in to Windows** registers Still at sign-in only while a timer is active. It removes that startup entry when the timer ends. Idle sessions do not register startup. The lock-screen preview closes with Esc and starts no timer.

Still is a self-managed soft lock. A person who controls the computer can deliberately circumvent it with Windows tools or file changes. It prevents small-timer shortcuts in the normal app; it does not promise tamper-proof enforcement.

## Files

- App: `Still.exe` in your chosen installation folder, or `artifacts\build` after building.
- Source: `src`, with automated checks in `tests`.
- Settings, practice progress, history, and saved session: `%LOCALAPPDATA%\Still\state.json`, with an automatic backup.
- No browser history, browsing contents, screenshots, or network activity are collected.

To remove Still, end any active session and exit using its tray menu, remove its Desktop and Start-menu shortcuts, and delete its installation folder. Saved user data is separate. Do not delete it if you want to retain earned progress.

## Build and verify

Windows 10/11 with the .NET Framework 4.x compiler. The XP styling is visual; Windows XP itself is not a supported target.

Run `build.ps1` in PowerShell. Outputs go to `artifacts\build`. No package restore or SDK download is required.

The icon is already included. Regenerating it with `make-icon.py` is optional and requires Python with Pillow. The app itself has no Python dependency.

Run `artifacts\build\Still.Tests.exe artifacts\core-tests` for timer, storage, and progression checks. Run `artifacts\build\Still.IntegrationTests.exe artifacts\integration-tests` for off-screen selected-program and multi-display enforcement checks. These tests use isolated state and do not start a real PC lock.

The `--smoke-test --data-dir <isolated-folder> --screenshots <output-folder>` option renders off-screen UI checks with isolated state. It does not disable the production progression rules or change normal user state.

## Safety and performance

See [AUDIT.md](AUDIT.md) for the code review, measured resource use, tests, and remaining limits. The app runs with your normal Windows privileges, has no network client, and leaves Windows security controls accessible. It is not digitally signed or independently certified.

Version 1.0.2 adds a dedicated [security review](SECURITY-REVIEW.md) and [security policy](SECURITY.md). The installer requires a dedicated local folder, checks its ancestors, and grants access only to your account, SYSTEM, and Administrators. Installation paths containing junctions or symlinks are refused. Saved data receives the same private permissions; test-mode paths cannot overlap real user data. Untrusted saved strings, arrays, and nesting are bounded. Run `tests\InstallSecurityTests.ps1` on Windows with a writable D: drive for isolated installer-permission tests.

History keeps the most recent 1,000 sessions; lifetime practice progress is stored separately. Corrupt settings are checked before overlays are created. Unexpected UI errors release the overlays and stop automatic startup for that failed run. A monotonic elapsed-time limit prevents a backward system-clock adjustment from indefinitely prolonging a running timer.

To check UI-error cleanup in isolation, run `artifacts\build\Still.IntegrationTests.exe --crash-probe artifacts\crash-test`. Like the other tests, this uses off-screen passive windows and never locks your real desktop.
