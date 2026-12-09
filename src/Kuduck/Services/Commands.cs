// Commands for scripts: KUDUCK's picture and PDF tools without a window. Results are new files beside the originals (or
// in --to), never over them, as in the window. Password-protected PDFs are left to the window (no password on a command
// line). Drawing words for a watermark and turning PDF pages into pictures need Windows, so Program.Main hands those in
// (DrawWords, PdfPages); the tests use stand-ins. What this writes stays in English: scripts read it.
// lang.py: only Lang.T texts
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Kuduck.Tools;

namespace Kuduck.Services
{
    public static class Commands
    {
        /// <summary>The commands, as typed after "--".</summary>
        private static readonly string[] Names =
            { "resize", "convert", "watermark", "merge", "split", "compress-pdf", "images-to-pdf", "pdf-to-images", "help" };

        /// <summary>Draws watermark words as a PNG (white or black); set by Program.Main.</summary>
        public static Func<string, bool, byte[]> DrawWords { get; set; }

        /// <summary>
        /// Makes pictures of a PDF's pages (pdf, pages counted from 0 or null for every page, dpi, "jpg"/"png", folder) and
        /// returns their paths; set by Program.Main. Throws InvalidOperationException for pages that don't fit.
        /// </summary>
        public static Func<string, string, int, string, string, List<string>> PdfPages { get; set; }

        /// <summary>The help shown by --help.</summary>
        public const string HelpText =
@"Commands for scripts. Results are new files beside the originals (or in the folder given with
--to), never over them. Password-protected PDFs are left to the window.

Pictures:
  --resize <pictures>... --width <px> [--height <px>] | --percent <n>
                                       makes them smaller or bigger, keeping their shape
                                       (--stretch fills the width and height exactly)
  --convert <pictures>... --as jpg|png|webp|bmp|gif|tiff|ico
                                       saves them as another kind
        with both: [--as ...] [--quality 1-100] [--keep-details] (camera, place and date are
        left out unless asked)
  --watermark <pictures>... --text <words> [--black] | --picture <logo>
        [--place top-left|top|top-right|left|middle|right|bottom-left|bottom|bottom-right]
        [--across] [--size 2-90] [--strength 5-100] [--max-side <px>] [--as jpg|png|webp]

PDFs:
  --merge <pdfs>... [--name <name>]    joins them into one, in the order given
  --split <pdf> [--pages ""1-3, 4, 5-end""]
                                       a new PDF for each part (without --pages: each page)
  --compress-pdf <pdfs>... [--level light|medium|strong]
                                       shrinks the photos inside; text stays sharp
  --images-to-pdf <pictures>... [--name <name>] [--page a4|letter|fit] [--margin <mm>]
  --pdf-to-images <pdfs>... [--pages ""1-3, 5""] [--dpi 96|150|300] [--as jpg|png]
                                       a picture of each page, in a ""name pages"" folder

  [--to <folder>]                      where results go (any command)
  --help                               this

Exit code 1 when some files couldn't be done (each is named), 3 when none could.";

        /// <summary>True when the command line asks for one of the commands (else the app starts as usual).</summary>
        public static bool IsScript(string[] args)
        {
            string first = args?.FirstOrDefault(a => !string.IsNullOrWhiteSpace(a));
            return first != null && first.StartsWith("--", StringComparison.Ordinal) &&
                Names.Contains(first.Substring(2).Split('=')[0].ToLowerInvariant());
        }

        /// <summary>Runs a command and returns its exit code.</summary>
        public static int Run(string[] args) => ScriptOutput.Run(() =>
        {
            try
            {
                return Do(args);
            }
            finally
            {
                FileHelpers.OutputDirOverride = null;
            }
        });

        private static int Do(string[] args)
        {
            ScriptArgs a = ScriptArgs.Parse(args, "keep-details", "stretch", "black", "across", "help");
            switch (a.Command)
            {
                case "resize": return Pictures(a, true);
                case "convert": return Pictures(a, false);
                case "watermark": return Watermarks(a);
                case "merge": return Merge(a);
                case "split": return Split(a);
                case "compress-pdf": return Compress(a);
                case "images-to-pdf": return ImagesToPdf(a);
                case "pdf-to-images": return PdfToImages(a);
                default:
                    a.NothingElse();
                    return ScriptOutput.Help(HelpText);
            }
        }

        // ------------------------------------------------------------------ pictures

        private static readonly string[] PictureKinds = { "jpg", "png", "webp", "bmp", "gif", "tiff", "ico" };

        private static int Pictures(ScriptArgs a, bool resize)
        {
            IReadOnlyList<string> given = a.AtLeastOne("one or more pictures");
            ImageJob job = new ImageJob
            {
                Format = a.Choice("as", "keep", PictureKinds),
                Quality = a.Number("quality", 85, 1, 100),
                StripMetadata = !a.Has("keep-details")
            };
            if (resize)
            {
                int percent = a.Number("percent", 0, 1, 1000);
                int width = a.Number("width", 0, 1, 20000), height = a.Number("height", 0, 1, 20000);
                bool stretch = a.Has("stretch");
                if (percent > 0 && (width > 0 || height > 0)) throw new ScriptUsageException("--resize takes --percent, or --width and --height, not both.");
                if (percent == 0 && width == 0 && height == 0) throw new ScriptUsageException("--resize needs --width, --height or --percent.");
                if (stretch && (width == 0 || height == 0)) throw new ScriptUsageException("--stretch needs both --width and --height.");
                if (percent > 0)
                {
                    job.Resize = ImageResize.Percent;
                    job.Percent = percent;
                }
                else
                {
                    job.Resize = ImageResize.Pixels;
                    // One side given: the other may be anything, so the shape decides it.
                    job.Width = width > 0 ? width : 100000;
                    job.Height = height > 0 ? height : 100000;
                    job.KeepAspect = !stretch;
                }
            }
            else if (job.Format == "keep") throw new ScriptUsageException("--convert needs --as and the kind to save them as.");
            Folder(a);
            a.NothingElse();
            List<string> files = Files(given, FileHelpers.IsImage, "a picture");
            return Each(files, f => new[] { ImageEngine.Process(f, job) });
        }

        /// <summary>The places a mark can go, in words.</summary>
        private static readonly Dictionary<string, MarkPlace> PlaceWords = new Dictionary<string, MarkPlace>
        {
            { "top-left", MarkPlace.TopLeft }, { "top", MarkPlace.Top }, { "top-right", MarkPlace.TopRight },
            { "left", MarkPlace.Left }, { "middle", MarkPlace.Middle }, { "right", MarkPlace.Right },
            { "bottom-left", MarkPlace.BottomLeft }, { "bottom", MarkPlace.Bottom }, { "bottom-right", MarkPlace.BottomRight }
        };

        private static int Watermarks(ScriptArgs a)
        {
            IReadOnlyList<string> given = a.AtLeastOne("one or more pictures");
            string text = a.Value("text"), picture = a.Value("picture");
            bool black = a.Has("black");
            if ((text == null) == (picture == null)) throw new ScriptUsageException("--watermark needs --text <words> or --picture <logo>, one of them.");
            if (text != null && text.Trim().Length == 0) throw new ScriptUsageException("--text needs some words.");
            string place = a.Choice("place", "bottom-right", PlaceWords.Keys.ToArray());
            WatermarkJob job = new WatermarkJob
            {
                Place = PlaceWords[place],
                Across = a.Has("across"),
                SizePercent = a.Number("size", 25, 2, 90),
                Strength = a.Number("strength", 60, 5, 100),
                MaxSide = a.Number("max-side", 0, 16, 20000),
                Format = a.Choice("as", "keep", "jpg", "png", "webp"),
                Quality = 90
            };
            Folder(a);
            a.NothingElse();
            if (picture != null)
            {
                picture = Existing(picture);
                using (ImageMagick.MagickImage img = ImageEngine.Load(picture))
                    job.Mark = img.ToByteArray(ImageMagick.MagickFormat.Png32);
            }
            else
            {
                job.Mark = (DrawWords ?? throw new InvalidOperationException("Words can't be drawn here."))(text.Trim(), black);
            }
            List<string> files = Files(given, FileHelpers.IsImage, "a picture");
            return Each(files, f => new[] { Watermark.Process(f, job) });
        }

        // ------------------------------------------------------------------ PDFs

        private static int Merge(ScriptArgs a)
        {
            IReadOnlyList<string> given = a.AtLeastOne("two or more PDFs");
            string name = a.Value("name");
            Folder(a);
            a.NothingElse();
            if (given.Count < 2) throw new ScriptUsageException("--merge needs two or more PDFs.");
            List<string> files = Files(given, FileHelpers.IsPdf, "a PDF");
            string output = PdfEngine.Merge(files, name, null);
            ScriptOutput.Line($"{Many(files.Count, "PDF")} joined into {output}");
            return ScriptExit.Done;
        }

        private static int Split(ScriptArgs a)
        {
            string file = a.Expect(1, "one PDF")[0];
            string ranges = a.Value("pages");
            Folder(a);
            a.NothingElse();
            file = Files(new[] { file }, FileHelpers.IsPdf, "a PDF")[0];
            int count = PdfEngine.PageCount(file);
            List<List<int>> groups = ranges == null
                ? Enumerable.Range(0, count).Select(p => new List<int> { p }).ToList()
                : PdfEngine.ParseRanges(ranges, count)
                  ?? throw new ScriptUsageException($"--pages doesn't fit {Path.GetFileName(file)}, which has {Many(count, "page")}.");
            foreach (string output in PdfEngine.Split(file, groups, null)) ScriptOutput.Line(output);
            ScriptOutput.Line($"{Many(groups.Count, "part")} made.");
            return ScriptExit.Done;
        }

        private static int Compress(ScriptArgs a)
        {
            IReadOnlyList<string> given = a.AtLeastOne("one or more PDFs");
            string level = a.Choice("level", "medium", "light", "medium", "strong");
            Folder(a);
            a.NothingElse();
            int quality = level == "light" ? 80 : level == "strong" ? 45 : 65;
            int maxSide = level == "light" ? 2400 : level == "strong" ? 1200 : 1700;
            List<string> files = Files(given, FileHelpers.IsPdf, "a PDF");
            return Each(files, f =>
            {
                string output = PdfEngine.Compress(f, quality, maxSide, null);
                long before = new FileInfo(f).Length, after = new FileInfo(output).Length;
                return new[] { $"{output}  ({FileHelpers.SizeText(before)} → {FileHelpers.SizeText(after)})" };
            });
        }

        private static int ImagesToPdf(ScriptArgs a)
        {
            IReadOnlyList<string> given = a.AtLeastOne("one or more pictures");
            string name = a.Value("name");
            string page = a.Choice("page", "a4", "a4", "letter", "fit");
            int margin = a.Number("margin", 10, 0, 50);
            Folder(a);
            a.NothingElse();
            List<string> files = Files(given, FileHelpers.IsImage, "a picture");
            string output = PdfEngine.ImagesToPdf(files, name, page, margin, null);
            ScriptOutput.Line($"{Many(files.Count, "picture")} put into {output}");
            return ScriptExit.Done;
        }

        private static int PdfToImages(ScriptArgs a)
        {
            IReadOnlyList<string> given = a.AtLeastOne("one or more PDFs");
            string ranges = a.Value("pages");
            string dpiText = a.Choice("dpi", "150", "96", "150", "300");
            string kind = a.Choice("as", "jpg", "jpg", "png");
            Folder(a);
            a.NothingElse();
            if (PdfPages == null) throw new InvalidOperationException("PDF pages can't be drawn here.");
            List<string> files = Files(given, FileHelpers.IsPdf, "a PDF");
            return Each(files, f =>
            {
                List<string> made = PdfPages(f, ranges, int.Parse(dpiText), kind, PdfPictures.FolderFor(f));
                return new[] { $"{Many(made.Count, "picture")} in {Path.GetDirectoryName(made[0])}" };
            });
        }

        // ------------------------------------------------------------------ helpers

        /// <summary>Reads --to: the folder all results go to (made when missing).</summary>
        private static void Folder(ScriptArgs a)
        {
            string to = a.Value("to");
            if (to == null) return;
            to = Path.GetFullPath(to);
            if (File.Exists(to)) throw new ScriptUsageException("--to must be a folder: " + to + " is a file.");
            FileHelpers.OutputDirOverride = to;
        }

        /// <summary>The files given, each one there and of the right kind; the --to folder made.</summary>
        private static List<string> Files(IEnumerable<string> given, Func<string, bool> kind, string what)
        {
            List<string> files = new List<string>();
            foreach (string g in given)
            {
                string full = Existing(g);
                if (!kind(full)) throw new InvalidOperationException($"{Path.GetFileName(full)} isn't {what} KUDUCK can work with.");
                files.Add(full);
            }
            if (FileHelpers.OutputDirOverride != null) Directory.CreateDirectory(FileHelpers.OutputDirOverride);
            return files;
        }

        /// <summary>The full path of a file that must be there.</summary>
        private static string Existing(string path)
        {
            string full = Path.GetFullPath(path);
            if (!File.Exists(full)) throw new InvalidOperationException("There's no file " + full);
            return full;
        }

        /// <summary>Does each file, writing what it made; one that fails is named and the rest carry on.</summary>
        private static int Each(List<string> files, Func<string, IEnumerable<string>> work)
        {
            int done = 0, failed = 0;
            foreach (string f in files)
            {
                try
                {
                    foreach (string line in work(f)) ScriptOutput.Line(line);
                    done++;
                }
                catch (Exception ex) when (!(ex is ScriptUsageException) && !(ex is OutOfMemoryException))
                {
                    ScriptOutput.Problem($"{Path.GetFileName(f)}: {ex.Message}");
                    failed++;
                }
            }
            if (files.Count > 1) ScriptOutput.Line($"{Many(done, "file")} done" + (failed > 0 ? $", {failed} couldn't be." : "."));
            return done == 0 ? ScriptExit.Failed : failed > 0 ? ScriptExit.Found : ScriptExit.Done;
        }

        /// <summary>"1 file", "3 files" (in English: scripts read it).</summary>
        private static string Many(int n, string what) => n == 1 ? $"1 {what}" : $"{n} {what}s";
    }
}
