# Installing GlucoWin

**English** · [Español](INSTALLATION.es.md) · [← README](../README.md)

How to download, install, run and uninstall GlucoWin. Before you open a downloaded file, you can [verify it](VERIFY_DOWNLOAD.md).

**Requirements:** Windows 10 or 11. Nothing else to install: GlucoWin uses .NET Framework 4.8, which is already part of Windows. No administrator rights needed.

## Download

Download **`GlucoWin.exe`** from the [Releases page](https://github.com/marhgilbm/GlucoWin/releases) ([latest version](https://github.com/marhgilbm/GlucoWin/releases/latest)).

> ⚠ **GlucoWin is not code-signed.** Windows SmartScreen or your antivirus may warn you when you download or open it. See [If Windows or your antivirus warns you](#if-windows-or-your-antivirus-warns-you) before allowing it.

### If your browser blocks the download

Chrome, Edge and other Chromium-based browsers may stop the download because GlucoWin "isn't commonly downloaded". The wording varies a little between browsers.

1. The download list shows a warning that the file isn't commonly downloaded:

   <img src="browser-warning.png" width="456" alt="Browser warning: GlucoWin.exe isn't commonly downloaded. Make sure you trust GlucoWin.exe before you open it.">

2. Click the **⋯** (more options) next to the warning, then click **Keep**. Optionally, click **Report this file as safe** first: each report helps Microsoft learn that GlucoWin is safe, so the warning shows up less for everyone.

   <img src="browser-keep.png" width="257" alt="Download menu with Delete, Keep, Report this file as safe, Learn more and Copy download link">

3. A box asks you to make sure you trust the file. Click the arrow next to **Delete**, then click **Keep anyway**. "Publisher: Unknown" is expected, because GlucoWin isn't code-signed. You can also click **Report this app as safe** here.

   <img src="browser-keep-anyway.png" width="400" alt="Make sure you trust GlucoWin.exe before you open it, with the Delete menu open showing Keep anyway">

The file is then saved to your Downloads folder.

## Install

1. Download **`GlucoWin.exe`** from the [latest release](https://github.com/marhgilbm/GlucoWin/releases/latest). Always download it from this page, not from other websites.
2. Open `GlucoWin.exe`.
3. GlucoWin first shows its **Terms and Conditions** and the Privacy Policy. Read them, tick both boxes and click **Agree & Continue**. Nothing starts until you do.
4. Next, GlucoWin asks **"Install GlucoWin on this PC?"** Click **Yes**. GlucoWin then:
   - copies itself to `%LOCALAPPDATA%\Programs\GlucoWin`;
   - adds shortcuts to the Start menu and the desktop;
   - starts with Windows (shown in *Task Manager → Startup apps*);
   - appears in *Windows Settings → Apps → Installed apps*.

   The installed copy opens by itself. You can delete the `GlucoWin.exe` you downloaded.
5. In **Data source**, choose your service, enter your user and password and click **Save and connect**.

> Clicked **No**? GlucoWin runs from where it is and doesn't ask again. To install it later: **General → Startup → Install on this PC → Install**.

## If Windows or your antivirus warns you

There are two very different kinds of warning. Treat them differently.

**1. "Unknown publisher" warnings: about reputation, not a detection.** Your browser says the file "isn't commonly downloaded", or Windows SmartScreen says "Windows protected your PC". These appear because `GlucoWin.exe` isn't signed with a code-signing certificate and is downloaded by relatively few people. They don't mean anything was found in the file. If you downloaded it from this repository's [Releases page](https://github.com/marhgilbm/GlucoWin/releases/latest) and [checked it](VERIFY_DOWNLOAD.md#check-a-download-before-you-open-it):

- **Browser** (Chrome, Edge and similar): click **Keep**, then **Keep anyway**. See [If your browser blocks the download](#if-your-browser-blocks-the-download), with screenshots.
- **Windows SmartScreen**: click **More info → Run anyway**.

**2. A detection by Microsoft Defender or another antivirus** (for example `Trojan:Win32/Wacatac.H!ml`). Here the antivirus thinks the file may be harmful. Names ending in `!ml` come from machine learning, which often flags new, unsigned programs by mistake, but that can't be assumed for any particular file. So:

1. **Don't run the file**, and don't restore it, allow it or add an exception for it, not even if its checksum matches. A matching checksum only shows it's the file published here, not that the file is safe.
2. **Report it** with the file's SHA-256 (shown in the antivirus's details, or by `Get-FileHash`, see [Verify a download](VERIFY_DOWNLOAD.md)) and the detection name:
   - to the antivirus maker for analysis (Microsoft: [submit a file](https://www.microsoft.com/wdsi/filesubmission); most others have a "submit a sample" form);
   - and here, in a [GitHub issue](https://github.com/marhgilbm/GlucoWin/issues), with only the hash, the detection name and the GlucoWin version; no personal data.
3. **Use it only once that exact file is cleared**: the antivirus maker's analysis says it's clean and the detection is removed. Until then, you can [build GlucoWin yourself](dev/BUILD.md) from the source code.

Never turn off your antivirus, or add a folder-wide exception, for GlucoWin.

The commands to check a file, and what each check proves, are in [Verify a download](VERIFY_DOWNLOAD.md).

## Use it without installing

You can also run GlucoWin straight from the downloaded file, without installing it (a "portable" copy):

1. The first time you open `GlucoWin.exe`, accept the Terms (tick both boxes, then **Agree & Continue**). When it then asks **"Install GlucoWin on this PC?"**, click **No**.
2. Keep `GlucoWin.exe` in any folder you like, for example *Documents* or a USB stick, and open it from there whenever you want to use it.

Good to know:

- **Your settings and history are saved on this PC, not next to `GlucoWin.exe`.** They go in the folder `%APPDATA%\GlucoWin`, the same place an installed copy uses. So if you take GlucoWin on a USB stick to another PC, you'll need to set it up again there.
- **It won't start with Windows unless you set it.** Open GlucoWin and go to **General → Startup → Start when the PC starts**. On a new portable copy that switch may already show on while nothing is registered yet: turn it off and on again so Windows registers this copy. After that, leave `GlucoWin.exe` where it is: if you move or delete it, or unplug the USB stick, Windows can't start it.
- **It doesn't update itself.** Only an installed copy checks for new versions; download a new `GlucoWin.exe` by hand.
- **You can install it later:** **General → Startup → Install on this PC → Install**.

## Uninstall

*Windows Settings → Apps → Installed apps → GlucoWin → Uninstall.* GlucoWin closes by itself and removes its program, shortcuts, startup entry and installed-apps entry.

It then asks whether to also delete your settings, saved passwords and glucose history from this PC. Answer **No** (the default) to keep them in `%APPDATA%\GlucoWin` in case you reinstall, or **Yes** to delete them; deleted data can't be recovered.

---

[← Back to the README](../README.md) · [All guides](../README.md#-documentation-and-help)
