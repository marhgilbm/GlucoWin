# Public Beta: known limitations

[← README](../README.md)

GlucoWin is a free Public Beta. This page lists what it can and can't promise, so you can decide how to use it safely.

> [!WARNING]
> **GlucoWin is in Public Beta.** Readings can be delayed or missing, and alerts may fail. Keep using your official CGM app or receiver. Do not rely on GlucoWin for treatment decisions or emergency alerts.

GlucoWin is still in development and is maintained in the maintainer's spare time.

- **Readings can be late or missing.** They depend on your internet connection, your PC, and the glucose services, which can change or block their connection without notice.
- **Alerts can fail.** They depend on Windows sound, notification, sleep and power settings. Keep your official app's or receiver's alarms on, especially at night.
- **Check your alarm limits after an update.** Version 2.10.14 moved *High* and *Very high* limits that were still at the old defaults (250 and 300 mg/dL) to 180 and 250 mg/dL, including limits set to those values on purpose. See [Updating](UPDATING.md#alarm-limits-after-updating-to-21014).
- **Reports are estimates,** not laboratory results.
- **The General and People pages can take a moment to open** the first time after GlucoWin starts, especially with several people.
- **Printing** has been checked with Windows' built-in *Microsoft Print to PDF*, not with every printer. Check the preview, and the first printed page.
- **Support is best effort,** with no response times and no emergency service. In an emergency, contact your local emergency services.
- **Before using it,** GlucoWin asks you to read and accept its [Terms and Conditions](https://glucowin.macuha.com/terms/) (see also the [Privacy Policy](https://glucowin.macuha.com/privacy/)). Nothing starts until you accept.

## Your official CGM app stays the reference

**GlucoWin is an independent, supplementary informational display.** It is not designed or intended for diagnosis, treatment decisions, primary glucose monitoring or emergency alerts. Keep using your official CGM app, receiver or meter. LibreLinkUp, Dexcom and Medtrum offer no official connection for PCs, so GlucoWin signs in the way their own apps do. The vendors may change or block this at any time, which would stop readings and alarms without warning, and it may break their terms of service. Don't use GlucoWin as your only alarm, especially at night.

How the figures are worked out is explained in [Dashboard and statistics](FEATURES.md#dashboard-and-statistics) and [Calculation accuracy](dev/CALCULATION_ACCURACY.md).

The report is a summary to help the conversation with your care team. Its figures are estimates and haven't been clinically validated: your CGM app, receiver or meter stays the reference, and it doesn't replace medical advice.

## Reporting problems safely

Report problems and ideas in [Issues](https://github.com/marhgilbm/GlucoWin/issues). Please leave out passwords, personal details, glucose readings and screenshots with health information. For security issues, use [private reporting](../SECURITY.md).

- 💬 **Ideas, questions or just telling us how it's going**: open an [Issue](https://github.com/marhgilbm/GlucoWin/issues/new/choose). Choose **Idea or improvement** for ideas, or a blank issue for questions.
- 🐞 **If something goes wrong**: open an [Issue](https://github.com/marhgilbm/GlucoWin/issues/new/choose) with your Windows version, your data source (LibreLinkUp, Dexcom, Nightscout…) and what happened. **Never include your password or personal data.**
- 🌍 **Translations**: if a text looks odd in your language, tell us or improve it yourself.

Please don't open a public issue for a security problem. Report it privately on GitHub instead: **Security** tab → **Report a vulnerability**. See [SECURITY.md](../SECURITY.md).

## How the code is reviewed, and what that doesn't mean

This app was created by talking with **Claude** (Anthropic), without writing the code by hand. It is **finished and working**, but **it can be improved**: anyone can download it, study it, change it and build their own version. Improvements, translations and fixes are welcome (issues and pull requests).

GlucoWin's code is reviewed by a **different AI**: **ChatGPT** (OpenAI) audits the source code that Claude writes. So far that means several rounds of security and privacy audits and three rounds of calculation audits.

**Why auditing matters.** GlucoWin handles sensitive things: your glucose readings, the passwords to your glucose accounts, and figures like the GMI and time in range that you may look at to understand your diabetes. A bug there isn't just annoying. It could expose your data or show a wrong number. Code that works when you try it can still go wrong in situations nobody tried, so someone else needs to look for them on purpose.

**Why a different AI.** Whoever writes code, a person or an AI, tends to miss the same things when checking it, because they check it with the same assumptions they used to write it. An AI trained differently, by a different company, has different blind spots and asks different questions. It works like a second opinion from another doctor: it's most useful when it doesn't come from the one who gave the first.

**How it works:**
1. ChatGPT reviews the source code and writes down each problem it finds.
2. Claude reproduces every finding before fixing it, so nothing is "fixed" that wasn't really broken. Then it adds an automated test that would fail if the problem came back. GlucoWin now has more than 20,000 of these checks, run on every change.
3. The fixes go back to ChatGPT in the next audit round.

The reports are public in [docs/dev](dev): what was found, how it was fixed and how it was tested.

**What this doesn't mean.** These audits are done by AI, not by a professional security firm. They're not a certification, they can't guarantee the app is free of bugs, and they're not a clinical validation of its figures. GlucoWin is still a **Public Beta** and a supplementary display: your CGM app, receiver or meter remains the reference.

---

[← Back to the README](../README.md) · [All guides](../README.md#-documentation-and-help)
