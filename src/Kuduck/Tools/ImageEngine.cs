// Resizing, converting and compressing pictures with Magick.NET, never saving over the original.
using System;
using System.IO;
using ImageMagick;
using Kuduck.Services;

namespace Kuduck.Tools
{
    /// <summary>No resizing, to a size in pixels, or by a percentage.</summary>
    public enum ImageResize { None, Pixels, Percent }

    public class ImageJob
    {
        /// <summary>How to resize.</summary>
        public ImageResize Resize { get; set; } = ImageResize.None;
        /// <summary>The width wanted, in pixels.</summary>
        public int Width { get; set; } = 1080;
        /// <summary>The height wanted, in pixels.</summary>
        public int Height { get; set; } = 1080;
        /// <summary>Keep the shape (fit inside the width and height).</summary>
        public bool KeepAspect { get; set; } = true;
        /// <summary>The size as a percentage of the original.</summary>
        public int Percent { get; set; } = 50;
        /// <summary>keep, jpg, png, webp, bmp, ico, gif, tiff</summary>
        public string Format { get; set; } = "keep";
        /// <summary>The quality for JPEG and WebP (1 to 100).</summary>
        public int Quality { get; set; } = 85;
        /// <summary>Leave out the photo's hidden details (camera, place, date).</summary>
        public bool StripMetadata { get; set; } = true;
        /// <summary>Added to the result's name.</summary>
        public string Suffix { get; set; } = "";
    }

    public static class ImageEngine
    {
        /// <summary>The ending a result gets: the format chosen, or the original's.</summary>
        public static string ExtensionFor(string format, string source)
        {
            switch (format)
            {
                case "jpg": return ".jpg";
                case "png": return ".png";
                case "webp": return ".webp";
                case "bmp": return ".bmp";
                case "ico": return ".ico";
                case "gif": return ".gif";
                case "tiff": return ".tif";
                default:
                    string ext = Path.GetExtension(source).ToLowerInvariant();
                    // Formats we read but don't write well get saved as JPG.
                    if (ext == ".heic" || ext == ".heif" || ext == ".avif" || ext == ".jpeg") return ".jpg";
                    return ext;
            }
        }

        /// <summary>Magick.NET's format for an ending.</summary>
        public static MagickFormat MagickFormatFor(string extension)
        {
            switch (extension.ToLowerInvariant())
            {
                case ".png": return MagickFormat.Png;
                case ".webp": return MagickFormat.WebP;
                case ".bmp": return MagickFormat.Bmp;
                case ".ico": return MagickFormat.Ico;
                case ".gif": return MagickFormat.Gif;
                case ".tif":
                case ".tiff": return MagickFormat.Tiff;
                default: return MagickFormat.Jpeg;
            }
        }

        /// <summary>Opens an image the right way up (respects the camera's rotation flag).</summary>
        public static MagickImage Load(string path)
        {
            MagickImage img = new MagickImage(path);
            img.AutoOrient();
            return img;
        }

        /// <summary>Does one picture: resizes, converts and saves it as a new file. Returns its path.</summary>
        public static string Process(string source, ImageJob job)
        {
            string ext = ExtensionFor(job.Format, source);
            // Never overwrite the original: same format gets a suffix (and UniquePath adds (2), (3)… if needed).
            string suffix = job.Suffix;
            if (string.IsNullOrEmpty(suffix) && ext.Equals(Path.GetExtension(source), StringComparison.OrdinalIgnoreCase))
                suffix = "_kuduck";
            string output = FileHelpers.OutputPath(source, suffix, ext);

            using (MagickImage img = Load(source))
            {
                ApplyResize(img, job);
                if (ext == ".ico")
                {
                    // Icons can't be bigger than 256 px.
                    if (img.Width > 256 || img.Height > 256) img.Resize(256, 256);
                }
                Save(img, output, job.Quality, job.StripMetadata);
            }
            return output;
        }

        /// <summary>Resizes a picture as the job says (never larger than the original by percentage).</summary>
        public static void ApplyResize(MagickImage img, ImageJob job)
        {
            if (job.Resize == ImageResize.Pixels)
            {
                uint w = (uint)Math.Max(1, job.Width);
                uint h = (uint)Math.Max(1, job.Height);
                MagickGeometry g = new MagickGeometry(w, h) { IgnoreAspectRatio = !job.KeepAspect };
                img.Resize(g);
            }
            else if (job.Resize == ImageResize.Percent)
            {
                img.Resize(new Percentage(Math.Max(1, job.Percent)));
            }
        }

        /// <summary>Saves a picture with the quality given, leaving out its hidden details when asked.</summary>
        public static void Save(MagickImage img, string output, int quality, bool strip)
        {
            MagickFormat format = MagickFormatFor(Path.GetExtension(output));
            if (strip) img.Strip();
            if (format == MagickFormat.Jpeg || format == MagickFormat.Bmp)
            {
                // These formats have no transparency: put transparent areas on white.
                if (img.HasAlpha)
                {
                    img.BackgroundColor = MagickColors.White;
                    img.Alpha(AlphaOption.Remove);
                }
            }
            img.Quality = (uint)Math.Max(1, Math.Min(100, quality));
            img.Format = format;
            img.Write(output);
        }

        /// <summary>A picture's width and height.</summary>
        public static int[] Dimensions(string path)
        {
            try
            {
                MagickImageInfo info = new MagickImageInfo(path);
                return new[] { (int)info.Width, (int)info.Height };
            }
            catch
            {
                return null;
            }
        }
    }
}
