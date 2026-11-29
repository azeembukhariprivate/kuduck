// The list of tools: their keys, names, icons and pages, for the home page and the duck.
using System;
using System.Collections.Generic;
using System.Linq;
using Kuduck.Services;

namespace Kuduck.Views
{
    public class ToolInfo
    {
        /// <summary>A short key kept in settings.</summary>
        public string Key { get; set; }
        /// <summary>Its name.</summary>
        public string Label { get; set; }
        /// <summary>Its icon's key.</summary>
        public string Icon { get; set; }
        /// <summary>True for PDF tools (orange), false for image tools (blue).</summary>
        public bool Pdf { get; set; }
        /// <summary>Makes its page.</summary>
        public Func<IToolView> Create { get; set; }
    }

    public static class ToolRegistry
    {
        /// <summary>The image tools.</summary>
        public static readonly List<ToolInfo> Image = new List<ToolInfo>
        {
            new ToolInfo { Key = "resize", Label = "Resize", Icon = "IcoResize", Create = () => new ImageToolPage("resize") },
            new ToolInfo { Key = "convert", Label = "Convert", Icon = "IcoConvert", Create = () => new ImageToolPage("convert") },
            new ToolInfo { Key = "compress", Label = "Compress", Icon = "IcoCompress", Create = () => new ImageToolPage("compress") },
            new ToolInfo { Key = "watermark", Label = "Watermark", Icon = "IcoWatermark", Create = () => new WatermarkPage() },
            new ToolInfo { Key = "passport", Label = "Passport", Icon = "IcoPassport", Create = () => new PassportPage() },
            new ToolInfo { Key = "removebg", Label = "Remove BG", Icon = "IcoScissors", Create = () => new RemoveBgPage() },
            new ToolInfo { Key = "img2pdf", Label = "Images → PDF", Icon = "IcoImages", Create = () => new ImagesToPdfPage() },
        };

        /// <summary>The PDF tools.</summary>
        public static readonly List<ToolInfo> Pdf = new List<ToolInfo>
        {
            new ToolInfo { Key = "merge", Label = "Merge", Icon = "IcoMerge", Pdf = true, Create = () => new MergePage() },
            new ToolInfo { Key = "split", Label = "Split", Icon = "IcoSplit", Pdf = true, Create = () => new SplitPage() },
            new ToolInfo { Key = "pdfcompress", Label = "Compress", Icon = "IcoCompress", Pdf = true, Create = () => new PdfCompressPage() },
            new ToolInfo { Key = "pdf2word", Label = "PDF → Word", Icon = "IcoWord", Pdf = true, Create = () => new PdfConvertPage(false) },
            new ToolInfo { Key = "pdf2excel", Label = "PDF → Excel", Icon = "IcoExcel", Pdf = true, Create = () => new PdfConvertPage(true) },
            new ToolInfo { Key = "pdf2img", Label = "PDF → Images", Icon = "IcoImages", Pdf = true, Create = () => new PdfToImagesPage() },
            new ToolInfo { Key = "word2pdf", Label = "Word → PDF", Icon = "IcoToPdf", Pdf = true, Create = () => new WordToPdfPage() },
            new ToolInfo { Key = "pages", Label = "Pages", Icon = "IcoPages", Pdf = true, Create = () => new PagesPage() },
            new ToolInfo { Key = "lock", Label = "Lock / Unlock", Icon = "IcoLock", Pdf = true, Create = () => new LockPage() },
            new ToolInfo { Key = "ocr", Label = "Scan → Text", Icon = "IcoOcr", Pdf = true, Create = () => new OcrPage() },
            new ToolInfo { Key = "fillform", Label = "Fill form", Icon = "IcoForm", Pdf = true, Create = () => new FillFormPage() },
            new ToolInfo { Key = "sign", Label = "Sign", Icon = "IcoSign", Pdf = true, Create = () => new SignPage() },
        };

        /// <summary>A tool by its key.</summary>
        public static ToolInfo Find(string key) =>
            Image.Concat(Pdf).FirstOrDefault(t => t.Key == key);

        /// <summary>Picks a sensible tool for files dropped on the duck or the home screen.</summary>
        public static string RouteFor(IReadOnlyList<string> files)
        {
            if (files.Count == 0) return null;
            int pdfs = files.Count(FileHelpers.IsPdf);
            int images = files.Count(FileHelpers.IsImage);
            int words = files.Count(FileHelpers.IsWord);
            if (words > 0 && words >= pdfs && words >= images) return "word2pdf";
            if (pdfs > 0 && pdfs >= images) return pdfs > 1 ? "merge" : "pages";
            if (images > 0) return "resize";
            return null;
        }
    }
}
