# Translations and log messages

GlucoWin's code is written in English. English is also the reference language of the translations, and `log.txt` is
always English, whatever language the window shows.

## How translations work

- `lang/keys.txt` numbers every text shown in the app: `id|English text`.
- `lang/xx.txt` holds the same numbers for each other language: `id|translated text`. Spanish is `lang/es.txt`, like the
  others. There is no `en.txt`: the English text in `keys.txt` is the English translation.
- In the code, `I18n.T("English text")` returns the text in the chosen language. `I18n.T("Hello {0}", name)` formats it.
- A number that a language does not translate (or translates as an empty line) is shown in English.
- The numbers never change. Editing the English wording of a number keeps its translations attached; renumbering a text
  would lose them.
- In the files, a line break is written `\n`, a quote `\"` and a backslash `\\`.
- A text ending in a space (a label followed by a value, such as `Offline: `) keeps that space in every language, even
  when the translation file lost it.
- `build.bat` and `tests\run-tests.bat` embed every `lang\*.txt` file in the program.

### Same English, different words

Some languages need different words where English uses one. Spanish says *Baja* for a low alarm but *Bajo* for the low
range, and *Hora* for a clock column but *Tiempo* for a duration. Such a number carries a context in `keys.txt`:

```
35|Low
309@alarm|Low
```

The code asks for it with that context: `I18n.Tc("alarm", "Low")`. Plain `I18n.T("Low")` gives number 35. The contexts in
use are `alarm` (alarm names) and `clock` (the time-of-day column).

When the same English text is numbered twice without a context, every language must translate both numbers the same
way. If they differ, GlucoWin cannot know which one is meant: it shows the English text, writes the conflict to the
log, and the `Test_Eng13_TranslationsMatch9e67e07` test fails.

### Theme names

The built-in theme ids (`Theme.PresetNames`) are saved in `settings.json` and keep their original Spanish spelling
(`Oscuro`, `Océano`, `Personalizado`...), so existing settings keep working. They are never shown. `Theme.ShownName(id)`
gives the theme's name in the chosen language, through its English title (`Theme.TitleKey`).

## Adding a text

1. Write it in English in the code: `I18n.T("Your new text")`.
2. Add a line to `lang/keys.txt` with the next unused number: `1001|Your new text`.
3. Add the same number to every `lang/xx.txt` with its translation. Keep placeholders such as `{0}` as they are.
4. If the same English already exists with another meaning, and some language needs other words for it, give the new
   line a context (`1001@yourcontext|...`) and use `I18n.Tc("yourcontext", ...)`.
5. Build and run the tests. `Test_Eng13_CallSitesUseEnglishKeys` fails for a text in `I18n.T(...)` that is not in
   `keys.txt`.

## Adding a language

Copy `lang/keys.txt` to `lang/xx.txt` (`xx` = the language code). Remove any `@context` part from the numbers (write
`309|...`, not `309@alarm|...`), translate the text after each `|`, add the language to `Languages` in `src/I18n.cs`, and
build again.

## Writing an error message that is also logged

A message the user sees should also reach `log.txt` in English, and text that came from a server must never be changed
before the log removes secrets from it. Use `Msg`, which carries both versions:

```csharp
Error = Msg.T("Could not connect to Dexcom.");                 // GlucoWin's words: translated for the window, English for the log
Error = Msg.T("LibreLinkUp error ") + Msg.Plain(code + ": ")   // numbers and codes: the same in every language
      + Msg.External(serverMessage);                           // a server's or Windows' words: kept exactly as received
throw Msg.Tag(new IOException(m.Shown), m);                    // an exception whose message is shown: it carries the English twin
Log.E("Settings: " + Msg.LogMessage(ex));                      // logging an exception: its English twin, if it has one
```

- Never translate a finished message back into English, and never run a translated text through a pattern to make it
  English: the text may contain a secret that would then escape the mask.
- `Msg.External` keeps up to 300 characters of outside text in the log. Longer text is replaced by a note giving its
  length; it is never cut, because a cut could keep part of a secret.
- Log lines name things by fixed English values: `Source.LogName` (not the translated `Name`), alarm type codes (not
  `AlarmTypes.Name`).
- Don't log credentials, patient IDs, names, tokens or response bodies. `Safe.Redact` masks the configured secrets in every
  line as a last line of defence; it is not a reason to log them.
