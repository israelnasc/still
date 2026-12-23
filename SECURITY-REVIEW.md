# Still 1.0.2: security review

Date: 23 December 2026. Scope: the Windows C# source, executable configuration, installer, installed filesystem permissions, local JSON data, test CLI, foreground-window integration, and recovery behavior. The reviewer is the same assistant that implemented the app. This is not an independent audit or a guarantee of security.

## Threat model

The review considers another unprivileged local Windows account, malformed or unexpectedly large saved data, untrusted executable display metadata, accidental test invocation, unsafe installation locations, and failures during normal operation. Same-user malware, an administrator, a compromised Windows/.NET installation, and a computer owner deliberately bypassing the timer are outside the protection this soft lock provides.

The app has no network service or network client in its source. An idle running-instance socket check found no TCP sockets at the measurement time. It does not execute selected programs, evaluate expressions or scripts, deserialize arbitrary runtime types, load plugins, or accept remote commands.

## Findings and remediation

| ID | Severity | Finding | Status |
| --- | --- | --- | --- |
| SEC-01 | Medium, local | The original application folder and local build checkout inherited Modify rights for Authenticated Users. Another local account could replace its executable before a later launch. Writable intermediate directories could also allow replacement of an otherwise protected child directory. | Fixed for the installed copy and installer. Use a dedicated protected directory; explicitly restrict application and file ACLs to the current account, SYSTEM, and Administrators; inspect ancestor delete/permission rights; refuse linked paths. The app was migrated to D:\Still and its source/build checkout to D:\StillSource, both protected directly below the drive root. The shared Apps and Development directories were left unchanged. |
| SEC-02 | Low, local availability | JSON had an overall read-size limit but lacked explicit reader-depth/string quotas and several metadata field limits. Large or malformed fields could cause later failures or produce state the app could not reopen. Unknown active modes could be interpreted as whole-computer mode. | Fixed. Add parser quotas, bounded fields and app counts, bounded writes that preserve prior state, supported-version checks, and strict active-mode validation. Preserve invalid files and attempt the backup. Display metadata is shortened before use. |
| SEC-03 | Low, accidental data integrity | The development smoke-test switch accepted the production data folder and could run isolated-test behavior against real state. | Fixed. Canonicalize and check both data and capture paths, reject overlap with production data in either direction, reject linked test-directory paths, and write no test error log into an unvalidated directory. A black-box check confirmed refusal with unchanged production-state bytes and no generated captures. |
| SEC-04 | Low, local confidentiality | Session reminders and exit reasons are plaintext, and the existing user-profile inheritance included an additional local sandbox group with read access. | Permissions tightened on Still's own data directory and state files. Only the current account, SYSTEM, and Administrators receive grants. Plaintext remains readable by these trusted principals and by software already running as that user. |
| SEC-05 | Informational, supply chain | The executable has no Authenticode publisher signature. A source review or successful antivirus scan does not authenticate copies obtained elsewhere. | Open. No signing certificate was purchased or configured. Use the project's source or your own build; no signed-release or reproducible-build claim is made. |

No critical or high-severity issue was identified within this review's scope. That is a bounded review result, not proof that none exists.

## Controls checked

- Normal-user execution: `asInvoker`, no elevated UI access, no service or driver installation.
- Executable mitigation flags: NX compatibility, dynamic base/ASLR, and high-entropy VA enabled in the reviewed build. These are configuration checks, not proof of memory safety.
- Fixed `AppState` data-contract deserialization, not a general-purpose object activation mechanism.
- JSON nesting capped at 16; reader string/array quotas of 8,192; field limits including 120-character reminders, 300-character exit reasons, and at most 128 selected programs.
- Maximum 4 MiB state reads and writes, atomic replacement, backup recovery, and retained previous state after failed writes.
- Protected data and application ACLs, exact ownership checks during installation, and rejection of junction/symlink installation paths. Broadly writable parent folders are refused rather than changing permissions on unrelated applications.
- Expired timers release overlays before history persistence. Unexpected UI exceptions unwind and dispose owned overlays before failure reporting.
- Startup mutation is limited to Still's exact per-user Run command. Windows security controls remain available.

## Verification

Cross-account exploitation was not executed using another real login; the permission finding was established through DACL inspection and isolated permission/path tests. The final verification comprises **53 core regression cases**, **13 window-integration checks**, **2 injected-UI-crash checks**, **10 isolated installer-permission checks**, and **1 black-box production/test-isolation check**: **79 functional/security checks**, plus eight UI-rendering views, PE-flag inspection, installed-permission inspection, and a local Defender custom scan of the final executable.

Tests use isolated state and passive off-screen overlays. No real focus session is started. The program-switching lifecycle test performs 40 overlay create/release cycles and checks for orphan windows and growing GUI-resource counts. Parser tests include deep nesting, oversized strings, excessive selected programs, unsupported versions, malformed modes, and oversized writes preserving prior data.

The local Defender scan reported no threats in the executable. This is a point-in-time result from the installed antivirus; it is not a guarantee against malware or undiscovered vulnerabilities. No file was intentionally submitted to a third-party analysis service.

## Limits and follow-up

- The review did not include a second independent reviewer, external penetration testing, an exhaustive parser fuzzer, a long-duration soak test, all Windows hardware/high-DPI/accessibility combinations, or evaluation of Windows/.NET vulnerabilities.
- The private ACLs do not defend against the account owner, same-user malware, or administrators. A process already running under an authorized account can read local plaintext and change that account's files.
- The owner can bypass the soft lock by stopping it, changing files or startup settings, using another device, or deliberately manipulating the environment. Progress is a local habit aid, not an attested record.
- Defender's own operation and Windows/.NET security maintenance remain outside this application's control. Its normal operation has no networking code; the local antivirus is a separate Windows component.
- The public repository does not currently provide a signed release or a private vulnerability-disclosure channel. [SECURITY.md](SECURITY.md) explains the available reporting route.
