// The PDF → Images page: every page, or the pages chosen, of one or more PDFs made into JPG or PNG pictures, as sharp as
// chosen (for the screen, good, or for printing). Windows' own PDF reader draws the pages; each PDF's pictures go into a
// folder of their own beside it (Tools/PdfPictures.cs). The PDFs themselves are only read.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Kuduck.Controls;
using Kuduck.Services;
using Kuduck.Tools;

namespace Kuduck.Views
{
    public class PdfToImagesPage : ToolPage
    {
        /// <summary>Every page, or some.</summary>
        private readonly ChipGroup _which;
        /// <summary>The pages wanted ("1-3, 5, 8-end").</summary>
        private readonly TextBox _ranges;
        /// <summary>The box for the pages wanted.</summary>
        private readonly StackPanel _rangesPanel;
        /// <summary>JPG or PNG.</summary>
        private readonly ChipGroup _format;
        /// <summary>How sharp.</summary>
        private readonly ChipGroup _sharpness;
        /// <summary>The password of a locked PDF.</summary>
        private readonly PasswordBox _password;

        /// <summary>Builds the page.</summary>
        public PdfToImagesPage()
            : base("pdf2img", "PDF to images", true, "PDFs", FileHelpers.PdfFilter, FileHelpers.IsPdf, true, false, "Make pictures")
        {
            Options.Children.Add(Ui.Section("Pages", "PdfAccentBrush"));
            _which = new ChipGroup(2).Add("all", "Every page").Add("some", "Some pages");
            Options.Children.Add(_which);
            _ranges = new TextBox { Text = "1" };
            _rangesPanel = Ui.Field("Pages", _ranges);
            _rangesPanel.Children.Add(Ui.Hint("Example: 1-3, 5, 8-end"));
            Options.Children.Add(_rangesPanel);

            Options.Children.Add(Ui.Section("Save as", "PdfAccentBrush"));
            _format = new ChipGroup(2).Add("jpg", "JPG", "smaller files").Add("png", "PNG", "sharpest text");
            Options.Children.Add(_format);

            Options.Children.Add(Ui.Section("Sharpness", "PdfAccentBrush"));
            _sharpness = new ChipGroup(3).Add("96", "Screen", "96 dpi").Add("150", "Good", "150 dpi").Add("300", "Print", "300 dpi");
            _sharpness.Value = "150";
            Options.Children.Add(_sharpness);

            _password = new PasswordBox();
            Options.Children.Add(Ui.Field("Password (only for a locked PDF)", _password));
            Options.Children.Add(Ui.Hint("Each PDF's pictures go into a folder of their own next to it (\"name pages\"). The PDFs aren't changed."));

            _which.Changed += (s, e) => UpdatePanels();
            UpdatePanels();
        }

        /// <summary>Shows the box for the pages wanted when "Some pages" is chosen.</summary>
        private void UpdatePanels()
        {
            if (_rangesPanel == null) return;
            _rangesPanel.Visibility = _which.Value == "some" ? Visibility.Visible : Visibility.Collapsed;
        }

        /// <summary>Checks the pages wanted can be read at all.</summary>
        protected override string Validate()
        {
            // Checked against a PDF of 10,000 pages, so "8-end" lists a sensible number of pages.
            if (_which.Value == "some" && PdfEngine.ParseRanges(_ranges.Text, 10000) == null)
                return Lang.T("Check the pages: for example 1-3, 5, 8-end.");
            return null;
        }

        /// <summary>Uses the choices of the last time.</summary>
        public override void ApplyPreset(Dictionary<string, string> s)
        {
            _which.Value = Get(s, "which", _which.Value);
            _ranges.Text = Get(s, "ranges", _ranges.Text);
            _format.Value = Get(s, "format", _format.Value);
            _sharpness.Value = Get(s, "dpi", _sharpness.Value);
            UpdatePanels();
        }

        /// <summary>Draws each page wanted and saves it as a picture.</summary>
        protected override async Task<ToolResult> RunAsync(IProgress<string> progress)
        {
            List<string> files = new List<string>(Files);
            bool every = _which.Value != "some";
            string ranges = _ranges.Text;
            string format = _format.Value ?? string.Empty; // anything but PNG is saved as JPG
            int dpi = int.TryParse(_sharpness.Value, out int d) ? d : 150;
            string password = _password.Password;
            ToolResult result = new ToolResult();
            int failed = 0;
            string firstError = null;
            foreach (string pdf in files)
            {
                string name = Path.GetFileName(pdf);
                try
                {
                    global::Windows.Data.Pdf.PdfDocument doc;
                    try { doc = await WinRt.OpenPdfAsync(pdf, password); }
                    catch (Exception ex) when (!(ex is UnauthorizedAccessException))
                    {
                        throw new InvalidOperationException(string.IsNullOrEmpty(password)
                            ? Lang.T("{0} couldn't be opened. If it has a password, type it in the box above.", name)
                            : Lang.T("{0} couldn't be opened with that password.", name));
                    }
                    int count = (int)doc.PageCount;
                    List<int> pages = PdfPictures.Pages(ranges, count, every);
                    if (pages == null || pages.Count == 0)
                        throw new InvalidOperationException(Lang.T("{0} has {1}: check the pages wanted.", name, Count(count, "page")));
                    string folder = PdfPictures.FolderFor(pdf);
                    for (int i = 0; i < pages.Count; i++)
                    {
                        progress.Report(files.Count == 1
                            ? Lang.T("Page {0} of {1}…", i + 1, pages.Count)
                            : Lang.T("{0}: page {1} of {2}…", name, i + 1, pages.Count));
                        byte[] png = await WinRt.RenderPageAtDpiAsync(doc, (uint)pages[i], dpi);
                        string pageName = PdfPictures.PageName(pdf, pages[i], count, ".png");
                        result.Outputs.Add(await Task.Run(() => PdfPictures.Save(png, folder, pageName, format, dpi)));
                    }
                }
                catch (Exception ex)
                {
                    if (FileHelpers.IsPermissionProblem(ex)) throw;
                    failed++;
                    if (firstError == null) firstError = FileHelpers.Friendly(ex);
                }
            }
            if (result.Outputs.Count == 0) throw new InvalidOperationException(firstError ?? "Nothing was saved.");
            result.Message = failed == 0
                ? Lang.T("Saved {0}.", Count(result.Outputs.Count, "picture"))
                : Lang.T("Saved {0}, {1} failed: {2}", Count(result.Outputs.Count, "picture"), failed, firstError);
            result.Summary = Lang.T("You made {0} from {1}.", Count(result.Outputs.Count, "picture"), Count(files.Count - failed, "PDF"));
            result.Settings = new Dictionary<string, string>
            {
                { "which", _which.Value }, { "ranges", _ranges.Text }, { "format", format }, { "dpi", dpi.ToString() }
            };
            return result;
        }
    }
}
