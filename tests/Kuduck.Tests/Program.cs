// Tests of KUDUCK's tools with real pictures and PDFs made by the tests: merging, splitting, rearranging, locking,
// forms, signing, searchable scans, never overwriting originals, file names, the duck and the languages.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using ImageMagick;
using Kuduck.Services;
using Kuduck.Tools;
using PdfSharp.Drawing;
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;

namespace Kuduck.Tests
{
    public static class Program
    {
        /// <summary>How many tests failed.</summary>
        private static int _failed;
        /// <summary>How many tests passed.</summary>
        private static int _passed;
        /// <summary>A temporary folder for the tests' files, removed at the end.</summary>
        private static string _root;

        /// <summary>Runs every method named Test..., and ends with 0 when all passed.</summary>
        public static int Main()
        {
            _root = Path.Combine(Path.GetTempPath(), "kuduck-tests-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(_root);
            try
            {
                foreach (var m in typeof(Program).GetMethods(BindingFlags.NonPublic | BindingFlags.Static).Where(m => m.Name.StartsWith("Test")))
                {
                    try
                    {
                        m.Invoke(null, null);
                        _passed++;
                        Console.WriteLine("PASS " + m.Name);
                    }
                    catch (TargetInvocationException ex)
                    {
                        _failed++;
                        Console.WriteLine("FAIL " + m.Name + ": " + ex.InnerException);
                    }
                }
            }
            finally
            {
                try { Directory.Delete(_root, true); }
                catch { /* ignore */ }
            }
            Console.WriteLine($"{_passed} passed, {_failed} failed");
            return _failed == 0 ? 0 : 1;
        }

        /// <summary>The duck is off unless switched on, and comes in four sizes.</summary>
        private static void TestDuckIsOffUnlessSwitchedOnAndComesInFourSizes()
        {
            AppSettings fresh = new AppSettings();
            Check(!fresh.ShowDuck, "a new install has no duck on the desktop");
            Check(fresh.DuckSize == 1, "the duck starts at its usual size");
            // Settings saved by an earlier version have no word about the duck: it's off there too.
            AppSettings old = System.Text.Json.JsonSerializer.Deserialize<AppSettings>("{\"DarkMode\":true,\"PinOnTop\":false}");
            Check(!old.ShowDuck && old.DuckSize == 1 && !old.WelcomeShown && old.DarkMode, "earlier settings: duck off, the rest kept");
            Check(DuckSizes.All.Length == 4, "four sizes");
            foreach ((string key, string name, double size) in DuckSizes.All)
            {
                Check(DuckSizes.SizeOf(key) == size && DuckSizes.KeyOf(size) == key, "size " + name);
                Check(size >= 0.5 && size <= 2.5, name + " is a sensible size");
            }
            Check(DuckSizes.Nearest(double.NaN) == 1 && DuckSizes.Nearest(-5) == 0.7 && DuckSizes.Nearest(99) == 1.9 && DuckSizes.Nearest(1.3) == 1.4,
                "a strange number in the settings file becomes the nearest size");
            Check(DuckSizes.SizeOf("nonsense") == 1, "an unknown size name is the usual size");
        }

        // ---------------------------------------------------------------- portable copy

        /// <summary>A portable copy keeps its files in Data next to it, bringing this PC's along the first time.</summary>
        private static void TestPortableCopy()
        {
            string app = Folder("portable-app");
            string usual = Folder("portable-usual");
            File.WriteAllText(Path.Combine(usual, "settings.json"), "{\"DarkMode\":true,\"DuckSize\":1.4}");
            File.WriteAllBytes(Path.Combine(usual, "signature.png"), new byte[] { 1, 2, 3 });
            Directory.CreateDirectory(Path.Combine(usual, "more"));
            File.WriteAllText(Path.Combine(usual, "more", "note.txt"), "kept");
            Portable.UseForTests(app, usual);
            try
            {
                // Without the marker nothing changes: the usual folder, and starting copies nothing.
                Check(!Portable.IsOn, "an installed copy isn't portable");
                Equal(usual, AppPaths.DataDir, "an installed copy keeps its files in the usual place");
                Portable.Start();
                Check(!Directory.Exists(Path.Combine(app, "Data")), "an installed copy makes no Data folder");

                File.WriteAllText(Path.Combine(app, Portable.Marker), "portable");
                string data = Path.Combine(app, "Data");
                Check(Portable.IsOn, "the marker makes it portable");
                Equal(data, AppPaths.DataDir, "a portable copy keeps its files next to it");
                Equal(Path.Combine(data, "settings.json"), SettingsStore.FilePath, "its settings too");
                Portable.Start();
                Check(File.Exists(Path.Combine(data, "signature.png")) && File.ReadAllText(Path.Combine(data, "more", "note.txt")) == "kept",
                    "the first start brings this PC's files along");
                Check(!Directory.Exists(data + ".unfinished"), "nothing half-copied is left");
                SettingsStore.Load();
                Check(SettingsStore.Current.DarkMode && SettingsStore.Current.DuckSize == 1.4, "and its settings");

                // Changes stay with the portable copy, and later starts don't copy again.
                SettingsStore.Current.DarkMode = false;
                SettingsStore.Save();
                Check(File.ReadAllText(Path.Combine(usual, "settings.json")).Contains("true"), "the PC's own settings are left as they were");
                File.WriteAllText(Path.Combine(usual, "later.txt"), "new");
                Portable.Start();
                Check(!File.Exists(Path.Combine(data, "later.txt")), "later starts don't copy again");
                SettingsStore.Load();
                Check(!SettingsStore.Current.DarkMode, "the portable copy's own settings are read");

                // A portable copy on a PC where KUDUCK never ran starts with an empty Data folder.
                string app2 = Folder("portable-app2");
                File.WriteAllText(Path.Combine(app2, Portable.Marker), "portable");
                Portable.UseForTests(app2, Path.Combine(usual, "not-there"));
                Portable.Start();
                Check(Directory.Exists(Path.Combine(app2, "Data")) && Directory.GetFileSystemEntries(Path.Combine(app2, "Data")).Length == 0,
                    "a new PC: an empty Data folder");
            }
            finally
            {
                Portable.UseForTests(null, null);
                SettingsStore.Load(); // back to this PC's settings (or the usual ones)
            }
        }

        // ---------------------------------------------------------------- watermarks

        /// <summary>Where a mark goes, how big it is, and the copies across a photo.</summary>
        private static void TestWatermarkPlacesSizesAndTiles()
        {
            Equal(18, Watermark.Gap(800, 600), "the gap is 3% of the shorter side");
            Equal((18, 18), Watermark.Spot(MarkPlace.TopLeft, 800, 600, 200, 50), "top left, a gap from the edges");
            Equal((300, 18), Watermark.Spot(MarkPlace.Top, 800, 600, 200, 50), "top, in the middle");
            Equal((582, 532), Watermark.Spot(MarkPlace.BottomRight, 800, 600, 200, 50), "bottom right");
            Equal((300, 275), Watermark.Spot(MarkPlace.Middle, 800, 600, 200, 50), "the middle");
            Equal((18, 275), Watermark.Spot(MarkPlace.Left, 800, 600, 200, 50), "left");
            Equal((0, 0), Watermark.Spot(MarkPlace.BottomRight, 100, 100, 300, 300), "a mark bigger than the photo starts at its corner");
            Equal((200, 50), Watermark.MarkSize(800, 600, 400, 100, 25), "a quarter of the photo's width, its shape kept");
            Equal((60, 540), Watermark.MarkSize(800, 600, 100, 900, 50), "a tall logo is never taller than 90% of the photo");
            Equal((16, 4), Watermark.MarkSize(800, 600, 400, 100, 0), "at least 2%");
            Equal((720, 180), Watermark.MarkSize(800, 600, 400, 100, 500), "at most 90%");
            var tiles = Watermark.Tiles(800, 600, 100, 40);
            Check(tiles.Count > 20, "many copies across the photo: " + tiles.Count);
            Check(tiles.Min(t => t.X) <= 0 && tiles.Min(t => t.Y) <= 0 && tiles.Max(t => t.X + 100) >= 800 && tiles.Max(t => t.Y + 40) >= 600 - 88,
                "from edge to edge");
            Check(tiles.Select(t => t.Y).Distinct().Count() >= 6, "in rows");
            Check(Watermark.Places.Count == 9 && Watermark.Places["br"] == MarkPlace.BottomRight && Watermark.Places["m"] == MarkPlace.Middle, "the nine places by name");
        }

        /// <summary>A mark goes on real photos, new files are saved, and the originals are left as they were.</summary>
        private static void TestWatermarkOnPhotos()
        {
            string dir = Path.Combine(_root, "watermark");
            Directory.CreateDirectory(dir);
            string photo = Path.Combine(dir, "beach.jpg");
            using (var img = new MagickImage(new MagickColor(120, 120, 120), 800, 600)) { img.Quality = 95; img.Write(photo); }
            byte[] before = File.ReadAllBytes(photo);
            byte[] mark;
            using (var m = new MagickImage(new MagickColor(255, 0, 0, 255), 400, 100)) { m.Format = MagickFormat.Png; mark = m.ToByteArray(); }

            (byte R, byte G, byte B) At(string file, int x, int y)
            {
                using (var img = new MagickImage(file))
                {
                    var c = img.GetPixels().GetPixel(x, y).ToColor();
                    return ((byte)c.R, (byte)c.G, (byte)c.B);
                }
            }
            bool Red((byte R, byte G, byte B) c) => c.R > 200 && c.G < 60 && c.B < 60;
            bool Grey((byte R, byte G, byte B) c) => Math.Abs(c.R - 120) < 12 && Math.Abs(c.G - 120) < 12 && Math.Abs(c.B - 120) < 12;

            // Bottom right, a quarter of the width, not see-through: the mark is 200 × 50 at (582, 532).
            var job = new WatermarkJob { Mark = mark, Place = MarkPlace.BottomRight, SizePercent = 25, Strength = 100 };
            string out1 = Watermark.Process(photo, job);
            Check(File.Exists(out1) && Path.GetFileName(out1) == "beach_watermarked.jpg", "a new file next to the original: " + Path.GetFileName(out1));
            Check(File.ReadAllBytes(photo).SequenceEqual(before), "the original isn't changed");
            Check(Red(At(out1, 680, 556)), "the mark is in the bottom right corner, in its own colour on a black-and-white photo: " + At(out1, 680, 556));
            Check(Grey(At(out1, 100, 100)) && Grey(At(out1, 560, 556)), "the rest of the photo is as it was");
            int[] size = ImageEngine.Dimensions(out1);
            Check(size[0] == 800 && size[1] == 600, "the same size");

            string out2 = Watermark.Process(photo, job);
            Check(out2 != out1 && File.Exists(out1) && File.Exists(out2), "doing it again makes another file, never over the first: " + Path.GetFileName(out2));

            // Half strength: the photo shows through.
            var half = Watermark.Process(photo, new WatermarkJob { Mark = mark, Place = MarkPlace.TopLeft, SizePercent = 25, Strength = 50, Format = "png" });
            Check(half.EndsWith(".png"), "saved as PNG when asked");
            var c2 = At(half, 100, 40);
            Check(c2.R > 160 && c2.R < 210 && c2.G > 40 && c2.G < 85, "half see-through: " + c2);

            // Across the whole photo: copies of the mark everywhere.
            var across = Watermark.Process(photo, new WatermarkJob { Mark = mark, Across = true, SizePercent = 20, Strength = 100 });
            using (var img = new MagickImage(across))
            {
                var pixels = img.GetPixels();
                int red = 0, total = 0;
                for (int y = 0; y < 600; y += 20)
                    for (int x = 0; x < 800; x += 20)
                    {
                        var c = pixels.GetPixel(x, y).ToColor();
                        total++;
                        if (c.R > 200 && c.G < 80) red++;
                    }
                Check(red > total / 10 && red < total * 3 / 4, $"marks across the photo, with the photo between them ({red} of {total} spots)");
                bool Has(int x0, int y0) { for (int y = y0; y < y0 + 300; y += 10) for (int x = x0; x < x0 + 400; x += 10) { var c = pixels.GetPixel(x, y).ToColor(); if (c.R > 200 && c.G < 80) return true; } return false; }
                Check(Has(0, 0) && Has(400, 0) && Has(0, 300) && Has(400, 300), "in every quarter of the photo");
            }

            // Made smaller in the same go, never bigger.
            var small = Watermark.Process(photo, new WatermarkJob { Mark = mark, MaxSide = 400 });
            size = ImageEngine.Dimensions(small);
            Check(size[0] == 400 && size[1] == 300, "made smaller to fit 400 px: " + size[0] + " × " + size[1]);
            var notBigger = Watermark.Process(photo, new WatermarkJob { Mark = mark, MaxSide = 4000 });
            size = ImageEngine.Dimensions(notBigger);
            Check(size[0] == 800 && size[1] == 600, "never made bigger");

            // A photo taken on its side is turned upright first, so the mark lands in the corner seen.
            string turned = Path.Combine(dir, "turned.jpg");
            using (var img = new MagickImage(new MagickColor(120, 120, 120), 600, 400))
            {
                var exif = new ExifProfile();
                exif.SetValue(ExifTag.Orientation, (ushort)6); // taken on its side: shown turned a quarter to the right
                img.SetProfile(exif);
                img.Orientation = OrientationType.RightTop; // both, or the flag is written as unknown
                img.Write(turned);
            }
            var outTurned = Watermark.Process(turned, job);
            size = ImageEngine.Dimensions(outTurned);
            Check(size[0] == 400 && size[1] == 600, "turned upright: " + size[0] + " × " + size[1]);

            Check(Watermark.Preview(photo, job, 300).Length > 100, "a small preview");
            bool refused = false;
            try { Watermark.Process(photo, new WatermarkJob()); }
            catch (InvalidOperationException) { refused = true; }
            Check(refused, "no mark chosen: nothing is saved");
        }

        // ---------------------------------------------------------------- pages in order by dragging

        /// <summary>Dragging pages: one page, or the chosen ones together, before or after another.</summary>
        private static void TestPagesMovedByDragging()
        {
            var pages = new List<string> { "1", "2", "3", "4", "5", "6" };
            string Order(IEnumerable<string> p) => string.Join(",", p);
            Equal("1,2,5,3,4,6", Order(PageOrder.Move(pages, new[] { 4 }, 2, false)), "page 5 dropped before page 3");
            Equal("1,2,3,5,4,6", Order(PageOrder.Move(pages, new[] { 4 }, 2, true)), "page 5 dropped after page 3");
            Equal("2,3,4,5,6,1", Order(PageOrder.Move(pages, new[] { 0 }, 5, true)), "the first page to the end");
            Equal("6,1,2,3,4,5", Order(PageOrder.Move(pages, new[] { 5 }, 0, false)), "the last page to the front");
            Equal("1,3,2,5,4,6", Order(PageOrder.Move(PageOrder.Move(pages, new[] { 1 }, 2, true), new[] { 3 }, 4, true)), "two drags one after the other");
            Equal("2,4,1,3,5,6", Order(PageOrder.Move(pages, new[] { 4, 0, 2 }, 3, true)), "the chosen pages move together, in their own order");
            Equal(Order(pages), Order(PageOrder.Move(pages, new[] { 1, 2 }, 2, false)), "dropped onto one of the pages being moved: nothing changes");
            Equal(Order(pages), Order(PageOrder.Move(pages, new int[0], 2, false)), "nothing being moved");
            Equal(Order(pages), Order(PageOrder.Move(pages, new[] { 9 }, 2, false)), "a page that isn't there");
            Equal("1,2,3,4,5,6", Order(pages), "the list given isn't changed");
        }

        // ---------------------------------------------------------------- PDF pages as pictures

        /// <summary>Which pages, how wide, what they're called and where they go; a drawn page saved as JPG and PNG.</summary>
        private static void TestPdfPagesAsPictures()
        {
            Equal("0,1,2,3", string.Join(",", PdfPictures.Pages("", 4, true)), "every page");
            Equal("0,1,2,4,7,8,9", string.Join(",", PdfPictures.Pages("1-3, 5, 8-end", 10, false)), "some pages, counted from 0");
            Equal("1,2,3", string.Join(",", PdfPictures.Pages("2-4, 3", 10, false)), "each page once, in order");
            Check(PdfPictures.Pages("5-9", 4, false) == null && PdfPictures.Pages("x", 4, false) == null, "pages the PDF hasn't, or nonsense: refused");

            // An A4 page is 793.7 wide in 1/96 inch: 794 px for the screen, 1240 px at 150 dpi, 2480 px for printing.
            Equal(794u, PdfPictures.PixelWidth(793.7, 96), "A4 for the screen");
            Equal(1240u, PdfPictures.PixelWidth(793.7, 150), "A4, good");
            Equal(2480u, PdfPictures.PixelWidth(793.7, 300), "A4 for printing");
            Equal((uint)PdfPictures.MaxWidth, PdfPictures.PixelWidth(50000, 300), "a huge poster page is kept to a sensible width");

            Equal("report page 07.jpg", PdfPictures.PageName(Path.Combine("Docs", "report.pdf"), 6, 12, ".jpg"), "two digits, so they stay in order");
            Equal("book page 007.png", PdfPictures.PageName("book.pdf", 6, 250, ".png"), "three digits for a long PDF");

            string dir = Path.Combine(_root, "pdfpictures");
            Directory.CreateDirectory(dir);
            string pdf = Path.Combine(dir, "report.pdf");
            File.WriteAllText(pdf, "not read here");
            string folder = PdfPictures.FolderFor(pdf);
            Equal(Path.Combine(dir, "report pages"), folder, "a folder of its own next to the PDF");
            Check(!Directory.Exists(folder), "not made until something is saved");

            byte[] page;
            using (var img = new MagickImage(MagickColors.White, 620, 877))
            {
                new ImageMagick.Drawing.Drawables().FillColor(MagickColors.Navy).Rectangle(60, 60, 560, 160).Draw(img);
                img.Format = MagickFormat.Png;
                page = img.ToByteArray();
            }
            string jpg = PdfPictures.Save(page, folder, PdfPictures.PageName(pdf, 0, 3, ".png"), "jpg", 150);
            Equal(Path.Combine(folder, "report page 01.jpg"), jpg, "saved as JPG in the folder");
            using (var back = new MagickImage(jpg))
            {
                Check(back.Width == 620 && back.Height == 877, "the page's own size");
                Check(Math.Abs(back.Density.X - 150) < 1, "it says its sharpness, so it prints at the page's size: " + back.Density);
                var c = back.GetPixels().GetPixel(300, 100).ToColor();
                Check(c.B > 90 && c.R < 40, "what's on the page is in the picture");
            }
            string again = PdfPictures.Save(page, folder, PdfPictures.PageName(pdf, 0, 3, ".png"), "jpg", 150);
            Check(again != jpg && File.Exists(jpg) && File.Exists(again), "never saved over another picture: " + Path.GetFileName(again));
            string png = PdfPictures.Save(page, folder, PdfPictures.PageName(pdf, 1, 3, ".png"), "png", 300);
            Check(png.EndsWith("report page 02.png") && new MagickImageInfo(png).Format == MagickFormat.Png, "saved as PNG when asked");
            Equal(Path.Combine(dir, "report pages (2)"), PdfPictures.FolderFor(pdf), "the next time, another folder");
        }

        // ================================================================== helpers

        // ---------------------------------------------------------------- other languages

        /// <summary>Every language file has every text, and only texts that are used.</summary>
        private static void TestEveryLanguageFileIsWholeAndUsed()
        {
            string dir = AppContext.BaseDirectory;
            while (dir != null && !Directory.Exists(Path.Combine(dir, "src", "Kuduck", "Lang"))) dir = Path.GetDirectoryName(dir);
            Check(dir != null, "src/Kuduck/Lang is found");
            string langDir = Path.Combine(dir, "src", "Kuduck", "Lang");
            string Holes(string t) => string.Join(",", System.Text.RegularExpressions.Regex.Matches(t, @"\{\d\}").Select(m => m.Value).Distinct().OrderBy(x => x));
            var counts = Lang.All.Where(l => l.Code != "en").Select(l => File.ReadAllLines(Path.Combine(langDir, l.Code + ".txt")).Length).ToList();
            Check(counts.All(c => c == counts[0] && c > 100), "every language has every text: " + string.Join(", ", counts));
            foreach (var (code, _) in Lang.All.Where(l => l.Code != "en"))
                foreach (string line in File.ReadAllLines(Path.Combine(langDir, code + ".txt")))
                {
                    int tab = line.IndexOf('\t');
                    Check(tab > 0 && tab < line.Length - 1 && line.IndexOf('\t', tab + 1) < 0, code + ": one English text and one translation: " + line);
                    Check(Holes(line.Substring(0, tab)) == Holes(line.Substring(tab + 1)), code + ": the same places to fill in: " + line);
                }
            try
            {
                foreach (var (code, settings) in new[] { ("ml", "ക്രമീകരണങ്ങൾ"), ("hi", "सेटिंग्स"), ("es", "Ajustes"), ("fr", "Paramètres"), ("ar", "الإعدادات") })
                {
                    Lang.Load(code, new[] { File.ReadAllText(Path.Combine(langDir, code + ".txt")) });
                    Equal(code, Lang.Current, code + " loaded");
                    Equal(settings, Lang.T("Settings"), code + ": Settings");
                    Check(Lang.T("{0} files", 3) != "3 files", code + ": counts in the language");
                    Equal("Something nobody wrote down", Lang.T("Something nobody wrote down"), code + ": unknown text stays as it is");
                }
                Check(Lang.RightToLeft, "Arabic is right to left");
            }
            finally
            {
                Lang.Load("en", null);
            }
            Equal("Settings", Lang.T("Settings"), "English unchanged");
        }

        /// <summary>Fails the test with `what` when the condition is false.</summary>
        private static void Check(bool condition, string what)
        {
            if (!condition) throw new Exception("Check failed: " + what);
        }

        /// <summary>Fails the test when the two values differ.</summary>
        private static void Equal<T>(T expected, T actual, string what)
        {
            if (!EqualityComparer<T>.Default.Equals(expected, actual)) throw new Exception($"{what}: expected {expected}, got {actual}");
        }

        /// <summary>A new folder for one test.</summary>
        private static string Folder(string name)
        {
            var dir = Path.Combine(_root, name + "-" + Guid.NewGuid().ToString("N").Substring(0, 6));
            Directory.CreateDirectory(dir);
            return dir;
        }

        /// <summary>A PDF whose pages have these widths (in points), so each page can be recognised later.</summary>
        private static string MakePdf(string path, params int[] widths)
        {
            using (var doc = new PdfDocument())
            {
                foreach (var w in widths)
                {
                    var page = doc.AddPage();
                    page.Width = XUnit.FromPoint(w);
                    page.Height = XUnit.FromPoint(500);
                    using (var g = XGraphics.FromPdfPage(page)) g.DrawRectangle(XBrushes.SteelBlue, 10, 10, w / 2, 100);
                }
                doc.Save(path);
            }
            return path;
        }

        /// <summary>The width of each page of a PDF.</summary>
        private static List<int> Widths(string path, string password = null)
        {
            using (var doc = string.IsNullOrEmpty(password) ? PdfReader.Open(path, PdfDocumentOpenMode.Import) : PdfReader.Open(path, password, PdfDocumentOpenMode.Import))
                return doc.Pages.Cast<PdfPage>().Select(p => (int)Math.Round(p.Width.Point)).ToList();
        }

        /// <summary>Makes a picture of a size.</summary>
        private static string MakeImage(string path, int width, int height)
        {
            using (var img = new MagickImage(MagickColors.OrangeRed, (uint)width, (uint)height)) img.Write(path);
            return path;
        }

        // ================================================================== commands for scripts

        /// <summary>Runs a command, keeping what it writes.</summary>
        private static (int Code, string Output) Command(params string[] args)
        {
            var output = new StringWriter();
            ScriptOutput.Capture = output;
            try { return (Commands.Run(args), output.ToString()); }
            finally { ScriptOutput.Capture = null; }
        }

        /// <summary>The command line: what counts as a command, and mistakes refused (exit 2) before anything is done.</summary>
        private static void TestCommandLine()
        {
            Check(Commands.IsScript(new[] { "--resize", "a.jpg" }) && Commands.IsScript(new[] { "--HELP" }), "commands are noticed");
            Check(!Commands.IsScript(new[] { "--startup" }) && !Commands.IsScript(new[] { "a.pdf" }) && !Commands.IsScript(new string[0]),
                "starting with Windows and opening files still start the app");
            var (code, output) = Command("--help");
            Equal(0, code, "help");
            Check(output.StartsWith("KUDUCK ") && output.Contains("--pdf-to-images") && output.Contains("Exit codes"), "help text");
            Equal(2, Command("--resize", "a.jpg").Code, "no size");
            Equal(2, Command("--resize", "a.jpg", "--width", "10", "--percent", "5").Code, "two kinds of size");
            Equal(2, Command("--resize", "a.jpg", "--width", "10", "--stretch").Code, "stretching needs both sides");
            Equal(2, Command("--convert", "a.jpg").Code, "no kind to convert to");
            Equal(2, Command("--convert", "a.jpg", "--as", "psd").Code, "a kind it doesn't make");
            Equal(2, Command("--watermark", "a.jpg").Code, "no mark");
            Equal(2, Command("--watermark", "a.jpg", "--text", "x", "--picture", "y.png").Code, "two marks");
            Equal(2, Command("--watermark", "a.jpg", "--text", "x", "--place", "somewhere").Code, "a place it doesn't know");
            Equal(2, Command("--merge", "a.pdf").Code, "one PDF to merge");
            Equal(2, Command("--split").Code, "nothing to split");
            Equal(2, Command("--compress-pdf", "a.pdf", "--level", "huge").Code, "a level it doesn't know");
            Equal(2, Command("--pdf-to-images", "a.pdf", "--dpi", "72").Code, "a sharpness it doesn't offer");
            Equal(2, Command("--merge", "a.pdf", "b.pdf", "--password", "x").Code, "no passwords on a command line");
            Equal(3, Command("--resize", Path.Combine(_root, "not-there.jpg"), "--width", "10").Code, "a missing picture");
        }

        /// <summary>The picture commands make new files, never over the originals.</summary>
        private static void TestPictureCommands()
        {
            var dir = Folder("cmd-pictures");
            var photo = MakeImage(Path.Combine(dir, "photo.jpg"), 400, 200);
            var before = File.ReadAllBytes(photo);

            Equal(0, Command("--resize", photo, "--width", "100").Code, "resized");
            var resized = Path.Combine(dir, "photo_kuduck.jpg");
            Equal("100x50", string.Join("x", ImageEngine.Dimensions(resized)), "the shape kept");
            Equal(0, Command("--resize", photo, "--width", "100", "--height", "100", "--stretch").Code, "stretched");
            Equal("100x100", string.Join("x", ImageEngine.Dimensions(Path.Combine(dir, "photo_kuduck (2).jpg"))), "stretched to fit");

            var to = Path.Combine(dir, "smaller");
            var (code, output) = Command("--resize", photo, "--percent", "50", "--to", to);
            Equal(0, code, "into a folder");
            Equal("200x100", string.Join("x", ImageEngine.Dimensions(Path.Combine(to, "photo_kuduck.jpg"))), "half the size, in --to: " + output);

            Equal(0, Command("--convert", photo, "--as", "png").Code, "converted");
            Check(File.Exists(Path.Combine(dir, "photo.png")), "a PNG beside it");

            var logo = MakeImage(Path.Combine(dir, "logo.png"), 40, 20);
            Equal(0, Command("--watermark", photo, "--picture", logo, "--place", "top-left").Code, "a picture mark");
            Check(File.Exists(Path.Combine(dir, "photo_watermarked.jpg")), "marked copy");
            var drawn = new List<string>();
            Commands.DrawWords = (words, black) => { drawn.Add(words + (black ? " black" : " white")); return File.ReadAllBytes(logo); };
            try
            {
                Equal(0, Command("--watermark", photo, "--text", " © Azeem ", "--black", "--across", "--as", "png").Code, "a words mark");
            }
            finally { Commands.DrawWords = null; }
            Equal("© Azeem black", drawn.Single(), "the words drawn once");
            Check(File.Exists(Path.Combine(dir, "photo_watermarked.png")), "marked copy as PNG");

            // One picture that can't be read: named, the rest done, exit 1.
            var broken = Path.Combine(dir, "broken.jpg");
            File.WriteAllText(broken, "not a picture");
            (code, output) = Command("--convert", photo, broken, "--as", "webp");
            Equal(1, code, "one of two failed");
            Check(output.Contains("broken.jpg:") && output.Contains("1 file done, 1 couldn't be."), "named: " + output);
            Check(File.ReadAllBytes(photo).SequenceEqual(before), "the original is never changed");
        }

        /// <summary>The PDF commands.</summary>
        private static void TestPdfCommands()
        {
            var dir = Folder("cmd-pdfs");
            var a = MakePdf(Path.Combine(dir, "a.pdf"), 200, 210);
            var b = MakePdf(Path.Combine(dir, "b.pdf"), 220, 230, 240);

            var (code, output) = Command("--merge", a, b, "--name", "both");
            Equal(0, code, "merged: " + output);
            Equal("200,210,220,230,240", string.Join(",", Widths(Path.Combine(dir, "both.pdf"))), "pages in order");

            (code, output) = Command("--split", b, "--pages", "1, 2-end");
            Equal(0, code, "split: " + output);
            Equal("220", string.Join(",", Widths(Path.Combine(dir, "b_page1.pdf"))), "first part");
            Equal("230,240", string.Join(",", Widths(Path.Combine(dir, "b_pages2-3.pdf"))), "second part");
            Equal(2, Command("--split", b, "--pages", "7").Code, "pages that don't fit");
            var each = Path.Combine(dir, "each");
            Equal(0, Command("--split", a, "--to", each).Code, "each page");
            Equal(2, Directory.GetFiles(each, "*.pdf").Length, "a file per page");

            Equal(0, Command("--compress-pdf", a, "--level", "strong").Code, "compressed");
            Check(File.Exists(Path.Combine(dir, "a_compressed.pdf")), "compressed copy");

            var p1 = MakeImage(Path.Combine(dir, "p1.png"), 300, 200);
            var p2 = MakeImage(Path.Combine(dir, "p2.jpg"), 200, 300);
            Equal(0, Command("--images-to-pdf", p1, p2, "--name", "album", "--page", "fit").Code, "pictures into a PDF");
            Equal(2, Widths(Path.Combine(dir, "album.pdf")).Count, "a page per picture");

            var asked = new List<string>();
            Commands.PdfPages = (pdf, ranges, dpi, kind, folder) =>
            {
                asked.Add($"{Path.GetFileName(pdf)} {ranges} {dpi} {kind} {Path.GetFileName(folder)}");
                return new List<string> { Path.Combine(folder, "x page 01." + kind) };
            };
            try
            {
                (code, output) = Command("--pdf-to-images", b, "--pages", "1-2", "--dpi", "300", "--as", "png");
            }
            finally { Commands.PdfPages = null; }
            Equal(0, code, "pages as pictures: " + output);
            Equal("b.pdf 1-2 300 png b pages", asked.Single(), "what was asked for");

            Equal(3, Command("--merge", a, Path.Combine(dir, "p1.png")).Code, "a picture isn't a PDF");
        }

        // ================================================================== PDFs

        /// <summary>Filling in a form.</summary>
        private static void TestFillingInAPdfForm() => FormTests.Forms(Folder("form"), Check);

        /// <summary>Signing a PDF.</summary>
        private static void TestSigningAPdf() => FormTests.Signature(Folder("sign"), Check);

        /// <summary>A searchable PDF from a scan.</summary>
        private static void TestSearchablePdfFromAScan() => FormTests.Searchable(Folder("searchable"), Check);

        /// <summary>Page ranges such as "1-3, 5".</summary>
        private static void TestPageRanges()
        {
            var g = PdfEngine.ParseRanges("1, 3-5, 7-end", 10);
            Equal(3, g.Count, "three parts");
            Check(g[0].SequenceEqual(new[] { 0 }), "page 1");
            Check(g[1].SequenceEqual(new[] { 2, 3, 4 }), "pages 3-5");
            Check(g[2].SequenceEqual(new[] { 6, 7, 8, 9 }), "7 to the end");
            Check(PdfEngine.ParseRanges("2-", 4)[0].SequenceEqual(new[] { 1, 2, 3 }), "open-ended range");
            foreach (var bad in new[] { "", "0", "11", "5-3", "a", "1-2-3", "3-12" })
                Check(PdfEngine.ParseRanges(bad, 10) == null, "rejected: \"" + bad + "\"");
        }

        /// <summary>Merging PDFs and splitting them again.</summary>
        private static void TestMergeAndSplit()
        {
            var dir = Folder("merge");
            var a = MakePdf(Path.Combine(dir, "a.pdf"), 200, 300, 400);
            var b = MakePdf(Path.Combine(dir, "b.pdf"), 250);

            var merged = PdfEngine.Merge(new[] { a, b }, "together", null);
            Equal(Path.Combine(dir, "together.pdf"), merged, "merged file name");
            Check(Widths(merged).SequenceEqual(new[] { 200, 300, 400, 250 }), "pages in order");
            var again = PdfEngine.Merge(new[] { b, a }, "together", null);
            Equal(Path.Combine(dir, "together (2).pdf"), again, "an existing result isn't overwritten");

            var parts = PdfEngine.Split(a, PdfEngine.ParseRanges("1, 2-3", 3), null);
            Equal(2, parts.Count, "two parts");
            Check(parts[0].EndsWith("a_page1.pdf") && parts[1].EndsWith("a_pages2-3.pdf"), "part names: " + string.Join(", ", parts));
            Check(Widths(parts[0]).SequenceEqual(new[] { 200 }), "part 1");
            Check(Widths(parts[1]).SequenceEqual(new[] { 300, 400 }), "part 2");
            Check(Widths(a).SequenceEqual(new[] { 200, 300, 400 }), "the original is unchanged");
        }

        /// <summary>Pages put in a new order, turned and left out.</summary>
        private static void TestRearrange()
        {
            var dir = Folder("pages");
            var src = MakePdf(Path.Combine(dir, "doc.pdf"), 200, 300, 400);
            var output = PdfEngine.Rearrange(src, null, new[] { new PageEdit { Index = 2, Rotate = 90 }, new PageEdit { Index = 0 } });
            Check(output.EndsWith("doc_edited.pdf"), "result name");
            using (var doc = PdfReader.Open(output, PdfDocumentOpenMode.Import))
            {
                Equal(2, doc.PageCount, "page 2 deleted");
                Equal(400, (int)Math.Round(doc.Pages[0].Width.Point), "page 3 moved first");
                Equal(90, doc.Pages[0].Rotate, "and turned");
                Equal(200, (int)Math.Round(doc.Pages[1].Width.Point), "page 1 second");
            }
        }

        /// <summary>Locking uses AES-256, and the password opens it.</summary>
        private static void TestLockUsesAes256()
        {
            var dir = Folder("lock");
            var src = MakePdf(Path.Combine(dir, "secret.pdf"), 300, 300);
            var locked = PdfEngine.Lock(src, "p@ss wörd");
            Check(locked.EndsWith("secret_locked.pdf"), "result name");

            var raw = Encoding.ASCII.GetString(File.ReadAllBytes(locked));
            Check(raw.Contains("/AESV3"), "encrypted with AES-256 (AESV3)");
            Check(raw.Contains("/V 5"), "PDF 2.0 encryption (V 5)");

            var refused = false;
            try { PdfEngine.PageCount(locked); }
            catch (InvalidOperationException) { refused = true; }
            Check(refused, "opening without the password is refused");
            var wrong = false;
            try { PdfEngine.PageCount(locked, "nope"); }
            catch (InvalidOperationException) { wrong = true; }
            Check(wrong, "a wrong password is refused");
            Equal(2, PdfEngine.PageCount(locked, "p@ss wörd"), "opens with the password");

            var unlocked = PdfEngine.Unlock(locked, "p@ss wörd");
            Equal(2, PdfEngine.PageCount(unlocked), "unlocked copy opens without a password");
        }

        // ================================================================== images

        /// <summary>Results never overwrite the original pictures.</summary>
        private static void TestImagesNeverOverwriteOriginals()
        {
            var dir = Folder("images");
            var photo = MakeImage(Path.Combine(dir, "photo.png"), 400, 200);
            var before = File.ReadAllBytes(photo);

            var half = ImageEngine.Process(photo, new ImageJob { Resize = ImageResize.Percent, Percent = 50, Format = "jpg" });
            Equal(Path.Combine(dir, "photo.jpg"), half, "converted name");
            Check(ImageEngine.Dimensions(half).SequenceEqual(new[] { 200, 100 }), "50%");

            var same = ImageEngine.Process(photo, new ImageJob { Resize = ImageResize.Pixels, Width = 100, Height = 100 });
            Equal(Path.Combine(dir, "photo_kuduck.png"), same, "same format gets a suffix");
            Check(ImageEngine.Dimensions(same).SequenceEqual(new[] { 100, 50 }), "fits 100x100, keeping the shape");
            var again = ImageEngine.Process(photo, new ImageJob { Resize = ImageResize.Pixels, Width = 100, Height = 100 });
            Equal(Path.Combine(dir, "photo_kuduck (2).png"), again, "and never replaces an earlier result");

            var stretched = ImageEngine.Process(photo, new ImageJob { Resize = ImageResize.Pixels, Width = 100, Height = 100, KeepAspect = false, Format = "webp" });
            Check(ImageEngine.Dimensions(stretched).SequenceEqual(new[] { 100, 100 }), "exact size when asked");

            var icon = ImageEngine.Process(photo, new ImageJob { Format = "ico" });
            Check(ImageEngine.Dimensions(icon).All(d => d <= 256), "icons are at most 256 px");

            Check(before.SequenceEqual(File.ReadAllBytes(photo)), "the original is untouched");
        }

        /// <summary>The names results get.</summary>
        private static void TestFileNames()
        {
            Equal(".jpg", ImageEngine.ExtensionFor("keep", "IMG_1.HEIC"), "HEIC is saved as JPG");
            Equal(".png", ImageEngine.ExtensionFor("keep", "a.PNG"), "kept format");
            Equal(".tif", ImageEngine.ExtensionFor("tiff", "a.png"), "TIFF");
            Check(FileHelpers.IsImage("x.WebP") && FileHelpers.IsPdf("y.PDF") && !FileHelpers.IsImage("z.pdf"), "file kinds");
            var dir = Folder("names");
            File.WriteAllText(Path.Combine(dir, "report.pdf"), "x");
            Equal(Path.Combine(dir, "report (2).pdf"), FileHelpers.UniquePath(dir, "report", "pdf"), "unique name");
        }
    }
}
