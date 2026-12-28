# Build GlucoWin from source

**English** · [Español](BUILD.es.md) · [← README](../../README.md)

You can build `GlucoWin.exe` yourself from this source code, for example if you'd rather not run a downloaded `.exe`.

**What you need:** Windows 10 or 11. That's all: Windows already includes .NET Framework 4.8 and its C# compiler. No Visual Studio, no other downloads, no administrator rights.

> Run every command on this page from the **repository root**: the folder that contains `build.bat` (`GlucoWin-main` if you downloaded the ZIP).

## Step by step

1. **Get the source code.** On this project's GitHub page, click the green **Code** button, then **Download ZIP**.
   (If you use Git, you can run `git clone https://github.com/marhgilbm/GlucoWin.git` instead and skip step 2.)
2. **Extract the ZIP.** Right-click the downloaded `GlucoWin-main.zip` → **Extract All…** → **Extract**.
3. **Open the extracted folder** in File Explorer: the `GlucoWin-main` folder that contains `build.bat`.
4. **Open a Command Prompt in that folder.** Click File Explorer's address bar (where the folder path is shown), type `cmd` and press **Enter**. A black Command Prompt window opens, already in that folder.
5. **Build it.** In the Command Prompt, type `build.bat` and press **Enter**.
6. **Wait a few seconds** until it shows `GlucoWin.exe creado correctamente.` ("GlucoWin.exe created successfully"; the build script's messages are in Spanish).
7. **Done.** `GlucoWin.exe` is now in the same folder. Open it and it works like a downloaded copy: it offers to install itself (see [Install](../INSTALLATION.md#install)). Because you built it on your own PC, Windows usually doesn't show the "unknown file" warnings described in [Installing GlucoWin](../INSTALLATION.md#if-windows-or-your-antivirus-warns-you).

> Double-clicking `build.bat` also builds it, but its window closes as soon as it finishes, so you can't see whether it worked. Running it from the Command Prompt (steps 4–5) keeps the result on screen.

## If it doesn't work

- **`ERROR al compilar`** ("build error"): the lines above it say which file and line has the problem. With unchanged source code this shouldn't happen; download the ZIP again in case a file was damaged.
- **`The system cannot find the path specified`** or `csc.exe` not found: .NET Framework 4.8 is missing, which can happen on old Windows 10 installs. Install it from [Microsoft's .NET Framework 4.8 page](https://dotnet.microsoft.com/download/dotnet-framework/net48) and try again.
- **`'build.bat' is not recognized`**: the Command Prompt isn't in the right folder. Go back to step 3 and make sure the folder you open contains `build.bat`.

## Good to know

- **Updates:** a copy you built and run from its build folder doesn't check for updates. If you install it (it offers to install itself), the installed copy checks this project's releases once a day and offers newer official versions; turn this off in **General → Updates** if you want to keep running your own build.
- **Where things are:** `src/` holds the code (C# / WinForms), `lang/` the translations, and `tools/make_icon.ps1` generates the logo and icon.
- **To add a language:** copy `lang/en.txt` to `lang/xx.txt` (`xx` = the language code), translate the text after the `|` on each line (keep the numbers), add the language to the `Languages` list in `src/I18n.cs`, then build again.

Official releases are built by GitHub Actions from this repository's source code ([`.github/workflows/release.yml`](../../.github/workflows/release.yml)), not on a personal computer.

## Developer notes

- **Automated checks:** from the repository root, run `tests\run-tests.bat`. It builds GlucoWin's test runner from `src\` and `tests\` and runs it with fake data and no network.
- **A few tests at a time:** set `GLUCOWIN_TEST_ONLY` to the start of the test names first, for example `set GLUCOWIN_TEST_ONLY=Test_H5_`. A filtered run is for quick iteration only: it never reports "ALL PASSED" and never exits with 0, so it can't pass for a full run.
- **Releases:** how official releases are built, signed and published is in [RELEASING.md](../../RELEASING.md).
- **Audit reports:** the security and calculation audit reports are in this folder, for example [Calculation accuracy](CALCULATION_ACCURACY.md).

---

[← Back to the README](../../README.md) · [All guides](../../README.md#-documentation-and-help)
