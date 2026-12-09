<p align="center">
  <img src="docs/logo.png" width="120" alt="KUDUCK logo">
</p>

<h1 align="center">KUDUCK</h1>
<p align="center"><b>Image &amp; PDF tools, one duck away.</b><br>
A toolbox for your pictures and PDFs on Windows, kept in a small icon by the clock, with a desktop duck if you'd like one.</p>

<p align="center">
  <a href="https://github.com/azeembukhariprivate/kuduck/releases/latest/download/KUDUCK-Setup.exe"><img src="https://img.shields.io/badge/Download-KUDUCK%20for%20Windows-2ea44f?style=for-the-badge" alt="Download KUDUCK for Windows"></a>
  <br>
  <sub>The installer for Windows 10 and 11, always the latest version · <a href="https://github.com/azeembukhariprivate/kuduck/releases/latest">portable zip and what's new</a></sub>
</p>

---

## What it does

KUDUCK sits in a small icon by the clock. **Click it** to open the toolbox.

If you'd like company, switch on **the duck** in Settings (or from the icon's menu): a yellow duck on your
desktop, in four sizes. **Click it** to open the toolbox, **drag it** anywhere, or **drop files on it** and KUDUCK
opens the right tool. The duck also suggests your last action (“You resized 3 photos to 1080 px — do it
again?”) so repeat jobs take one click.

**Image tools**
- **Resize** — by pixels, percent or presets (Full HD, square post, story, email…)
- **Convert** — JPG, PNG, WEBP, BMP, ICO, GIF, TIFF (also opens HEIC/AVIF photos)
- **Compress** — choose the quality, optionally remove hidden location/camera info
- **Watermark** — put your words (like “© 2026 Your name”) or a logo on many photos at once: in a corner, the middle or
  repeated across the photo, as big and as see-through as you like, with a preview; can make them smaller in the same go
- **Passport photo** — India, US, UK, UAE, India visa/OCI, Schengen, Canada, Pakistan or a custom size;
  finds the face automatically, white or light-blue background, digital file or 4×6 / A4 print sheet at 300 dpi
- **Remove background** — transparent PNG or a plain colour
- **Images → PDF** — A4, Letter or image-sized pages

**PDF tools**
- **Merge**, **Split** (every page, ranges or every N pages), **Compress**
- **PDF → Word**, **PDF → Excel**, **Word → PDF**
- **PDF → Images** — every page or the pages you choose, as JPG or PNG, sharp enough for the screen or for printing;
  each PDF's pictures go into a folder of their own next to it (works with locked PDFs too, given the password)
- **Pages** — rotate, reorder and delete pages with thumbnails; drag a page (or all the chosen ones) to where it should go
- **Lock / Unlock** — add or remove a password (locked PDFs use AES-256 encryption)
- **Scan → Text** — read the text from scanned PDFs and photos (OCR), shown in the window to copy, saved as a .txt file, and (if you like) as a PDF that looks like the scan but whose words you can search, select and copy in any PDF viewer
- **Fill form** — fill in a PDF form's boxes, ticks and lists; the filled-in copy stays a form
- **Sign** — put your signature on a PDF: draw it, type it in a handwriting font, or use a photo of it (KUDUCK remembers it), then click where it goes. This is a picture of your signature, like signing a printout, not a digital signature with a certificate

**Also:** light and dark mode, keep-on-top, start with Windows, update notices.

**Commands for scripts:** the picture and PDF tools also work from a console or a batch file, without a window.
Typed as `kuduck` in KUDUCK's folder, each one waits until it's done, writes plain lines a script can read, and ends
with an exit code: 0 done, 1 some files couldn't be done (each is named), 2 the command line was wrong, 3 none could.

```
kuduck --resize "a.jpg" "b.png" --width 1080          (or --percent 50; --height; --stretch)
kuduck --convert "photo.heic" --as jpg                 (jpg, png, webp, bmp, gif, tiff, ico; --quality 1-100)
kuduck --watermark "1.jpg" "2.jpg" --text "© 2026 Me"  (or --picture logo.png; --place, --across, --size, --strength)
kuduck --merge "a.pdf" "b.pdf" --name "both"
kuduck --split "book.pdf" --pages "1-3, 4-end"         (without --pages: each page)
kuduck --compress-pdf "scan.pdf" --level strong        (light, medium, strong)
kuduck --images-to-pdf "p1.jpg" "p2.jpg" --page a4     (a4, letter, fit; --margin in mm)
kuduck --pdf-to-images "report.pdf" --dpi 300 --as png (--pages "1-3, 5")
kuduck --help
```

Results go beside the originals as usual (or into the folder given with `--to`), never over them. Photos lose their
hidden camera, place and date details unless you add `--keep-details`. Password-protected PDFs are left to the window:
passwords aren't taken on a command line, where other programs could see them.

**In your language:** English, Malayalam (മലയാളം), Hindi (हिन्दी), Tamil (தமிழ்), Spanish, French, German and Arabic (with the windows mirrored for right-to-left). KUDUCK starts in the same language as Windows when it has it; choose another in Settings.

## Private by design

Everything runs **on your PC**. No files are uploaded and no account is needed. The only time KUDUCK
goes online is to check this page for a newer version (you can turn that off in Settings).

## Updates

KUDUCK checks this project's Releases page shortly after it starts and then once a day while it runs
(or any time with **Settings → Check now**). When a new version is out:

- a **Windows notification** appears once from the icon by the clock,
- the **duck**, if it's switched on, says so in its speech bubble, with **Update** and **Later** buttons,
- the **home screen** shows a banner with **Update now** and **What's new**.

**Update** downloads the new installer from this repository's Releases page, checks it against the
checksum GitHub publishes, installs it quietly (no admin prompt, settings kept) and reopens KUDUCK.
In a portable copy it opens the release page instead, so you can download the new portable zip.

## Install

1. [Download the installer](https://github.com/azeembukhariprivate/kuduck/releases/latest/download/KUDUCK-Setup.exe) (`KUDUCK-Setup.exe`, always the latest version). It's also on the [latest release](https://github.com/azeembukhariprivate/kuduck/releases/latest) as `KUDUCK-Setup-x.y.z.exe`.
2. Run it. KUDUCK installs **for your user only**, so it doesn't ask for administrator rights.
3. Windows may show *“Windows protected your PC”* because the installer isn't code-signed.
   Click **More info → Run anyway**.

Or take the portable copy instead: `KUDUCK-x.y.z-portable.zip` on the
[latest release](https://github.com/azeembukhariprivate/kuduck/releases/latest). Unzip it anywhere (a USB stick, say)
and run `KUDUCK.exe`. Nothing is installed: it keeps its settings and your saved signature in a `Data` folder next to
it, and the first time it brings along what KUDUCK already keeps on that PC. (Delete `KUDUCK.portable` to have it use
Windows' usual place instead. "Start KUDUCK when Windows starts", when switched on, still goes into Windows.)

Requirements: Windows 10 (1809 or newer) or Windows 11, 64-bit.

Notes:
- **Word → PDF** uses Microsoft Word if it's installed, or the free LibreOffice.
- **Scan → Text** uses the text recognition built into Windows, in your Windows display languages.
- KUDUCK never asks for administrator rights. If you choose a protected folder (like Program Files)
  as the save location, pick another folder or run KUDUCK as administrator yourself.

## Publishing a new version

1. Change `<Version>` in `src/Kuduck/Kuduck.csproj` (for example `1.1.0`).
2. Commit and push to `main`.
3. GitHub Actions builds the installer and the portable zip. When no release exists yet for that version, it creates the `v` tag and publishes both on the Releases page after a few minutes. Pushes that keep the same version only check that the app compiles. (Publishing a release by hand on GitHub still works too: both are attached to it.)

To test an installer without publishing, open **Actions → Build → Run workflow** and download the
installer and portable zip from the finished run.

## Build it yourself

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download) and, for the installer,
Python 3.12 and [Inno Setup 6](https://jrsoftware.org/isinfo.php).

```powershell
dotnet run --project src/Kuduck            # run the app

# full installer (same steps as .github/workflows/build.yml)
dotnet publish src/Kuduck/Kuduck.csproj -c Release -r win-x64 --self-contained true -o publish
pip install --require-hashes -r helper/requirements-build.txt
pyinstaller helper/kuduck_helper.py --name kuduck_helper --onedir --console --distpath build/helper
xcopy /e /i build\helper\kuduck_helper publish\helper
mkdir publish\Assets\models
curl -L -o publish\Assets\models\silueta.onnx https://github.com/danielgatis/rembg/releases/download/v0.0.0/silueta.onnx
iscc installer\kuduck.iss
```

The tests (`dotnet run --project tests/Kuduck.Tests`, any OS) make real images and PDFs and check resizing,
converting, merging, splitting, rearranging, locking (AES-256) and unlocking, and that results never overwrite
the originals.

## Project layout

```
src/Kuduck/          the Windows app (C#, WPF)
tests/Kuduck.Tests/  tests for the image and PDF engines
  Views/             duck, widget and tool pages
  Tools/             image, PDF, passport, OCR and conversion engines
  Services/          settings, history, start-with-Windows, updates, theme, languages
  Lang/              the texts in each language (English, a tab, the translation)
helper/              PDF → Word / Excel converter (Python), bundled into the installer
installer/           Inno Setup script
tools/make_icon.py   regenerates the icon and logo
```

## Licence

KUDUCK is released under the [MIT licence](LICENSE). It uses open-source components listed in
[THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt).

Created by Azeem.

The names and logos aren't part of the licence: a changed copy needs a name and logo of its own. See [TRADEMARKS.md](TRADEMARKS.md).
