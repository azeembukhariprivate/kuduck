// Windows' own features used from KUDUCK: text recognition (OCR) on pictures and PDF pages, and Windows' PDF reader for
// showing pages.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using ImageMagick;
using Kuduck.Services;
using Windows.Data.Pdf;
using Windows.Graphics.Imaging;
using Windows.Media.FaceAnalysis;
using Windows.Media.Ocr;
using Windows.Storage;
using Windows.Storage.Streams;

namespace Kuduck.Tools
{
    /// <summary>Face box in the original image's pixels.</summary>
    public struct FaceBox
    {
        /// <summary>The face's box in the picture, in pixels.</summary>
        public double X, Y, Width, Height;
        /// <summary>The middle of the face, across.</summary>
        public double CenterX => X + Width / 2;
    }

    /// <summary>
    /// Features built into Windows itself (no extra download): face detection,
    /// PDF page rendering and text recognition (OCR).
    /// </summary>
    public static class WinRt
    {
        // ------------------------------------------------------------------ helpers

        /// <summary>Reads a picture into the form Windows' features take.</summary>
        private static async Task<SoftwareBitmap> DecodeAsync(IRandomAccessStream stream)
        {
            BitmapDecoder decoder = await BitmapDecoder.CreateAsync(stream);
            SoftwareBitmap bmp = await decoder.GetSoftwareBitmapAsync();
            if (bmp.BitmapPixelFormat != BitmapPixelFormat.Bgra8 || bmp.BitmapAlphaMode != BitmapAlphaMode.Premultiplied)
                bmp = SoftwareBitmap.Convert(bmp, BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied);
            return bmp;
        }

        /// <summary>Writes a scaled copy as PNG to a temp file and decodes it with Windows imaging.</summary>
        private static async Task<SoftwareBitmap> FromMagickAsync(MagickImage image, uint maxSide)
        {
            string tmp = Path.Combine(AppPaths.TempDir, Guid.NewGuid().ToString("N") + ".png");
            try
            {
                using (MagickImage copy = (MagickImage)image.Clone())
                {
                    if (copy.Width > maxSide || copy.Height > maxSide) copy.Resize(maxSide, maxSide);
                    copy.Format = MagickFormat.Png;
                    copy.Write(tmp);
                }
                StorageFile file = await StorageFile.GetFileFromPathAsync(tmp);
                using (IRandomAccessStream stream = await file.OpenAsync(FileAccessMode.Read))
                    return await DecodeAsync(stream);
            }
            finally
            {
                try { File.Delete(tmp); } catch { }
            }
        }

        // ------------------------------------------------------------------ faces

        /// <summary>Finds the largest face, or null if none (or the feature isn't available).</summary>
        public static async Task<FaceBox?> FindFaceAsync(MagickImage image)
        {
            if (!FaceDetector.IsSupported) return null;
            const uint maxSide = 1200;
            double scale = Math.Max(image.Width, image.Height) > maxSide
                ? (double)Math.Max(image.Width, image.Height) / maxSide
                : 1.0;
            SoftwareBitmap bmp = await FromMagickAsync(image, maxSide);
            SoftwareBitmap gray = SoftwareBitmap.Convert(bmp, BitmapPixelFormat.Gray8);
            FaceDetector detector = await FaceDetector.CreateAsync();
            IList<DetectedFace> faces = await detector.DetectFacesAsync(gray);
            if (faces == null || faces.Count == 0) return null;
            DetectedFace best = faces.OrderByDescending(f => (double)f.FaceBox.Width * f.FaceBox.Height).First();
            return new FaceBox
            {
                X = best.FaceBox.X * scale,
                Y = best.FaceBox.Y * scale,
                Width = best.FaceBox.Width * scale,
                Height = best.FaceBox.Height * scale
            };
        }

        // ------------------------------------------------------------------ PDF rendering

        /// <summary>Opens a PDF with Windows' PDF reader (with its password when it has one).</summary>
        public static async Task<PdfDocument> OpenPdfAsync(string path, string password)
        {
            StorageFile file = await StorageFile.GetFileFromPathAsync(path);
            return string.IsNullOrEmpty(password)
                ? await PdfDocument.LoadFromFileAsync(file)
                : await PdfDocument.LoadFromFileAsync(file, password);
        }

        /// <summary>Renders one page to PNG bytes, <paramref name="width"/> pixels wide.</summary>
        public static async Task<byte[]> RenderPagePngAsync(PdfDocument doc, uint index, uint width)
        {
            using (PdfPage page = doc.GetPage(index))
            using (InMemoryRandomAccessStream stream = new InMemoryRandomAccessStream())
            {
                PdfPageRenderOptions options = new PdfPageRenderOptions
                {
                    DestinationWidth = width,
                    BitmapEncoderId = BitmapEncoder.PngEncoderId
                };
                await page.RenderToStreamAsync(stream, options);
                return await ReadAllAsync(stream);
            }
        }

        /// <summary>Renders one page to PNG bytes at a sharpness in dots per inch (on white, as printed).</summary>
        public static async Task<byte[]> RenderPageAtDpiAsync(PdfDocument doc, uint index, int dpi)
        {
            double width;
            using (PdfPage page = doc.GetPage(index)) width = page.Size.Width;
            return await RenderPagePngAsync(doc, index, PdfPictures.PixelWidth(width, dpi));
        }

        /// <summary>All of a stream's bytes.</summary>
        private static async Task<byte[]> ReadAllAsync(IRandomAccessStream stream)
        {
            uint size = (uint)stream.Size;
            byte[] bytes = new byte[size];
            using (DataReader reader = new DataReader(stream.GetInputStreamAt(0)))
            {
                await reader.LoadAsync(size);
                reader.ReadBytes(bytes);
            }
            return bytes;
        }

        // ------------------------------------------------------------------ OCR

        /// <summary>
        /// Windows' text recognition in the person's display language (else the first one available).
        /// </summary>
        private static OcrEngine CreateOcr()
        {
            OcrEngine engine = OcrEngine.TryCreateFromUserProfileLanguages();
            if (engine == null)
                throw new InvalidOperationException(
                    "Text recognition needs a Windows language pack with OCR. Add English (or your language) in " +
                    "Windows Settings → Time & language → Language & region.");
            return engine;
        }

        /// <summary>The lines recognised, as text.</summary>
        private static string LinesOf(OcrResult result)
        {
            StringBuilder sb = new StringBuilder();
            foreach (OcrLine line in result.Lines) sb.AppendLine(line.Text);
            return sb.ToString();
        }

        /// <summary>What was read from one page or picture: its text, and each word with where it is.</summary>
        public sealed class ReadPage
        {
            /// <summary>The text of the page.</summary>
            public string Text;
            /// <summary>Each word with its place on the page.</summary>
            public List<WordBox> Words = new List<WordBox>();
        }

        /// <summary>A page's text and words from a recognition result.</summary>
        private static ReadPage Read(OcrResult result, double width, double height)
        {
            ReadPage page = new ReadPage { Text = LinesOf(result) };
            foreach (OcrLine line in result.Lines)
                foreach (OcrWord word in line.Words)
                    page.Words.Add(new WordBox
                    {
                        Text = word.Text,
                        Left = word.BoundingRect.X / width,
                        Top = word.BoundingRect.Y / height,
                        Width = word.BoundingRect.Width / width,
                        Height = word.BoundingRect.Height / height
                    });
            return page;
        }

        /// <summary>The text in a picture.</summary>
        public static async Task<string> RecognizeImageAsync(string path) => (await ReadImageAsync(path)).Text;

        /// <summary>The text in a picture, with each word's place.</summary>
        public static async Task<ReadPage> ReadImageAsync(string path)
        {
            OcrEngine engine = CreateOcr();
            using (MagickImage img = ImageEngine.Load(path))
            {
                SoftwareBitmap bmp = await FromMagickAsync(img, OcrEngine.MaxImageDimension);
                OcrResult result = await engine.RecognizeAsync(bmp);
                return Read(result, bmp.PixelWidth, bmp.PixelHeight);
            }
        }

        /// <summary>The text in a scanned PDF, page by page.</summary>
        public static async Task<string> RecognizePdfAsync(string path, string password, IProgress<string> progress)
        {
            List<ReadPage> pages = await ReadPdfAsync(path, password, progress);
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < pages.Count; i++)
            {
                if (i > 0) sb.AppendLine().AppendLine(Lang.T("----- Page {0} -----", i + 1)).AppendLine();
                sb.Append(pages[i].Text);
            }
            return sb.ToString();
        }

        /// <summary>The text in a scanned PDF, page by page, with each word's place.</summary>
        public static async Task<List<ReadPage>> ReadPdfAsync(string path, string password, IProgress<string> progress)
        {
            OcrEngine engine = CreateOcr();
            PdfDocument doc = await OpenPdfAsync(path, password);
            List<ReadPage> pages = new List<ReadPage>();
            uint max = Math.Min(2400u, OcrEngine.MaxImageDimension);
            for (uint i = 0; i < doc.PageCount; i++)
            {
                progress?.Report(Lang.T("Reading page {0} of {1}…", i + 1, doc.PageCount));
                using (PdfPage page = doc.GetPage(i))
                using (InMemoryRandomAccessStream stream = new InMemoryRandomAccessStream())
                {
                    PdfPageRenderOptions options = new PdfPageRenderOptions();
                    if (page.Size.Width >= page.Size.Height) options.DestinationWidth = max;
                    else options.DestinationHeight = max;
                    await page.RenderToStreamAsync(stream, options);
                    stream.Seek(0);
                    SoftwareBitmap bmp = await DecodeAsync(stream);
                    OcrResult result = await engine.RecognizeAsync(bmp);
                    pages.Add(Read(result, bmp.PixelWidth, bmp.PixelHeight));
                }
            }
            return pages;
        }
    }
}
