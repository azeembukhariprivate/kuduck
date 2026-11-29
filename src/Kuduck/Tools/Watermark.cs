// Watermarks: a mark (words drawn by the window, or a picture such as a logo) put on many photos at once, in a corner,
// the middle or repeated across the whole photo, at a size and strength chosen once for all of them. The photos can be
// made smaller in the same go. Results are new files; the originals are never changed.
using System;
using System.Collections.Generic;
using System.IO;
using ImageMagick;
using Kuduck.Services;

namespace Kuduck.Tools
{
    /// <summary>Where the mark goes.</summary>
    public enum MarkPlace { TopLeft, Top, TopRight, Left, Middle, Right, BottomLeft, Bottom, BottomRight }

    public class WatermarkJob
    {
        /// <summary>The mark as a PNG (words already drawn, or the picture chosen), with see-through parts kept.</summary>
        public byte[] Mark { get; set; }
        /// <summary>Where it goes.</summary>
        public MarkPlace Place { get; set; } = MarkPlace.BottomRight;
        /// <summary>Repeated across the whole photo, at a slant, instead of once.</summary>
        public bool Across { get; set; }
        /// <summary>How wide the mark is, in percent of the photo's width (2 to 90).</summary>
        public int SizePercent { get; set; } = 25;
        /// <summary>How strong it is, in percent (100 = not see-through at all).</summary>
        public int Strength { get; set; } = 60;
        /// <summary>Made smaller to fit inside this many pixels first (0 = kept as it is). Never made bigger.</summary>
        public int MaxSide { get; set; }
        /// <summary>keep, jpg, png, webp (as for the other image tools).</summary>
        public string Format { get; set; } = "keep";
        /// <summary>The quality for JPEG and WebP.</summary>
        public int Quality { get; set; } = 90;
        /// <summary>Leave out the photo's hidden details (camera, place, date).</summary>
        public bool StripMetadata { get; set; } = true;
    }

    public static class Watermark
    {
        /// <summary>The words added to a result's name.</summary>
        public const string Suffix = "_watermarked";

        /// <summary>The places, by the names kept in settings.</summary>
        public static readonly Dictionary<string, MarkPlace> Places = new Dictionary<string, MarkPlace>
        {
            { "tl", MarkPlace.TopLeft }, { "t", MarkPlace.Top }, { "tr", MarkPlace.TopRight },
            { "l", MarkPlace.Left }, { "m", MarkPlace.Middle }, { "r", MarkPlace.Right },
            { "bl", MarkPlace.BottomLeft }, { "b", MarkPlace.Bottom }, { "br", MarkPlace.BottomRight }
        };

        /// <summary>The space kept between the mark and the photo's edge: 3% of its shorter side.</summary>
        public static int Gap(int width, int height) => Math.Max(1, (int)Math.Round(Math.Min(width, height) * 0.03));

        /// <summary>
        /// The size of the mark on a photo: SizePercent of the photo's width, its shape kept, and never taller than 90% of
        /// the photo (a tall logo on a wide photo).
        /// </summary>
        public static (int Width, int Height) MarkSize(int photoWidth, int photoHeight, int markWidth, int markHeight, int sizePercent)
        {
            if (markWidth <= 0 || markHeight <= 0) return (1, 1);
            double pct = Math.Max(2, Math.Min(90, sizePercent)) / 100.0;
            double w = photoWidth * pct;
            double h = w * markHeight / markWidth;
            double maxH = photoHeight * 0.9;
            if (h > maxH)
            {
                h = maxH;
                w = h * markWidth / markHeight;
            }
            return (Math.Max(1, (int)Math.Round(w)), Math.Max(1, (int)Math.Round(h)));
        }

        /// <summary>Where the mark's top-left corner goes on the photo, a gap away from the edges it's near.</summary>
        public static (int X, int Y) Spot(MarkPlace place, int photoWidth, int photoHeight, int markWidth, int markHeight)
        {
            int gap = Gap(photoWidth, photoHeight);
            int col = (int)place % 3, row = (int)place / 3;
            int x = col == 0 ? gap : col == 1 ? (photoWidth - markWidth) / 2 : photoWidth - markWidth - gap;
            int y = row == 0 ? gap : row == 1 ? (photoHeight - markHeight) / 2 : photoHeight - markHeight - gap;
            return (Math.Max(0, x), Math.Max(0, y));
        }

        /// <summary>
        /// Where the copies of the mark go when it's repeated across the photo: rows a mark and a half apart, every other
        /// row moved along by half a step, starting off the photo's edges so the whole photo is covered.
        /// </summary>
        public static List<(int X, int Y)> Tiles(int photoWidth, int photoHeight, int markWidth, int markHeight)
        {
            List<(int, int)> spots = new List<(int, int)>();
            int stepX = Math.Max(1, (int)(markWidth * 1.5)), stepY = Math.Max(1, (int)(markHeight * 2.2));
            int row = 0;
            for (int y = -markHeight / 2; y < photoHeight; y += stepY, row++)
                for (int x = (row % 2 == 0 ? 0 : stepX / 2) - markWidth / 2; x < photoWidth; x += stepX)
                    spots.Add((x, y));
            return spots;
        }

        /// <summary>Puts the mark on a photo (in place).</summary>
        public static void Apply(MagickImage photo, WatermarkJob job)
        {
            if (job.Mark == null || job.Mark.Length == 0) throw new InvalidOperationException(Lang.T("Choose the words or the picture for the watermark first."));
            // A black-and-white (or print-colour) photo is made a colour one first, or a coloured mark would come out wrong.
            if (photo.ColorSpace != ColorSpace.sRGB) photo.ColorSpace = ColorSpace.sRGB;
            photo.ColorType = photo.HasAlpha ? ColorType.TrueColorAlpha : ColorType.TrueColor;
            using (MagickImage mark = new MagickImage(job.Mark))
            {
                mark.AutoOrient();
                if (!mark.HasAlpha) mark.Alpha(AlphaOption.Opaque); // a picture without see-through parts: all of it shows
                int pw = (int)photo.Width, ph = (int)photo.Height;
                if (job.Across)
                {
                    // A slanted mark, smaller than a single one would be, repeated.
                    mark.BackgroundColor = MagickColors.Transparent;
                    mark.Rotate(-30);
                    mark.Trim();
                    mark.ResetPage();
                }
                var (w, h) = MarkSize(pw, ph, (int)mark.Width, (int)mark.Height, job.Across ? Math.Max(2, job.SizePercent * 2 / 3) : job.SizePercent);
                mark.FilterType = FilterType.Lanczos;
                mark.Resize(new MagickGeometry((uint)w, (uint)h) { IgnoreAspectRatio = true });
                double strength = Math.Max(5, Math.Min(100, job.Strength)) / 100.0;
                if (strength < 1) mark.Evaluate(Channels.Alpha, EvaluateOperator.Multiply, strength);
                if (job.Across)
                    foreach (var (x, y) in Tiles(pw, ph, (int)mark.Width, (int)mark.Height))
                        photo.Composite(mark, x, y, CompositeOperator.Over);
                else
                {
                    var (x, y) = Spot(job.Place, pw, ph, (int)mark.Width, (int)mark.Height);
                    photo.Composite(mark, x, y, CompositeOperator.Over);
                }
            }
        }

        /// <summary>Makes a photo smaller to fit inside the size chosen (never bigger).</summary>
        public static void Shrink(MagickImage photo, int maxSide)
        {
            if (maxSide <= 0 || (photo.Width <= maxSide && photo.Height <= maxSide)) return;
            photo.Resize(new MagickGeometry((uint)maxSide, (uint)maxSide) { Greater = true });
        }

        /// <summary>Does one photo: made smaller if asked, marked, and saved as a new file. Returns its path.</summary>
        public static string Process(string source, WatermarkJob job)
        {
            string ext = ImageEngine.ExtensionFor(job.Format, source);
            // Pictures that can't hold a see-through mark well are saved as JPG or PNG.
            if (ext == ".ico" || ext == ".gif") ext = ".png";
            string output = FileHelpers.OutputPath(source, Suffix, ext);
            using (MagickImage photo = ImageEngine.Load(source))
            {
                Shrink(photo, job.MaxSide);
                Apply(photo, job);
                ImageEngine.Save(photo, output, job.Quality, job.StripMetadata);
            }
            return output;
        }

        /// <summary>A small picture of how the first photo will look (PNG), for the page's preview.</summary>
        public static byte[] Preview(string source, WatermarkJob job, int side)
        {
            using (MagickImage photo = ImageEngine.Load(source))
            {
                photo.Resize(new MagickGeometry((uint)side, (uint)side) { Greater = true });
                Apply(photo, job);
                photo.Strip();
                return photo.ToByteArray(MagickFormat.Png);
            }
        }
    }
}
