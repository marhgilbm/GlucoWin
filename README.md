<p align="center"><img src="docs/logo.png" width="96" alt="GlucoWin logo"></p>

<h1 align="center">GlucoWin</h1>
<p align="center"><b>Your glucose, always in sight.</b></p>
<p align="center">GlucoWin is a Windows companion for people who use a CGM: your latest reading stays on screen in a small overlay, on top of work, videos and games.</p>
<p align="center">Windows 10 and 11 · Free and open source · <a href="LICENSE">MIT license</a> · Public Beta</p>

## 🧪 Public Beta: known limitations

> [!WARNING]
> **GlucoWin is in Public Beta.** Readings can be delayed or missing, and alerts may fail. Keep using your official CGM app or receiver. Do not rely on GlucoWin for treatment decisions or emergency alerts.

Reports are estimates, not laboratory results, and support is best effort, with no emergency service. Read the [known limitations](docs/KNOWN_LIMITATIONS.md) before you rely on it.

<p align="center"><a href="https://github.com/marhgilbm/GlucoWin/releases/latest/download/GlucoWin.exe"><b>⬇ Download for Windows</b></a> · <a href="https://glucowin.macuha.com/">Website</a> · <a href="https://github.com/marhgilbm/GlucoWin/releases/latest">Release notes</a></p>
<p align="center"><sub>Not Windows code-signed, so Windows may warn you: <a href="#if-windows-or-your-antivirus-warns-you">what to do</a> · <a href="docs/VERIFY_DOWNLOAD.md">check a download</a> · 🛡 <a href="https://www.virustotal.com/gui/url/982c63a9b2019b0c5ac760a0152c655925a63990c08851aa5cc486e4e2fd50a6/detection">VirusTotal URL scan</a></sub></p>

<p align="center"><a href="https://glucowin.macuha.com/"><img src="docs/readme/hero.png" width="640" alt="The GlucoWin Dashboard with the overlay showing 109 mg/dL, falling, and a mini chart"></a></p>

## 📡 Supported data sources

GlucoWin reads your glucose from the service your sensor already uploads to. It doesn't connect to the sensor itself.

| Your sensor or app | Choose in GlucoWin |
|---|---|
| FreeStyle Libre 1, 2, 3 | **LibreLinkUp**, with a LibreLinkUp follower account |
| Dexcom G6, G7, ONE | **Dexcom Share**, with the wearer's own Dexcom account |
| Medtrum | **Medtrum EasyFollow**, with an EasyFollow follower account |
| Nightscout | **Nightscout / Juggluco / xDrip+**, with your site's address and API secret |

Juggluco and xDrip+ on Android, and Ottai, also use the Nightscout option, and a demo mode needs no sensor. The [data source setup guide](docs/SOURCES.md) explains each service step by step.

## ✨ Why GlucoWin?

| Feature | What it does |
|---|---|
| 🩸 **Always-on overlay** | Your reading, trend arrows, change and time since the last reading, with an optional mini chart, on top of everything. Double-click it to open the Dashboard. |
| 🔔 **Configurable alarms** | Very low, low, high, very high, rising or falling fast, and no data, with sound, overlay animations or both, plus quiet hours and snooze. New installations start at 54, 70, 180 and 250 mg/dL (3.0, 3.9, 10.0 and 13.9 mmol/L); you can change every limit. |
| 👨‍👩‍👧 **Several people** | Follow family members, each with their own account, history and alarms. The overlay shows everyone at once. People whose names look alike get a short ID, the same on the overlay, in alarm windows and on the People page. |
| 📊 **Dashboard and statistics** | History up to a year or all of it, time in range, average, GMI and variability, with exact values when you hover. |
| 📈 **10 reports** | Readings by day, Readings by date range, GMI by day, Average by hour of day, Glucose profile (AGP), Lows and highs by day, In range by hour of day, In range by day of the week, Daily range and Distribution. |
| 🩺 **Doctor Visit Report** | A few printed pages for your appointment, previewed page by page. |
| 🖨️ **PDF, printing and CSV** | Print or save any card as a PDF, always in landscape, or export its figures to CSV. |
| 🎨 **15 themes, 13 languages** | Dark and light themes, four of them colour-blind friendly, and your Windows language detected automatically. |
| 🔒 **Local storage and privacy controls** | Readings are saved on your PC. Passwords and, by default, your history are encrypted with your Windows account. |
| 📱 **PhoneBox** (optional) | Send your glucose and alarms to an old Android phone used as a display. [Set up PhoneBox](docs/PHONEBOX.md) |

<p align="center"><img src="docs/readme/features.png" width="820" alt="The overlay with the reading, trend arrows, change, time since the last reading and a mini chart; and two people followed at once, Anna and Ben"></p>

Read about every feature in the [feature guide](docs/FEATURES.md), or see the [website gallery](https://glucowin.macuha.com/#screenshots).

## 🩺 Preparing for a doctor's appointment

The **Doctor Visit Report** puts the figures your care team usually asks about on a few printed pages.

1. On the Dashboard, choose the person in **Person:** if you follow several people, then click **Doctor Visit Report**.
2. In **Report period**, choose 7, 14, 30 or 90 days, or **Custom dates**.
3. **Statistics summary**, **Compare previous period**, **History graph** and **Daily patterns (AGP)** start ticked: about 3 pages.
4. For a fuller report, tick any of the seven optional charts. **Include data** under a chart, including **Daily patterns (AGP)**, adds its figures as a table, such as one row per day, while **Raw readings** lists every single reading. The **Glossary of terms** explains only the terms that report uses. The optional charts, their data, **Raw readings** and the **Glossary of terms** start unticked, and each adds pages: the preview shows the page count.
5. Add a name or leave it empty; with several people, you can hide it. Choose **Letter** or **A4**, check the preview, then click **Print…** or **Save PDF…**. Reports always print in landscape.

A report contains health information, and a saved PDF is **not encrypted**: keep it somewhere private. Its figures are estimates to support the conversation with your care team, not medical advice.

<p align="center"><img src="docs/readme/shot-visit-report.png" width="820" alt="Doctor Visit Report: report period, name and report sections on the left, with Daily patterns (AGP) and its Include data box, and a preview of the Statistics page on the right, with Print and Save PDF buttons"></p>

See a [sample report](docs/sample-visit-report.pdf) (fictional data, 11 pages) and the [full walkthrough](docs/FEATURES.md#-preparing-for-a-doctors-appointment).

## 🚀 Getting started

1. **Download** `GlucoWin.exe` from the [latest release](https://github.com/marhgilbm/GlucoWin/releases/latest). Don't download it from other websites.
2. **Open it** and read the Terms and Conditions and the Privacy Policy. Tick both boxes and click **Agree & Continue**.
3. **Install it or not.** Click **Yes** to install it for your Windows user, with no administrator rights: it starts with Windows and updates itself. Or click **No** to [use it without installing](#use-it-without-installing).
4. **Connect your data source** on the **Data source** page: choose your service, sign in and click **Save and connect**.
5. **Choose your overlay and alarms** on the **Overlay** and **Alarms** pages.

GlucoWin needs only Windows 10 or 11. The [installation guide](docs/INSTALLATION.md) has every step, with screenshots.

Reading colours follow the same bands as the statistics (very low, low, in range, high and very high), whatever your alarm limits. **Updating from 2.10.13 or earlier?** A *High* or *Very high* alarm still at the old default (250 or 300 mg/dL) is usually moved to the new default (180 or 250), and a notice tells you once. Review your limits on the **Alarms** page; see [Updating](docs/UPDATING.md#alarm-limits-after-updating-to-21014).

### If Windows or your antivirus warns you

`GlucoWin.exe` isn't signed with a Windows code-signing certificate, so your browser or SmartScreen may warn about an unknown publisher. That warning is about reputation, not a detection: if you downloaded the file from the official release and [checked it](docs/VERIFY_DOWNLOAD.md), you can keep it and run it. A **detection** by Microsoft Defender or another antivirus is different: don't run, restore or allow the file. [What to do in each case](docs/INSTALLATION.md#if-windows-or-your-antivirus-warns-you)

### Check a download before you open it

Compare the file's SHA-256 checksum with the one in the release, and if you like, verify GitHub's build attestation. [Step-by-step commands](docs/VERIFY_DOWNLOAD.md)

### Use it without installing

Click **No** when GlucoWin offers to install itself and keep `GlucoWin.exe` in any folder. Settings and history are still saved in `%APPDATA%\GlucoWin`, and a copy that isn't installed doesn't update itself. [More about portable copies](docs/INSTALLATION.md#use-it-without-installing)

Installed copies check for updates once a day, ask first, and since version 2.9.0 install only updates signed with the maintainer's release key. [Updating, and moving from GlucoPC](docs/UPDATING.md)

## 📚 Documentation and help

| Guide | What's in it |
|---|---|
| [Installation](docs/INSTALLATION.md) | Download, warnings, installing, portable use, uninstalling |
| [Verify a download](docs/VERIFY_DOWNLOAD.md) | SHA-256, GitHub build attestation, signed updates |
| [Updating](docs/UPDATING.md) | Automatic and manual updates, going back, moving from GlucoPC |
| [Features](docs/FEATURES.md) | Every feature, report and setting, with screenshots |
| [Known limitations](docs/KNOWN_LIMITATIONS.md) | What the Public Beta can't promise |
| [Data source setup](docs/SOURCES.md) | Step-by-step setup for each service |
| [PhoneBox](docs/PHONEBOX.md) | Your glucose on an Android phone |
| [Calculation accuracy](docs/dev/CALCULATION_ACCURACY.md) | How the figures are calculated and tested |
| [Build from source](docs/dev/BUILD.md) | Build `GlucoWin.exe` yourself |
| [Translations and log messages](docs/dev/LOCALIZATION.md) | How texts are translated, and how to write a message that is also logged |
| [Website help](https://glucowin.macuha.com/#help) | Frequently asked questions |

Ask questions and report problems in [GitHub Issues](https://github.com/marhgilbm/GlucoWin/issues). GlucoWin's troubleshooting log (`log.txt`, in *General → Data → Open folder*) is written in English whatever language the app shows. Never include passwords, personal details, glucose readings or screenshots with health information. Report security problems privately instead, as [SECURITY.md](SECURITY.md) explains.

## 🔒 Privacy and safety

- GlucoWin reads your readings from the service you sign in to and stores them locally on your PC, in `%APPDATA%\GlucoWin`. It never uploads them to the GlucoWin developers or anyone else, and it sends no usage data. Readings leave GlucoWin only when you choose to send them to PhoneBox on your own PC, export a CSV or PDF file, or save a history backup.
- It connects only to your chosen glucose service, to GitHub once a day to look for updates (installed copies; you can turn this off), and to PhoneBox on your own PC if you turn it on.
- Passwords and, by default, your glucose history are encrypted with your Windows account. CSV and PDF exports and history backups are not encrypted.
- By default GlucoWin asks Windows to keep its windows out of screen sharing. This is best effort, not a guarantee.

**GlucoWin is an independent, supplementary informational display.** It is not designed or intended for diagnosis, treatment decisions, primary glucose monitoring or emergency alerts. Keep using your official CGM app, receiver or meter. LibreLinkUp, Dexcom and Medtrum offer no official connection for PCs, so GlucoWin signs in the way their own apps do. The vendors may change or block this at any time, which would stop readings and alarms without warning, and it may break their terms of service. Don't use GlucoWin as your only alarm, especially at night.

Read the [Privacy Policy](https://glucowin.macuha.com/privacy/), the [Terms and Conditions](https://glucowin.macuha.com/terms/), the [known limitations](docs/KNOWN_LIMITATIONS.md) and the [privacy details](docs/FEATURES.md#-privacy-and-your-data).

## 💙 Support GlucoWin

GlucoWin is free and maintained in spare time. Tell us what works and what doesn't in [Issues](https://github.com/marhgilbm/GlucoWin/issues/new/choose) (choose **Idea or improvement** for ideas), suggest better translations, or star the project on GitHub. If you'd like to support its development, you can [donate with PayPal](https://www.paypal.com/paypalme/marhgilca).

## 🙏 Credits and license

- GlucoWin is a fork of [Jaam196/GlucoPC](https://github.com/Jaam196/GlucoPC), the original GlucoPC created by Jaam196. All credit for the original app goes to that project. [Project history](docs/UPDATING.md#project-history)
- Maintained by Marhgil Macuha ([marhgilbm](https://github.com/marhgilbm)).
- Inspired by [GlucoDataHandler](https://github.com/pachi81/GlucoDataHandler), the Android app by Michael Pach ([@pachi81](https://github.com/pachi81)), the original creator of the idea and of the way to read data from LibreLinkUp, Dexcom Share, Medtrum and Nightscout. GlucoWin is not an official GlucoDataHandler app; if you use Android, use and support GlucoDataHandler. Thank you, Michael!
- Written with Claude (Anthropic) and reviewed by ChatGPT (OpenAI) in security, privacy and calculation audits. These AI reviews aren't a certification or a clinical validation ([audit reports](docs/dev), [what they cover](docs/KNOWN_LIMITATIONS.md#how-the-code-is-reviewed-and-what-that-doesnt-mean)).
- © 2026 GlucoPC contributors. [MIT license](LICENSE): free to use, copy, modify and share. See also [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) (GlucoDataHandler, MIT © 2023 Michael Pach).
