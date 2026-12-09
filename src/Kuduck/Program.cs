// Where KUDUCK starts: commands for scripts run first, with no window (Services/Commands.cs); anything else starts the
// app with its icon by the clock.
// What it writes stays in English: scripts read it. lang.py: only Lang.T texts
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Kuduck.Services;
using Kuduck.Tools;
using Kuduck.Views;

namespace Kuduck
{
    public static class Program
    {
        [STAThread]
        public static int Main(string[] args)
        {
            if (Commands.IsScript(args))
            {
                Commands.DrawWords = WatermarkPage.DrawWords;
                Commands.PdfPages = PdfPages;
                return Commands.Run(args);
            }
            App app = new App();
            app.InitializeComponent();
            return app.Run();
        }

        /// <summary>Pictures of a PDF's pages with Windows' PDF reader, as the PDF to images page makes them.</summary>
        private static List<string> PdfPages(string pdf, string ranges, int dpi, string kind, string folder)
        {
            return Task.Run(async () =>
            {
                global::Windows.Data.Pdf.PdfDocument doc;
                try { doc = await WinRt.OpenPdfAsync(pdf, null); }
                catch (Exception ex) when (!(ex is UnauthorizedAccessException))
                {
                    throw new InvalidOperationException("It couldn't be opened. If it has a password, use the window: passwords aren't taken on a command line.");
                }
                int count = (int)doc.PageCount;
                List<int> pages = PdfPictures.Pages(ranges, count, ranges == null);
                if (pages == null || pages.Count == 0)
                    throw new InvalidOperationException($"--pages doesn't fit: it has {count} page{(count == 1 ? "" : "s")}.");
                List<string> made = new List<string>();
                foreach (int p in pages)
                {
                    byte[] png = await WinRt.RenderPageAtDpiAsync(doc, (uint)p, dpi);
                    made.Add(PdfPictures.Save(png, folder, PdfPictures.PageName(pdf, p, count, ".png"), kind, dpi));
                }
                return made;
            }).GetAwaiter().GetResult();
        }
    }
}
