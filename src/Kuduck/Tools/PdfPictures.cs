// PDF pages as pictures: which pages, how sharp, and where each picture goes. Windows' own PDF reader draws the pages
// (WinRt.RenderPageAtDpiAsync); this part is plain sums and names, and turns each drawn page into a JPG or PNG file.
// A PDF's pictures go into a folder of their own beside it ("report pages\report page 01.jpg"); nothing is ever saved
// over another file.
// lang.py: only Lang.T texts (file and folder names stay in English)
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ImageMagick;
using Kuduck.Services;

namespace Kuduck.Tools
{
    public static class PdfPictures
    {
        /// <summary>The sharpness choices, in dots per inch: for the screen, good, and for printing.</summary>
        public static readonly int[] Sharpness = { 96, 150, 300 };
        /// <summary>The widest picture made, in pixels (a huge poster page would otherwise need gigabytes).</summary>
        public const int MaxWidth = 10000;

        /// <summary>
        /// The pages to make pictures of, counted from 0: every page, or the ones in ranges such as "1-3, 5, 8-end"
        /// (each page once, in order). Null when the ranges don't fit the PDF.
        /// </summary>
        public static List<int> Pages(string ranges, int pageCount, bool every)
        {
            if (every) return Enumerable.Range(0, pageCount).ToList();
            List<List<int>> groups = PdfEngine.ParseRanges(ranges, pageCount);
            return groups?.SelectMany(g => g).Distinct().OrderBy(p => p).ToList();
        }

        /// <summary>How wide a page's picture is: the page's width (in 1/96 inch, as Windows gives it) at this sharpness.</summary>
        public static uint PixelWidth(double pageWidth, int dpi)
        {
            double w = Math.Max(1, pageWidth) * Math.Max(36, dpi) / 96.0;
            return (uint)Math.Max(1, Math.Min(MaxWidth, Math.Round(w)));
        }

        /// <summary>
        /// The folder for a PDF's pictures: "name pages" where results go (next to the PDF, or the folder chosen in
        /// Settings), with " (2)", " (3)"... when that name is taken. It isn't made here.
        /// </summary>
        public static string FolderFor(string pdf)
        {
            string dir = FileHelpers.OutputDirFor(pdf);
            string name = Path.GetFileNameWithoutExtension(pdf) + " pages"; // names of files stay in English, as "_watermarked" does
            string path = Path.Combine(dir, name);
            for (int n = 2; Directory.Exists(path) || File.Exists(path); n++) path = Path.Combine(dir, $"{name} ({n})");
            return path;
        }

        /// <summary>
        /// A page's picture name: "report page 07.jpg", the number with as many digits as the last page needs, so the
        /// pictures stay in order in File Explorer.
        /// </summary>
        public static string PageName(string pdf, int pageIndex, int pageCount, string extension)
        {
            int digits = Math.Max(2, pageCount.ToString().Length);
            return Path.GetFileNameWithoutExtension(pdf) + " page " + (pageIndex + 1).ToString().PadLeft(digits, '0') + extension;
        }

        /// <summary>
        /// Saves a drawn page (PNG bytes) as a JPG or PNG in the folder, never over another file. JPGs get a white
        /// background where the page had none, and say their sharpness, so they print at the page's own size. Returns the
        /// file's path.
        /// </summary>
        public static string Save(byte[] png, string folder, string name, string format, int dpi, int quality = 92)
        {
            string ext = format == "png" ? ".png" : ".jpg";
            Directory.CreateDirectory(folder);
            string path = FileHelpers.UniquePath(folder, Path.GetFileNameWithoutExtension(name), ext);
            using (MagickImage page = new MagickImage(png))
            {
                if (ext == ".jpg" && page.HasAlpha)
                {
                    page.BackgroundColor = MagickColors.White;
                    page.Alpha(AlphaOption.Remove);
                }
                page.Density = new Density(dpi, dpi, DensityUnit.PixelsPerInch);
                ImageEngine.Save(page, path, quality, false);
            }
            return path;
        }
    }
}
