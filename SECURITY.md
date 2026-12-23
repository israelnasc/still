# Security review and reporting

Still is a local, user-controlled focus timer. Its threat model protects ordinary operation and private local data; it does not treat the computer's owner, administrator, or same-user malware as an adversary it can defeat.

The executable is unsigned. No independent audit or certification is claimed. See [AUDIT.md](AUDIT.md) for the earlier safety review. A detailed follow-up security report is included in [SECURITY-REVIEW.md](SECURITY-REVIEW.md).

## Installation requirements

Use a dedicated, local NTFS folder owned by your Windows account, with protected permissions granting access only to that account, SYSTEM, and Administrators. The installer applies these permissions and checks that another account cannot rename or replace the parent folders. It rejects linked installation paths and folders containing unrelated files.

The default installation lives under your own local application-data folder. If a secondary drive has permissive inherited permissions, a private folder directly below that drive's root can avoid unsafe intermediate directories. Do not point the installer at a shared applications folder whose parent can be replaced by another account.

Settings and session files are kept private to the current account, SYSTEM, and Administrators. They remain plaintext to those trusted principals. The app does not upload their contents. Saved data is size-limited and parsed into fixed data contracts with depth, string, array, and field bounds. Linked state paths are refused. Test-mode folders must be separate from production data.

## Reporting a suspected vulnerability

For a non-sensitive issue, open a GitHub issue describing the affected version, observed behavior, and safe reproduction steps. Do not attach personal settings, exit reasons, account tokens, or other sensitive files. No separate private disclosure channel has been configured by this project.
