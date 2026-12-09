# KUDUCK

Image & PDF tools, one duck away: a toolbox for pictures and PDFs on Windows, kept in an icon by the clock, with a
desktop duck for those who switch it on (Settings › The duck; off by default since 1.1, in four sizes).
Part of the KUDU family of free, open-source Windows apps by Azeem Bukhari.

## Working with Azeem (the owner)

- **Branches:** work on `main` and push to `main`. Ask before creating any other branch.
- **New features:** first say what you understood, and ask your doubts and suggestions, one question at a time.
  Only start building when Azeem says "build".
- **Look:** keep the app's current look. No redesigns unless asked.
- **About window credit:** "Made by Azeem, with Claude and ♥" (the heart in the accent colour). Keep it.
- **Commits:** author `Azeem Bukhari <12558389+azeembukhariprivate@users.noreply.github.com>`. Clear messages that say
  what changed and why. Don't put AI model names or versions in commits, code or docs.
- **Words:** the app's text, README and release notes use plain everyday words, not technical jargon.
- **Before pushing:** build and run the tests locally, and re-read the diff. After pushing, watch the GitHub Actions
  build until it's green; fix failures, never skip or disable a test to get green.

## How the app is built

- .NET 10 WPF app (`src/Kuduck`), published self-contained for win-x64. It doesn't use kudu-common.
- Some image work (e.g. background removal) runs in a Python helper (`helper/kuduck_helper.py`, built with
  PyInstaller in CI) using the `silueta.onnx` model downloaded during the build. Everything the helper is built with
  is in `helper/requirements-build.txt`, each at a fixed version with its checksum (installed with `--require-hashes`;
  remade with `uv pip compile ... --python-platform windows --python-version 3.12 --generate-hashes`, see its first lines).
- Results never overwrite the original files. PDF locking uses AES-256; passwords are never put on a command line.
- Updates are checked by version and checksum only.
- Other languages (1.2): `Services/Lang.cs` and `LangCommon.cs` are copies of kudu-common's (change both when one
  changes); `Views/LangUi.cs` is KUDUCK's own version of kudu-common's LangUi (the choice is kept in settings.json as
  `Language`). Each window is put into the chosen language as it's shown; the tray menu and messages built in code call
  `Lang.T`, and tool results are whole sentences (`ToolPage.Count` for "3 images"). Texts are in
  `src/Kuduck/Lang/<code>.txt`, listed and checked with kudu-common's `tools/lang.py list|check ../kuduck` (texts only
  in XAML are added by hand); when adding or changing a text, add it to every language file.
- Forms, signing and searchable scans (1.3): `Tools/PdfForms.cs` (`PdfForms` reads and fills form fields by their
  dictionaries, with /NeedAppearances so viewers draw the values; `PdfStamp` puts a PNG on a page; `TextLayer` writes the
  words Windows' OCR found (`WinRt.ReadPdfAsync`/`ReadImageAsync` give each word's box) as invisible text; `PdfFonts` uses
  Windows' fonts). Pages: `Views/FormPages.cs` (Fill form, Sign: drawn, typed or a picture, kept as signature.png in
  the data folder) and `OcrPage`. Texts only in XAML are kept by hand in the language files: after `tools/lang.py merge`,
  check they're still there.
- Watermarks (1.5): `Tools/Watermark.cs` (`Spot` for the nine places, `MarkSize` in percent of the photo's width, `Tiles`
  for a slanted mark repeated across, `Apply`: photos made full colour first (a black-and-white JPEG would turn a
  coloured mark white), `Shrink` never enlarges; results "name_watermarked"). `Views/WatermarkPage.cs`: words drawn by
  WPF (every language's letters shaped right) or a picture, a preview of the first photo, choices kept in settings.json
  as `Watermark`.
- PDF to images (1.6): `Tools/PdfPictures.cs` (`Pages` from "1-3, 5, 8-end" via `PdfEngine.ParseRanges`, `PixelWidth` from
  the page's width at 96/150/300 dpi, at most 10000 px; "name pages\name page 01.jpg", names in English; `Save` keeps the
  dpi in the picture); `WinRt.RenderPageAtDpiAsync` draws a page with Windows' PDF reader; `Views/PdfToImagesPage.cs`.
- Dragging pages (1.7): `PageOrder.Move` in `Tools/PdfEngine.cs` (the pages moved keep their own order, before or after
  the page dropped on; nothing changes when dropped on one of them); `PagesPage.Draggable` (left or right half of a tile).
- Portable copy (1.8): `Services/Portable.cs` (KUDUCK's own, like kudu-common's): `KUDUCK.portable` next to the exe (put
  in the portable zip by the workflow) makes `AppPaths.DataDir` the `Data` folder beside it (settings.json,
  signature.png); `Portable.Start()` (in `App.OnStartup`) copies `%AppData%\KUDUCK` there the first time. Temporary
  files stay in Windows' temp folder; "Start with Windows" still goes into the registry; updates open the release page
  instead of running the installer. `TestPortableCopy`.
- Commands for scripts (1.9): `Services/Commands.cs` (`--resize`, `--convert`, `--watermark` (words drawn by
  `WatermarkPage.DrawWords`), `--merge`, `--split`, `--compress-pdf`, `--images-to-pdf`, `--pdf-to-images` (Windows' PDF
  reader, `Program.PdfPages`), `--to` through `FileHelpers.OutputDirOverride`; one file failing names it and the rest
  go on; exit 0 done, 1 some couldn't, 2 wrong command line, 3 none). No passwords on a command line: locked PDFs are
  refused. `Services/Scripting.cs` and `cli/` are copies of kudu-common's (change both when one changes). `Program.Main`
  (`StartupObject`) runs them before the app starts (so not stopped by a running KUDUCK); `cli/` is built in the
  workflow as `KUDUCK.com` (in the installer and portable zip) and tried from PowerShell and a batch file. Output stays
  in English. `TestCommandLine`, `TestPictureCommands`, `TestPdfCommands`.
- `tests/Kuduck.Tests` makes real images and PDFs and checks every tool; see "Build it yourself" in the README for the
  full installer steps.

```
dotnet run --project tests/Kuduck.Tests
dotnet run --project src/Kuduck
```

## Releasing

1. Raise `<Version>` in `src/Kuduck/Kuduck.csproj`.
2. Commit and push to `main`.
3. GitHub Actions (`.github/workflows/build.yml`, Windows) tests and builds the app. When no release exists yet for that
   version it creates the `v` tag and publishes the installer and portable zip on the Releases page, plus a copy named
   `KUDUCK-Setup.exe` that the README's download button links to (`releases/latest/download/KUDUCK-Setup.exe`).
   Pushes that keep the same version only build.
