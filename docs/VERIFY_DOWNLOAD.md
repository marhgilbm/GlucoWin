# Verifying a GlucoWin download

**English** · [Español](VERIFY_DOWNLOAD.es.md) · [← README](../README.md)

The only official source of `GlucoWin.exe` is this repository's [Releases page](https://github.com/marhgilbm/GlucoWin/releases). The website's download button leads to the same file. These checks show whether the file you have is the one published there.

## Check a download before you open it

1. Download it only from this repository's [Releases page](https://github.com/marhgilbm/GlucoWin/releases/latest), never from other websites.
2. Compare its SHA-256 checksum with the one listed in the release. In PowerShell:

   ```powershell
   Get-FileHash "$env:USERPROFILE\Downloads\GlucoWin.exe"
   ```

   The long code must match the release's checksum (upper or lower case doesn't matter). If it doesn't, delete the file.
3. For a stronger check, confirm GitHub built it from this repository's code, with the [GitHub CLI](https://cli.github.com):

   ```powershell
   gh attestation verify "$env:USERPROFILE\Downloads\GlucoWin.exe" --repo marhgilbm/GlucoWin --signer-workflow marhgilbm/GlucoWin/.github/workflows/release.yml
   ```

   It should report a verified attestation made by `.github/workflows/release.yml`.
4. Or skip the download and [build it yourself](dev/BUILD.md).

## What each check proves, and what it doesn't

| Check | Shows | Doesn't show |
|---|---|---|
| **SHA-256 checksum** (listed in each release) | The file is exactly the one published in that release: not damaged or swapped on the way to you. | Who made it, or that it's safe. The checksum is published on the same page, by the same account, as the file. |
| **Build attestation** (GitHub) | The file was built on GitHub's servers by this repository's release workflow, from a specific commit. | That the code in that commit is harmless. It relies on GitHub and on the GitHub account. |
| **Signed update manifest** (automatic updates) | An update was approved with the maintainer's release key, which is kept off GitHub. GlucoWin checks it with the public key built into the copy you already have. | Anything about your **first** download: that copy brings the key with it, so check it as above. It also can't protect you if the release key itself is ever stolen. |
| **Code-signing certificate** (Authenticode) | Would show a verified publisher in Windows. **GlucoWin doesn't have one**: the `.exe` isn't Authenticode-signed. | Even when present, a publisher certificate doesn't prove the program is harmless. |

None of these on its own proves a file has no malware.

## Signed updates

Automatic updates are checked by the copy you already have, before anything is installed:

- **GlucoWin 2.9.0 and later** install an update only when it carries a valid signature made with the maintainer's release key, and its size and SHA-256 checksum match. A release without a signature is only announced, with a link to download it by hand; one whose signature, size or checksum doesn't match is refused and not installed.
- **Older versions** don't have the release key yet, so they update the way they always did: by comparing the SHA-256 checksum published with the release. That catches a damaged download, but not a release replaced by someone who took over the GitHub account. From 2.9.0 on, the signature protects each later update. On an older version you can update by hand instead, with a download you've [checked](#check-a-download-before-you-open-it).

Details of automatic and manual updates are in [Updating](UPDATING.md).

## If a check fails

- **The checksum doesn't match:** delete the file without opening it and download it again from the Releases page. If it still doesn't match, report it in a [GitHub issue](https://github.com/marhgilbm/GlucoWin/issues) with only the GlucoWin version and the two checksums.
- **The attestation can't be verified:** don't open the file. Check that you typed the command exactly, then report it the same way.
- **Your antivirus detects the file:** don't run, restore or allow it, whatever the checks say. See [If Windows or your antivirus warns you](INSTALLATION.md#if-windows-or-your-antivirus-warns-you).
- **You'd rather not trust any download:** [build GlucoWin yourself](dev/BUILD.md).

## VirusTotal URL scan

🛡 **VirusTotal URL scan:** [results for the download link](https://www.virustotal.com/gui/url/982c63a9b2019b0c5ac760a0152c655925a63990c08851aa5cc486e4e2fd50a6/detection). This is a scan of the **link** (URL), as it was on the scan's date, not of a particular file, and a new release is a new file. To check the file you have, search its SHA-256 or upload it at [virustotal.com](https://www.virustotal.com).

---

[← Back to the README](../README.md) · [All guides](../README.md#-documentation-and-help)
