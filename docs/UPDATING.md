# Updating GlucoWin

[← README](../README.md)

How GlucoWin updates itself, how to update by hand, what to know before going back to an older version, why your alarm limits may change, and how a GlucoPC installation moves over.

## Update to a new version

**Automatic (installed copies of every GlucoWin version, and GlucoPC 2.6.3 and later):** the first time GlucoWin starts each day, it checks this project's GitHub releases (a GlucoWin left open for days checks again the next time it starts). If there is a new version, it asks you; if you say no, it asks again at the next day's check. Click **Yes** and it downloads the update, checks it, installs it and reopens. You can turn the daily check off, or check right away, in **General → Updates**. A copy you run without installing doesn't check for updates and has no *Updates* section: download new versions by hand.

- **GlucoWin 2.9.0 and later** install an update only when it carries a valid signature made with the maintainer's release key, and its size and SHA-256 checksum match. A release without a signature is only announced, with a link to download it by hand; one whose signature, size or checksum doesn't match is refused and not installed.
- **Older versions** don't have the release key yet, so they update the way they always did: by comparing the SHA-256 checksum published with the release. That catches a damaged download, but not a release replaced by someone who took over the GitHub account. From 2.9.0 on, the signature protects each later update. On an older version you can update by hand instead, with a download you've [checked](VERIFY_DOWNLOAD.md#check-a-download-before-you-open-it).

**By hand:**

1. Download the new `GlucoWin.exe`, [check it](VERIFY_DOWNLOAD.md#check-a-download-before-you-open-it) and open it. You don't need to close GlucoWin first.
2. GlucoWin asks **"A new version of GlucoWin is available… Update now?"** and shows the installed and new version numbers. Click **Yes**.

GlucoWin closes the running copy, replaces the installed version and opens the new one. Your settings, accounts, history and start-up choice are kept. Check the version in **General → About**.

> Opening a `GlucoWin.exe` that is the same version as the installed one (or older) doesn't ask anything: it just opens the installed GlucoWin. GlucoWin never replaces a newer version with an older one.

> **Don't run an older version on the same data.** Versions before 2.10.4 don't know about the newer history and patient records, and could show or add readings to the wrong history. If you must go back, first make a history backup (*General → Data*), and run the older version with a separate data folder. GlucoWin can't stop an older program from ignoring these records.
>
> **Going back from 2.10.9 to 2.10.8:** settings and histories keep working, but 2.10.8 doesn't know two newer settings. A person still waiting for you to choose their patient after *Use the main person's account* would start reading with the copied account straight away, and the PhoneBox widget keys are numbered by position again, so after removing or reordering people a widget could show someone else. 2.10.8 can also lose a LibreLinkUp or Medtrum patient it picked automatically if **People** is saved at the same moment. Before going back, choose the patient of anyone still waiting. Afterwards, check that each LibreLinkUp or Medtrum person shows their own patient, and check each PhoneBox widget.

## What changes when you update to 2.10.15

Nothing to do: your settings, people, history, alarm limits and choices are kept. You'll notice:

- People whose names look alike, or use characters your font can't show, may now carry a short ID such as *#AB* in the window, the sidebar, the overlay, alarm windows and on the **People** page. It's only shown, never added to the name you typed.
- Alarm windows fit your screen with long names and several alarms at once, and stay above the overlay.
- The overlay stays on screen when it grows.
- In the Doctor Visit Report, **Daily patterns (AGP)** has its own **Include data**, unticked to start, and the glossary lists only the terms that report uses.

## Alarm limits after updating to 2.10.14

From 2.10.14 the default *High* and *Very high* alarm limits follow the default target range: **High 180 mg/dL** (10.0 mmol/L, was 250 mg/dL) and **Very high 250 mg/dL** (13.9 mmol/L, was 300 mg/dL). *Very low* (54 mg/dL, 3.0 mmol/L) and *Low* (70 mg/dL, 3.9 mmol/L) are unchanged.

When you update from 2.10.13 or earlier:

- A *High* alarm still at **250 mg/dL** moves to **180**, and a *Very high* alarm still at **300 mg/dL** moves to **250**.
- Any other limit is kept. A limit is also kept if moving it would put *High* at or above *Very high*.
- Earlier versions didn't record whether you had chosen a limit yourself, so a limit you had set to exactly 250 or 300 mg/dL on purpose is moved as well.
- When a limit moves, a notice at the top of the window shows the old and new values once, with **Review alarm settings** and **Got it**.
- Importing a settings file exported from an earlier version follows the same rules.

**After updating, open the Alarms page and check that the limits suit you.** You can still change every limit; limits you change from now on are kept by later updates. Going back to an earlier version doesn't restore the old limits: set them on the *Alarms* page if you want them back.

Alarm limits don't change the reading colours or the statistics: those follow your target range and the fixed very low (under 54 mg/dL) and very high (over 250 mg/dL) bands. See [Alarms](FEATURES.md#alarms) in the feature guide.

## Coming from GlucoPC

Until version 2.7.0 this app was called GlucoPC. If you have GlucoPC 2.5.1 or later installed, you don't need to do anything special:

- **Automatic updates** (GlucoPC 2.6.3 and later) offer GlucoWin like any other update. Click **Yes**.
- **By hand:** download `GlucoWin.exe` and open it, then click **Yes** when it offers to update.

GlucoWin then replaces GlucoPC and moves everything over by itself:

- your settings, accounts, alarms and glucose history, from `%APPDATA%\GlucoPC` to `%APPDATA%\GlucoWin`;
- the program, from `%LOCALAPPDATA%\Programs\GlucoPC` to `%LOCALAPPDATA%\Programs\GlucoWin`;
- the Start menu and desktop shortcuts, the start-with-Windows entry (including a choice you made in Task Manager) and the entry in Windows' installed apps.

GlucoPC disappears from your PC; nothing needs setting up again.

### Updating from GlucoPC 2.5 or earlier (installed with `Instalar.bat`)

These GlucoPC versions used a script installer and can't be closed automatically:

1. Close GlucoPC: right-click its icon next to the Windows clock → **Exit**.
2. Open `GlucoWin.exe`. When it asks to update, click **Yes**.

GlucoWin replaces the old GlucoPC installation, removes the old script files and adds GlucoWin to Windows' installed apps. Your settings and history are moved over, as described in [Coming from GlucoPC](#coming-from-glucopc).

## Project history

**GlucoWin is a fork of [Jaam196/GlucoPC](https://github.com/Jaam196/GlucoPC)**, the original GlucoPC created by Jaam196. All credit for the original app goes to that project. This fork was called GlucoPC too until version 2.8.0, when it was renamed GlucoWin so it isn’t mistaken for the original (see [Coming from GlucoPC](#coming-from-glucopc)).

This fork is maintained separately by [marhgilbm](https://github.com/marhgilbm). It adds security fixes, a built-in installer with automatic updates, a redesigned Dashboard with new charts and statistics, history kept as long as you want, CSV and PDF export, a Filipino translation and more: see **[New in this fork](FEATURES.md#whats-new-in-this-fork)**. The security and installer fixes are also offered back to the original project in [pull request #3](https://github.com/Jaam196/GlucoPC/pull/3).

The downloads in this repository are this fork's own builds. For the original version, see [the original project's releases](https://github.com/Jaam196/GlucoPC/releases).

---

[← Back to the README](../README.md) · [All guides](../README.md#-documentation-and-help)
