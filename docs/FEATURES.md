# GlucoWin features

[← README](../README.md)

The full reference for what GlucoWin does. For a short overview, see the [README](../README.md). Screenshots use demo or fictional data.

**On this page:** [What's new in this fork](#whats-new-in-this-fork) · [Overlay](#overlay) · [Alarms](#alarms) · [Dashboard and statistics](#dashboard-and-statistics) · [Data and people](#data-and-people) · [Look, languages and everyday use](#look-languages-and-everyday-use) · [Preparing for a doctor's appointment](#-preparing-for-a-doctors-appointment) · [Privacy and your data](#-privacy-and-your-data) · [Screenshots](#-screenshots)

Related guides: [Data source setup](SOURCES.md) · [PhoneBox](PHONEBOX.md) · [Calculation accuracy](dev/CALCULATION_ACCURACY.md) · [Known limitations](KNOWN_LIMITATIONS.md)

## What's new in this fork

**Reports** (one card, a drop-down of reports with their own dates, separate from the Statistics card, an ⓘ explanation, hover numbers, ⤢ enlarge, ↓ export to CSV and save as PDF)

| | |
|---|---|
| 📅 **Readings by day / by date range** | Every single reading of one day or between any two dates, with no averaging, picked from a theme-coloured calendar. |
| 📈 **GMI by day** | How your 14-day GMI changes from day to day ("Insufficient Data" when there aren't enough readings). |
| 🩺 **Glucose profile (AGP)** | Your typical day: median and spread of your readings at each time of day, the report diabetes clinics use. |
| 📉 **Lows and highs by day** | How many times each day glucose stayed low or high for at least 15 minutes, and for how long. |
| 🕒 **In range by hour of day** | Stacked low / in range / high bars for each hour: when lows and highs tend to happen. |
| 📆 **In range by day of the week** | The same stacked bars for each weekday, with the average and number of readings. |
| ⏰ **Average by hour of day** | The average glucose of each hour over any date range. |
| 📶 **Daily range** | Each day's lowest-to-highest bar, coloured by range, with a mark at the average. |
| 📊 **Distribution** | A histogram of your readings by value, with your target range shaded. |

**Doctor Visit Report and printing** (new in 2.10.10, improved in 2.10.11 and 2.10.12)

| | |
|---|---|
| 🩺 **Doctor Visit Report** | The **Doctor Visit Report** button at the top of the Dashboard prepares a report for your appointment, with a preview of every page before you print or save it. |
| 📅 **Report period** | The last 7, 14, 30 or 90 days, or custom dates. |
| ↔️ **Compare previous period** | Average, time in range, below and above range and data coverage, beside the same number of days just before. |
| 🧩 **Choose the sections** | Statistics summary (with Compare previous period), History graph and Daily patterns (AGP) are ticked to start; untick any you don't need. |
| 📊 **Seven more charts** (new in 2.10.12) | Add any chart from the Reports card: **GMI by day**, **Lows and highs by day**, **In range by hour of day**, **In range by day of the week**, **Average by hour of day**, **Daily range** and **Distribution**. They start unticked. |
| 🔢 **Include data** (new in 2.10.12) | Under each of those charts, **Include data** adds the figures behind it as a table on the next page, for example one row per day or one row per hour. The 24 rows of the hourly tables fit on one page. |
| 🩺 **Include data for the AGP** (new in 2.10.15) | **Daily patterns (AGP)** has its own **Include data**: the median and percentiles for each time of day as a table. When the text stays readable, the whole table fits on two pages. |
| 🕳️ **Gaps shown as gaps** (new in 2.10.12) | In the lows and highs table, a day without any readings shows dashes and **No data**, so it isn't mistaken for a day with no lows or highs. A chart with no readings in the period says so on its page. Every section of a report uses the same copy of your readings, up to the same moment, so their figures agree. |
| 📋 **Optional pages** | Your raw readings in compact columns, and a glossary in alphabetical order. From 2.10.15 the glossary explains only the terms that the report you're printing uses, with clearer definitions (for example, *Readings*). |
| ☑️ **Easy-to-read options** (new in 2.10.12) | Options you can't change yet, such as **Include data** while its chart is unticked, stay readable in dark themes. |
| 👤 **Name on the report** | With one person, type a name for this report only, or leave it empty. With several people, the person chosen on the Dashboard is named automatically; tick **Hide person's name** to leave it off the pages and out of the file name. |
| 🖨️ **Print or save** | **Print…** opens GlucoWin's Print window: choose the printer, all pages, the current page or a range, and the number of copies. Reports always print in landscape, on Letter or A4, and GlucoWin checks first that the printer has that paper. Long printer names are shortened in the middle, so printers with similar names stay easy to tell apart. Or click **Save PDF…**. |
| 📄 **PDF from History and Statistics** | The PDF button on the History and Statistics cards opens the same preview for that card's range, and the Reports card's PDF button does the same for the report shown. |
| 📅 **Choose the period in the preview** | Each card's preview starts with what the card shows, and you can change it there: History and Statistics offer the card's ranges or **Custom dates**, Reports offers 7, 14, 30 or 90 days or **Custom dates**, including periods longer than a year. Changing it in the preview never changes the card. |
| 🗓️ **Calendar** | Dates open a calendar in your theme's colours; days with readings have a dot. Keyboard: arrows move a day or a week, Page Up and Page Down a month, Home and End the first or last day of the month, Enter picks the day. |
| ⚠️ **History warnings** | If part of the history was damaged or couldn't be read, or GlucoWin can't check it, the report says so on its first page. |
| 🔗 **The same footer on every page** | When the report was made, a reminder that it's for information only, and the GlucoWin website as a link and a QR code. |

**Dashboard**

| | |
|---|---|
| 🧭 **Redesigned layout** | A Statistics column beside History, with Statistics and Reports about the same size, and everything fits the window without scrolling. |
| 🍩 **Statistics** | A time-in-range ring, average, GMI (% and mmol/mol), variability and standard deviation, each with an ⓘ explanation, over its own range from 3 hours to all. |
| 📉 **Longer History chart** | Ranges up to 1 year or all, with longer periods averaged so lows and highs stay visible. |
| 🖱️ **Numbers on hover** | Point at any chart to see the exact value, time, or number of readings. |
| 📄 **Export to CSV** | Save the History chart's readings, or the figures behind any report, for Excel or your doctor. |
| 🖨️ **Print or save as PDF** | The History, Statistics and Reports cards each open a print preview, ready to print or save as a PDF for an appointment. |
| ☰ **Foldable sidebar** | Fold the menu down to icons for more room. |
| 🖱️ **Double-click the overlay** | Opens the Dashboard straight away. |

**Data, installing and updating**

| | |
|---|---|
| 🗂️ **History as long as you want** | Days, months, years or unlimited, instead of a fixed 8 days, in a faster history file. |
| 🏷️ **New name and logo** | GlucoPC is now GlucoWin, with its own logo, so it isn't mistaken for the original. An installed GlucoPC moves over by itself, with all its settings and history ([Coming from GlucoPC](UPDATING.md#coming-from-glucopc)). |
| 📦 **Built-in installer** | Installs into your user folder and appears in Windows' installed apps; no scripts that antivirus tools flag. |
| 🔄 **Automatic updates** | A daily check that asks first, then downloads, verifies and installs the new version by itself, and reopens on the Dashboard. |
| 🔒 **Security** | Signed automatic updates, encrypted glucose history with backup and restore, encrypted usernames and tokens, safer Nightscout and server checks, a separate history when you change account, history deletion that says exactly what it did, and no glucose values, passwords or names in log files. |
| 📖 **[Data source setup guide](SOURCES.md)** | Step-by-step setup for every supported service, including Ottai via Nightscout. |

**Languages**

| | |
|---|---|
| 🇵🇭 **Filipino translation** | 13 languages in all, every new screen and report translated. |
| 🌐 **Language fixes** | An alphabetical language list, "Automatic" shows the real Windows language, GlucoWin reopens in the new language, and leftover Spanish texts are translated. |

## Overlay

- **Floating on top of everything**: borderless-window games, videos, work.
- **Easy to handle**: drag to move it, **double-click to open the Dashboard**, lock it or let clicks pass through.
- **Shows what you choose**: trend arrow, delta, time, IOB/COB, the other unit, a mini chart and a **12/24 h clock**.
- **Your look**: overall and background transparency, size, corners, colours, outline, **separate fonts** for the numbers, texts and clock, and your own **background image**.
- **Level animations**: when glucose goes below or above the levels you choose, the overlay pulses, shakes, bounces, glows or flashes. **Combine two animations**, with colour, intensity and speed, and animate **only the number** or the whole overlay. While a level animation is on, the number takes its colour.
- **Stays on screen** (improved in 2.10.15): when the overlay grows, for example with more people or the mini chart, it stays inside the usable area of its monitor, clear of the taskbar.
- **Alarm colours on the overlay** come from the alarm itself: *Very low*, *Low* and *Falling fast* use the low animation colour, *High*, *Very high* and *Rising fast* the high animation colour, and *No data* the general *Alarm* colour. When several alarms are on at once, the most urgent one sets the overlay's colour and animation, in this order: very low, low, very high, high, falling fast, rising fast, no data. Each person's line is marked in the colour of their own alarm. This order only changes what the overlay shows, never which alarms sound.

## Alarms

- **Very low, low, high, very high, no data, rising fast and falling fast.** On a new installation the glucose alarms start at 54, 70, 180 and 250 mg/dL (3.0, 3.9, 10.0 and 13.9 mmol/L), in line with the default target range. Each limit includes its own value: the *High* alarm sounds at 180 and above, the *Low* alarm at 70 and below. Changing your target range doesn't change your alarm limits; you set them on the *Alarms* page.
- **Alarms and colours are separate.** A reading's colour follows the same bands as the statistics, from your target range: under 54 mg/dL (3.0 mmol/L) *very low* in dark red, below your target your *Alarm* colour, inside it your *In range* colour, above it your *Out of range* colour, and over 250 mg/dL (13.9 mmol/L) *very high* in orange. So with the default limits, 180 sounds the *High* alarm while the number is still in range, and 250 sounds the *Very high* alarm while the statistics still count it as *high*. You choose the In range, Out of range and Alarm colours on the *Display* page, under *Colours*.
- **Updating from 2.10.13 or earlier**: GlucoWin moves a *High* alarm still at the old default of 250 mg/dL to 180, and a *Very high* alarm still at 300 mg/dL to 250. Any other limit is kept, and a limit is never moved if that would put *High* at or above *Very high*. Earlier versions didn't record whether you had chosen a limit yourself, so a limit you had set to exactly 250 or 300 on purpose is moved as well. When a limit moves, a notice at the top of the window lists the old and new values once, with **Review alarm settings** (opens the *Alarms* page) and **Got it**. Settings files exported from an earlier version are updated the same way when you import them. Limits you change from now on are remembered as your own and are never moved by a later update.
- **Your own sound** (wav/mp3), repeat, quiet hours and snooze.
- **Alert type per alarm**: *Sound and animation*, *Sound only* or *Animation only (no sound)*. The animation lasts as long as the alarm.
- **Notification mode (no sound)**: one switch turns **all** alarms into animation only, from the *Alarms* page or the tray icon.
- **9 alarm animations**: flashing, siren, hazard stripes, scanner, red heartbeat, earthquake, rainbow, neon border and interference.
- **Animation-only alarms still show when the overlay is off**, or if you turn it off during an alarm: a silent alarm window opens instead, and closes when the alarm ends.
- **Alarm windows stay readable** (improved in 2.10.15): GlucoWin's alarm windows stay above its own overlay and fit inside the usable area of the screen. A long name is shortened in the middle, keeping its ending and any ID. When several alarms are on at once, the others are listed one per line below the main one and scroll if there isn't room; the **Stop** and **Snooze** buttons always stay visible. Screen readers are given each person's whole name.
- **Only current readings alarm**: a reading timed in the future (for example a wrong PC clock), an older reading downloaded later, or one from a connection you've just changed never sounds an alarm or reaches your phone. A clock problem is shown as a warning.
- The **no data** alarm counts from the first reading: it doesn't sound for a connection that has never delivered one.

## Dashboard and statistics

- **Big current value** with trend, delta, source and connection status.
- **History chart** from 3 hours to 1 year, or all of it; hover to see each reading's value and time.
- **Statistics** over its own choice of range:
  - a **time-in-range ring** (very high, high, in range, low, very low), as shares of the time your readings cover; hover it to see how much of the range had no data;
  - **average, GMI** (in % and mmol/mol), **variability (CV)**, **standard deviation** and number of readings (also how much of the period has data: "80 of 90 days", or "3 of 24 h" for shorter periods), each with an ⓘ explanation. The GMI appears only when the range spans at least 14 calendar days and readings cover at least 70 % of its time; otherwise it says "Insufficient Data".
- **Readings by day or by date range**: every reading between the dates you pick, with a theme-coloured calendar.
- **GMI by day**: a line graph of the GMI for each day of a date range, each from the 14 calendar days up to and including that day, with the same 70 % rule ("Insufficient Data" otherwise); today is marked as partial.
- **Average by hour of day**: a bar for each hour of the day with the average glucose of that hour over a date range, coloured like the values over your target band; hover a bar for its average and number of readings.
- **Glucose profile (AGP)**: all readings of a date range laid over one 24-hour day: the median line with shaded bands for the middle 50 % and 90 % of readings, the same view diabetes clinics use; hover for the half hour's figures, how many days and readings it's built from, and a note when it's limited (data from fewer than 2 days).
- **Lows and highs by day**: for each day of a date range, how many times glucose stayed below or above your target range for at least 15 minutes; a gap in the data ends an episode; hover a day for the episodes and their total time.
- **In range by hour of day**: a stacked bar for each hour of the day over a date range, as shares of time, showing when lows and highs tend to happen.
- **In range by day of the week**: a stacked bar for each weekday over a date range, as shares of time, with the average and number of readings on hover.
- **Daily range**: a bar for each day of a date range from its lowest to its highest reading, coloured below, within and above your target range, with a mark at the average.
- **Distribution**: a histogram of the readings in a date range by value (10 mg/dL or 0.5 mmol/L bands, each including its lower edge but not its upper edge), coloured like the values, with your target range shaded.
- **Enlarge**: the ⤢ button at the top right of the **Reports** card opens it in a big window in the middle of the screen, with the same views, dates and hover numbers. Close it, press Esc or click the card's place on the Dashboard to bring it back.
- **Export to CSV**: the History chart's range, and each report's figures with the download button beside ⤢ on the **Reports** card (the readings, or the table behind the chart, for the dates chosen).
- **Print preview, PDF and printing**: the PDF button on the **History**, **Statistics** and **Reports** cards (also in the enlarged Reports window) opens a print preview of that card. It starts with the range or report the card shows; change it in **Report period** (a range, 7 to 90 days, or **Custom dates** with a start and an end date) without changing the card. Choose Letter or A4 paper and, if you like, the raw readings and a glossary, then **Print…** (GlucoWin's Print window: printer, pages and copies; always landscape) or **Save PDF…**. The pages are white, in print colours, whatever your theme, and every page has the same footer: when it was made, a reminder that it's for information only, and the GlucoWin website as a link and a QR code. Like a CSV export, a saved PDF is **not encrypted**.
- **Doctor Visit Report**: the button at the top of the Dashboard. See [Preparing for a doctor's appointment](#-preparing-for-a-doctors-appointment).
- **Fits the window**: no scrolling at normal sizes.

**How the figures are worked out**

- Each reading stands for the time until the next one, when that comes within twice the usual spacing of your readings; otherwise for one usual spacing. Longer gaps count as "no data", never as low, in range or high.
- In-range shares (the ring, *In range by hour of day* and *In range by day of the week*) are shares of that covered time, so a sensor that sends a reading every minute doesn't weigh more than one that sends every 5 or 15 minutes. The average, GMI, variability, standard deviation, glucose profile and reading counts still use each reading once.
- That usual spacing is estimated from your stored readings, because no data source says how often its history was recorded. Coverage figures (the GMI's 70 % rule, hovers and exports) are therefore marked *estimated*: regular gaps can make coverage look higher than it was.
- Averages in mmol/L are converted before rounding, including the averaged points of a long History graph, and exports use your region's decimal mark.
- A reading exactly at the end of a period counts in the next one, the same way in Statistics, GMI by day and every report.
- In the glucose profile, the days shown are the real dates of the readings. A half hour is marked as limited when its readings come from fewer than 2 days, or from a single night around midnight.
- Every page of a PDF report comes from the same moment's data. If the person, the dates or the history change while it's being saved, nothing is written and GlucoWin asks you to export again.
- Days and hours follow your PC's local time, clock changes included: the day the clocks change has 23 or 25 hours.
- In a report of whole days (custom dates, or the Doctor Visit Report), "data on 2 of 3 days" counts calendar dates: the day the clocks change is one day, and today counts even if it has only just started.
- A value exactly on a limit belongs to one band only: your target range includes both of its ends, very low is below 54 mg/dL (3.0 mmol/L) and very high is above 250 mg/dL (13.9 mmol/L).
- Earlier versions counted readings instead of time and used slightly different edges, so figures for the same dates can differ a little from what an older version showed.
- These figures are for information only. They haven't been clinically validated; your CGM app, receiver or meter stays the reference.

## Data and people

- **Data sources**: LibreLinkUp, Dexcom Share, Medtrum EasyFollow, Nightscout (also the Juggluco / xDrip+ web server) and a demo mode. **[Step-by-step setup guide](SOURCES.md)** (also covers Ottai).
- **History kept as long as you want**: unlimited by default, or any number of days (minimum 8), months or years (*General → Data*).
- **Several people at once** (optional): family, children, partner… each with their own account or server, history and alarms. The overlay shows everyone at once (one line per person); with the mini chart on, click a name to chart that person (their name is underlined). The tray icon lists everyone. On the Dashboard, **Person:** chooses whose current reading, History graph, Statistics and Reports you see, PDF and CSV exports included, and the enlarged Reports window says whose report it is (for example *Reports - Anna*). The list appears only when someone besides you is set up.
- **Every reading and alarm names its person**: alarm windows, notifications, the tray icon and the sidebar (folded or open) say whose reading it is. People with the same or very similar names, or names with characters your font can't show, get a short ID such as *#AB*, worked out from their profile so it stays the same. The window, the sidebar, the overlay, alarm windows and the **People** page show the same ID for the same person. When the overlay or an alarm window has to shorten long names and two would look alike, it adds their IDs, and the People page shows those IDs beside the names while they're on screen.
- **Copying the main person's account** (*Use the main person's account* on **People**): the copied person shows no readings and gives no alarms until you click **Search**, choose their patient and click **Save and connect**, so they never show the main person's readings. Two people can't be saved with the same patient or the same connection.
- **Changing a connection never mixes two people's readings**:
  - Changes on **Data source** and **People** apply only when you click **Save and connect**. Closing the window or leaving the page asks you first, and your current connection keeps working (and alarming) while you edit.
  - If you change the service, account, server, patient, or a Nightscout address, API secret or token, GlucoWin asks what to do with the current history: **start a new history** (recommended; the old one stays on your PC, unused), **keep using it** only if you confirm it's the same person, or **start a new one and delete the old one** (confirmed separately).
  - A new password for the same account keeps the history, with no question.
  - **Medtrum's unit**: Medtrum doesn't say whether it sends mmol/L or mg/dL. When you set up a Medtrum connection, GlucoWin shows the value Medtrum is sending and how it would read it, and asks whether that matches your Medtrum app. You can check again or change it at any time (*Unit of Medtrum values* and *Check with my app...* on **Data source**, and for each person on **People**). Until the unit is confirmed or chosen, a new connection, or one switched to another account or patient, shows no readings. Connections set up before version 2.10.7 keep reading mmol/L and are asked once. A wrong unit never shows a false value: it shows none, and GlucoWin offers to check the unit.
  - **LibreLinkUp and Medtrum** remember which person the account follows. If that account's only person changes to someone else, GlucoWin stops taking in readings and asks you to choose the patient again; it never adds them to the first person's history. The choice is saved before any reading is taken in, so saving **People** at the same moment or a restart can't lose it; if it can't be saved (for example, a full disk), GlucoWin says so and takes in no readings for that person until it can. If a connection already has readings but GlucoWin has no record of which patient they came from (for example, history from before 2.10.4), it doesn't pick the account's patient by itself: it takes in nothing for that person until you click **Search**, choose the patient and click **Save and connect**, and then asks what to do with the existing history (a separate, new history is the default). A new person, or one with an empty history, still gets the account's only patient automatically.
- **Delete history** (*General → Data*) deletes the readings of everyone on this PC, including histories no connection uses any more, and tells you exactly what was deleted. If a file is in use, it says so and finishes the job later, even after a restart. Until the deletion has fully finished, that history takes in no new readings and can't be restored into, so nothing new is lost when GlucoWin completes it. Deleted readings aren't downloaded again.
- **Settings backup** (*General → Data → Settings backup*): the exported file contains no passwords, tokens or sign-in details. Importing one lists what will change before anything is saved. An imported connection uses an existing history only if it's verifiably the same account and server; because an exported file contains no user names, secrets or tokens, importing one starts a new history for each connection, and the old history stays on this PC, unused.
- **See your glucose on an Android phone** (optional): sends glucose and alarms to an old phone turned into a display with [PhoneBox](https://github.com/ersinkoc/phonebox). [How to set it up →](PHONEBOX.md)

## Look, languages and everyday use

- **15 themes** (dark and light, including four colour-blind friendly light themes: Sky, Mist, Lavender and Paper), customisable colours, font and **backgrounds**, animations across the app.
- **Neon Mecha theme**: a futuristic control-panel look (purple and neon green, cut corners, hexagons, warning stripes, animated boot screen and scanner page transitions). It also restyles the overlay.
- **13 languages**, with your Windows language detected automatically: English, español, português, français, Deutsch, italiano, Nederlands, polski, Türkçe, русский, 中文, 日本語, Filipino.
- **Tray icon** showing the value: click for quick *adjust mode*, right-click for the menu. A value older than *Old value after* is grey in the icon and the quick panel, and marked ⌛ in the tooltip.
- **Starts with Windows**, updates itself, and needs nothing else installed.

## 🩺 Preparing for a doctor's appointment

The **Doctor Visit Report** puts the figures your care team usually asks about on a few printed pages.

1. **Choose the person** (only if you follow several people): pick them in **Person:** at the top of the Dashboard. The report is for that person only, and names them.
2. **Open the report**: click **Doctor Visit Report** at the top right of the Dashboard. A preview of the first page opens.
3. **Choose the period** in **Report period**: 7, 14, 30 or 90 days, or **Custom dates**, then click **Start date** and **End date** to pick them in the calendar (or use the arrow keys, Page Up and Page Down, and Enter). When the period ends today, today counts as a partial day.
4. **Choose the sections**: **Statistics summary** (with **Compare previous period**), **History graph** and **Daily patterns (AGP)** are ticked to start. For a **short report**, leave it at that: about 3 pages. For a **fuller report**, tick any of the seven extra charts (**GMI by day**, **Lows and highs by day**, **In range by hour of day**, **In range by day of the week**, **Average by hour of day**, **Daily range**, **Distribution**), and tick **Include data** under a chart, or under **Daily patterns (AGP)**, to add its figures as a table. **Include data** can only be ticked once its chart is ticked.
5. **Optional pages**: **Raw readings** lists every reading in compact columns, and **Glossary of terms** explains the terms that report uses, and only those. **Include data** is different: it shows only the figures behind one chart, such as one row per day, while **Raw readings** lists every reading. Raw readings can add many pages: 14 days from a sensor that reads every 5 minutes is about 4,000 readings, or around 25 more pages. Each extra chart adds a page, and its data at least one more. The preview shows the page count before you print.
6. **Name and paper**: with one person, type a name in **Name on report (optional)** or leave it empty; with several people, tick **Hide person's name** if it shouldn't be on the pages or in the file name. Choose **Letter** or **A4**.
7. **Check the preview** page by page with ‹ ›, then click **Save PDF…**, or **Print…** to open GlucoWin's Print window: choose the printer, the pages (all, the current page or a range) and the number of copies, and click **Print**. Reports always print in landscape. If the printer doesn't have the paper you chose, GlucoWin says so before printing: choose another printer, change the paper in the preview, or save a PDF instead.

**Keep your reports private**

- A report contains health information, and a name if there is one. A saved PDF is **not encrypted**: keep it somewhere only you can open, and share it only with the people you choose, such as your care team.
- Anyone can read printed pages: collect them from a shared printer straight away.
- With several people, check the name or person shown in the preview before you print or save.
- GlucoWin never sends a report anywhere: it's only printed, or saved where you choose.

The report is a summary to help the conversation with your care team. Its figures are estimates and haven't been clinically validated: your CGM app, receiver or meter stays the reference, and it doesn't replace medical advice.

## 🔒 Privacy and your data

This program will not transfer any information to other networked systems unless specifically requested by the user or the person installing or operating it. GlucoWin only contacts:

- the glucose data service the user chooses and signs in to (LibreLinkUp, Dexcom Share, Medtrum EasyFollow or Nightscout), to read the user's own glucose data;
- PhoneBox on the same PC (`127.0.0.1`), only if the user turns on *Send to phone*;
- GitHub (`api.github.com`, `github.com` and GitHub's download servers), once a day when an installed copy starts, to see whether a newer GlucoWin release exists, and to download it only after the user agrees. The user can turn this off in *General → Updates*; a copy run without installing never checks. The request carries only GlucoWin's version number, no personal or glucose data; like any website, GitHub sees the PC's IP address.

It sends no analytics or usage data. Settings, encrypted credentials and glucose history stay on the user's PC in `%APPDATA%\GlucoWin`. The glucose history is encrypted with the user's Windows account (this can be turned off in *General → Data*), so it can only be read on that PC by that account. If encryption can't be used (for example after an administrator resets the Windows password), GlucoWin never quietly switches to plain text: *General → Data → History status* and the tray icon show a warning, new readings wait in memory, and GlucoWin asks once whether to save them unencrypted until encryption works again. Alarms keep working either way.

**What "your data stays on your PC" means:** GlucoWin downloads your readings from the service you chose (which already has them) and saves them only on your computer. It never uploads, sends or shares those readings with anyone else: not with the GlucoWin developers, not with GitHub, and not with any other company. The only times readings leave GlucoWin are when you choose to:

- a **CSV or PDF export** or a **history backup** (*General → Data → Save backup…*) saves a file where you pick. These files are **not encrypted**, so keep them somewhere safe;
- **Send to phone** passes them to PhoneBox running on your own PC.

**Restoring a backup** (*General → Data → Restore…*) first shows each person in the file, how many readings, and where they'll go. Nothing changes until you confirm, unclear matches must be chosen or skipped, and only missing readings are added.

**Deleting history** (*General → Data → Delete history*) removes the readings from this PC. For each deleted history GlucoWin keeps one small file (`.deleted.json`) with the time up to which readings were deleted, so the service doesn't send them back; it contains no readings. When you change account and start a new history, the earlier one stays on the PC, unused, until you delete it: *Delete history* and history backups include it.

**Screen sharing:** by default GlucoWin asks Windows to keep its windows out of screen sharing, recordings and screenshots (Teams, Zoom, Discord and similar; Windows 10 version 2004 or later). This is best effort: it depends on Windows and on how the other program captures the screen, so it isn't guaranteed to hide GlucoWin every time. Turn it off in *General → Data → Hide when sharing the screen*.

The log file (`log.txt` in the same folder) helps solve problems. GlucoWin writes it in English whatever language the app shows (from version 2.10.13). It is designed never to contain glucose values, passwords or tokens, and names and e-mail addresses are removed from it (logs written by older versions may still contain names or server messages); you can delete it in *General → Data*. The *Donate with PayPal* button only opens PayPal's page in your browser; GlucoWin sends PayPal nothing.

The official text is the [Privacy Policy](https://glucowin.macuha.com/privacy/).

## 📸 Screenshots

*(Screenshots use demo data and the English interface. More on the [website](https://glucowin.macuha.com/#screenshots).)*

| Dashboard | Animated overlay |
|---|---|
| ![The Dashboard: current reading, statistics, history, reports and the Doctor Visit Report button](readme/shot-dashboard.png) | <img src="demo.gif" alt="GlucoWin overlay: the glucose number animates when glucose is high"> |

| Several people | Overlay settings |
|---|---|
| ![Following several people: choose the person on the Dashboard and everything on it follows them](readme/shot-family.png) | ![Overlay settings: size, position, colours, fonts and the mini chart](readme/shot-overlay-settings.png) |

*Choose the person on the Dashboard: everything on it follows that person.*

| Neon Mecha theme | Appearance |
|---|---|
| ![GlucoWin with the Neon Mecha theme](readme/shot-theme.png) | ![Appearance: colours, fonts and backgrounds](readme/shot-appearance.png) |

**Doctor Visit Report** (fictional sample data; [whole sample PDF](sample-visit-report.pdf), 11 pages: the default sections with the AGP data, two more charts with their data, and the glossary)

| The report window | Page 1, saved as PDF |
|---|---|
| ![Doctor Visit Report: report period, name and report sections on the left, with Daily patterns (AGP) and its Include data box, and a preview of the Statistics page on the right, with Print and Save PDF buttons](readme/shot-visit-report.png) | ![Page 1 of a Doctor Visit Report: statistics for 7 days, time in ranges and a comparison with the previous 7 days, with the footer and QR code](readme/visit-page.png) |

**Print or save any card** (fictional sample data)

| Choosing a card's report period | GlucoWin's Print window |
|---|---|
| ![The History card's print preview with Custom dates chosen and the calendar open for the start date](readme/shot-print-preview.png) | ![The Print window: the printer, all pages, the current page or a range, copies, and the paper shown as Letter, landscape](readme/shot-print-window.png) |

**Reports** (demo data; *Readings by date range* looks like *Readings by day* over several days)

| **Glucose profile (AGP)** | **GMI by day** | **Lows and highs by day** |
|---|---|---|
| ![Glucose profile (AGP)](reports/report-agp.png) | ![GMI by day](reports/report-gmi.png) | ![Lows and highs by day](reports/report-lows-highs.png) |
| **In range by hour of day** | **In range by day of the week** | **Average by hour of day** |
| ![In range by hour of day](reports/report-range-by-hour.png) | ![In range by day of the week](reports/report-weekday.png) | ![Average by hour of day](reports/report-hour-average.png) |
| **Daily range** | **Distribution** | **Readings by day** |
| ![Daily range](reports/report-daily-range.png) | ![Distribution](reports/report-distribution.png) | ![Readings by day](reports/report-readings-day.png) |

---

[← Back to the README](../README.md) · [All guides](../README.md#-documentation-and-help)
