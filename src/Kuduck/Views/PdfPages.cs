// The PDF tool pages: merge, split, compress, lock and unlock, PDF to Word and Excel, Word to PDF, and copying text
// from scans.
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
    public class MergePage : ToolPage
    {
        /// <summary>The new PDF's name.</summary>
        private readonly TextBox _name;

        /// <summary>Builds the merge page.</summary>
        public MergePage()
            : base("merge", "Merge PDFs", true, "PDFs", FileHelpers.PdfFilter, FileHelpers.IsPdf, true, true, "Merge", 2)
        {
            _name = new TextBox { Text = "merged.pdf" };
            Options.Children.Add(Ui.Field("Output file name", _name));
            Options.Children.Add(Ui.Hint("Files are joined top to bottom. Use the arrows to change the order."));
        }

        /// <summary>The button's words, with how many PDFs.</summary>
        protected override string ButtonText(int n) => n >= 2 ? Lang.T("Merge {0} files", n) : "Add at least 2 PDFs";

        /// <summary>Joins the PDFs into one.</summary>
        protected override async Task<ToolResult> RunAsync(IProgress<string> progress)
        {
            List<string> files = new List<string>(Files);
            string name = _name.Text;
            string output = await Task.Run(() => PdfEngine.Merge(files, name, progress));
            return new ToolResult
            {
                Outputs = { output },
                Message = Lang.T("Saved {0}.", Path.GetFileName(output)),
                Summary = Lang.T("You merged {0} PDFs into one.", files.Count)
            };
        }
    }

    public class SplitPage : ToolPage
    {
        /// <summary>By page ranges, or every so many pages.</summary>
        private readonly ChipGroup _mode;
        /// <summary>The ranges ("1-3, 5").</summary>
        private readonly TextBox _ranges;
        /// <summary>How many pages each file gets.</summary>
        private readonly TextBox _every;
        /// <summary>The ranges box.</summary>
        private readonly StackPanel _rangesPanel;
        /// <summary>The "every" box.</summary>
        private readonly StackPanel _everyPanel;
        /// <summary>How many pages the PDF has.</summary>
        private readonly TextBlock _info;
        /// <summary>That number.</summary>
        private int _pageCount;

        /// <summary>Builds the split page.</summary>
        public SplitPage()
            : base("split", "Split PDF", true, "a PDF", FileHelpers.PdfFilter, FileHelpers.IsPdf, false, false, "Split")
        {
            _info = Ui.Hint("");
            _info.Margin = new Thickness(0, 4, 0, 0);
            Options.Children.Add(_info);
            Options.Children.Add(Ui.Section("How to split", "PdfAccentBrush"));
            _mode = new ChipGroup(3).Add("each", "Every page").Add("ranges", "Page ranges").Add("every", "Every N pages");
            Options.Children.Add(_mode);
            _ranges = new TextBox { Text = "1-3, 4-end" };
            _rangesPanel = Ui.Field("Ranges (one file per range)", _ranges);
            _rangesPanel.Children.Add(Ui.Hint("Example: 1-3, 5, 8-end"));
            Options.Children.Add(_rangesPanel);
            _every = Ui.NumberBox(2);
            _everyPanel = Ui.Field("Pages per file", _every);
            Options.Children.Add(_everyPanel);
            _mode.Changed += (s, e) => UpdateMode();
            UpdateMode();
        }

        /// <summary>Shows the box for the way chosen.</summary>
        private void UpdateMode()
        {
            if (_rangesPanel == null) return;
            _rangesPanel.Visibility = _mode.Value == "ranges" ? Visibility.Visible : Visibility.Collapsed;
            _everyPanel.Visibility = _mode.Value == "every" ? Visibility.Visible : Visibility.Collapsed;
        }

        /// <summary>Another PDF chosen: its pages are counted.</summary>
        protected override async void OnFilesChanged()
        {
            if (_info == null) return;
            _pageCount = 0;
            _info.Text = "";
            if (Files.Count == 0) return;
            string file = Files[0];
            try
            {
                _pageCount = await Task.Run(() => PdfEngine.PageCount(file));
                _info.Text = Lang.T("This PDF has {0}.", Count(_pageCount, "page"));
            }
            catch (Exception ex)
            {
                _info.Text = FileHelpers.Friendly(ex);
            }
        }

        /// <summary>Uses the choices of the last time.</summary>
        public override void ApplyPreset(Dictionary<string, string> s)
        {
            _mode.Value = Get(s, "mode", "each");
            _ranges.Text = Get(s, "ranges", _ranges.Text);
            _every.Text = Get(s, "every", _every.Text);
            UpdateMode();
        }

        /// <summary>Why it can't be split yet, or null.</summary>
        protected override string Validate()
        {
            if (_pageCount == 0) return "Couldn't read this PDF.";
            if (_mode.Value == "ranges" && PdfEngine.ParseRanges(_ranges.Text, _pageCount) == null)
                return Lang.T("Check the ranges — pages go from 1 to {0}.", _pageCount);
            return null;
        }

        /// <summary>Splits the PDF into new files.</summary>
        protected override async Task<ToolResult> RunAsync(IProgress<string> progress)
        {
            string file = Files[0];
            List<List<int>> groups;
            string summary;
            switch (_mode.Value)
            {
                case "ranges":
                    groups = PdfEngine.ParseRanges(_ranges.Text, _pageCount);
                    summary = Lang.T("You split a PDF into ranges {0}.", _ranges.Text.Trim());
                    break;
                case "every":
                    int n = Ui.ReadInt(_every, 2, 1, 10000);
                    groups = Enumerable.Range(0, (_pageCount + n - 1) / n)
                        .Select(g => Enumerable.Range(g * n, Math.Min(n, _pageCount - g * n)).ToList()).ToList();
                    summary = Lang.T("You split a PDF every {0}.", Count(n, "page"));
                    break;
                default:
                    groups = Enumerable.Range(0, _pageCount).Select(p => new List<int> { p }).ToList();
                    summary = "You split a PDF into single pages.";
                    break;
            }
            List<string> outputs = await Task.Run(() => PdfEngine.Split(file, groups, progress));
            ToolResult result = new ToolResult { Outputs = outputs, Message = Lang.T("Saved {0}.", Count(outputs.Count, "file")), Summary = summary };
            result.Settings["mode"] = _mode.Value;
            result.Settings["ranges"] = _ranges.Text;
            result.Settings["every"] = _every.Text;
            return result;
        }
    }

    public class PdfCompressPage : ToolPage
    {
        /// <summary>How much smaller: a little, medium or a lot.</summary>
        private readonly ChipGroup _level;

        /// <summary>Builds the compress page.</summary>
        public PdfCompressPage()
            : base("pdfcompress", "Compress PDF", true, "PDFs", FileHelpers.PdfFilter, FileHelpers.IsPdf, true, false, "Compress")
        {
            Options.Children.Add(Ui.Section("Compression", "PdfAccentBrush"));
            _level = new ChipGroup(3)
                .Add("light", "Light", "best quality")
                .Add("medium", "Medium", "recommended")
                .Add("strong", "Strong", "smallest file");
            _level.Value = "medium";
            Options.Children.Add(_level);
            Options.Children.Add(Ui.Hint("Shrinks the photos inside the PDF. Text stays sharp. PDFs that are mostly text may not get much smaller."));
        }

        /// <summary>Uses the choices of the last time.</summary>
        public override void ApplyPreset(Dictionary<string, string> s) => _level.Value = Get(s, "level", "medium");

        /// <summary>Makes each PDF smaller, as new files.</summary>
        protected override async Task<ToolResult> RunAsync(IProgress<string> progress)
        {
            string level = _level.Value ?? "medium";
            int quality = level == "light" ? 80 : level == "strong" ? 45 : 65;
            int maxSide = level == "light" ? 2400 : level == "strong" ? 1200 : 1700;
            List<string> files = new List<string>(Files);
            ToolResult result = new ToolResult();
            long before = 0, after = 0;
            await Task.Run(() =>
            {
                for (int i = 0; i < files.Count; i++)
                {
                    progress.Report(Lang.T("Compressing {0} of {1}…", i + 1, files.Count));
                    string output = PdfEngine.Compress(files[i], quality, maxSide, progress);
                    before += new FileInfo(files[i]).Length;
                    after += new FileInfo(output).Length;
                    result.Outputs.Add(output);
                }
            });
            double saved = before > 0 ? 100.0 * (before - after) / before : 0;
            result.Message = saved >= 1
                ? Lang.T("Done: {0} → {1} ({2}% smaller).", FileHelpers.SizeText(before), FileHelpers.SizeText(after), (saved).ToString("0"))
                : "Done, but this PDF couldn't be made much smaller.";
            result.Summary = Lang.T("You compressed {0} ({1}).", Count(files.Count, "PDF"), level == "light" ? Lang.T("light") : level == "strong" ? Lang.T("strong") : Lang.T("medium"));
            result.Settings["level"] = level;
            return result;
        }
    }

    public class LockPage : ToolPage
    {
        /// <summary>Lock or unlock.</summary>
        private readonly ChipGroup _mode;
        /// <summary>The password.</summary>
        private readonly PasswordBox _password;
        /// <summary>The password again (when locking).</summary>
        private readonly PasswordBox _confirm;
        /// <summary>The box for it.</summary>
        private readonly StackPanel _confirmPanel;

        /// <summary>Builds the lock page.</summary>
        public LockPage()
            : base("lock", "Lock / Unlock PDF", true, "PDFs", FileHelpers.PdfFilter, FileHelpers.IsPdf, true, false, "Lock")
        {
            Options.Children.Add(Ui.Section("Action", "PdfAccentBrush"));
            _mode = new ChipGroup(2).Add("lock", "Add a password").Add("unlock", "Remove a password");
            Options.Children.Add(_mode);
            _password = new PasswordBox();
            Options.Children.Add(Ui.Field("Password", _password));
            _confirm = new PasswordBox();
            _confirmPanel = Ui.Field("Type it again", _confirm);
            Options.Children.Add(_confirmPanel);
            Options.Children.Add(Ui.Hint("To remove a password you need to know it. KUDUCK doesn't store passwords."));
            _mode.Changed += (s, e) =>
            {
                _confirmPanel.Visibility = _mode.Value == "lock" ? Visibility.Visible : Visibility.Collapsed;
                UpdateButton();
            };
        }

        /// <summary>The button's words: lock or unlock.</summary>
        protected override string ButtonText(int n)
        {
            string verb = _mode?.Value == "unlock" ? "Unlock" : "Lock";
            return n > 1 ? Lang.T("{0} {1} files", Lang.T(verb), n) : verb;
        }

        /// <summary>Why it can't be done yet (no password, or they differ), or null.</summary>
        protected override string Validate()
        {
            if (_password.Password.Length == 0) return "Enter a password.";
            if (_mode.Value == "lock" && _password.Password != _confirm.Password) return "The two passwords don't match.";
            return null;
        }

        /// <summary>Locks or unlocks each PDF, as new files.</summary>
        protected override async Task<ToolResult> RunAsync(IProgress<string> progress)
        {
            bool unlock = _mode.Value == "unlock";
            string pw = _password.Password;
            List<string> files = new List<string>(Files);
            ToolResult result = new ToolResult();
            await Task.Run(() =>
            {
                foreach (string f in files)
                    result.Outputs.Add(unlock ? PdfEngine.Unlock(f, pw) : PdfEngine.Lock(f, pw));
            });
            _password.Clear();
            _confirm.Clear();
            result.Message = unlock ? Lang.T("Unlocked {0}.", Count(files.Count, "file")) : Lang.T("Locked {0}.", Count(files.Count, "file"));
            result.Summary = unlock ? Lang.T("You removed the password from {0}.", Count(files.Count, "PDF")) : Lang.T("You password-protected {0}.", Count(files.Count, "PDF"));
            result.Settings["mode"] = unlock ? "unlock" : "lock";
            return result;
        }

        /// <summary>Uses the choices of the last time.</summary>
        public override void ApplyPreset(Dictionary<string, string> s) => _mode.Value = Get(s, "mode", "lock");
    }

    /// <summary>PDF → Word and PDF → Excel (via the bundled helper).</summary>
    public class PdfConvertPage : ToolPage
    {
        /// <summary>True for PDF to Excel, false for PDF to Word.</summary>
        private readonly bool _excel;
        /// <summary>The PDF's password, when it has one.</summary>
        private readonly PasswordBox _password;

        /// <summary>Builds the PDF to Word (or Excel) page.</summary>
        public PdfConvertPage(bool excel)
            : base(excel ? "pdf2excel" : "pdf2word", excel ? "PDF → Excel" : "PDF → Word", true, "PDFs",
                   FileHelpers.PdfFilter, FileHelpers.IsPdf, true, false, "Convert")
        {
            _excel = excel;
            _password = new PasswordBox();
            Options.Children.Add(Ui.Field("Password (only if the PDF has one)", _password));
            Options.Children.Add(Ui.Hint(excel
                ? "Tables become spreadsheet rows, one sheet per page. Works with PDFs that contain real text."
                : "Keeps text, headings, tables and pictures. Works with PDFs that contain real text — for scans use Scan → Text."));
        }

        /// <summary>Turns each PDF into a Word document (or Excel workbook).</summary>
        protected override async Task<ToolResult> RunAsync(IProgress<string> progress)
        {
            string pw = _password.Password;
            List<string> files = new List<string>(Files);
            ToolResult result = new ToolResult();
            string lastMessage = null;
            for (int i = 0; i < files.Count; i++)
            {
                progress.Report(Lang.T("Converting {0} of {1}… (large files take a while)", i + 1, files.Count));
                string output = FileHelpers.OutputPath(files[i], "", _excel ? ".xlsx" : ".docx");
                lastMessage = await HelperRunner.ConvertAsync(_excel ? "pdf2excel" : "pdf2word", files[i], output, pw);
                result.Outputs.Add(output);
            }
            result.Message = files.Count == 1 ? lastMessage : Lang.T("Converted {0} files.", files.Count);
            result.Summary = Lang.T("You converted {0} to {1}.", Count(files.Count, "PDF"), (_excel ? "Excel" : "Word"));
            return result;
        }
    }

    public class WordToPdfPage : ToolPage
    {
        /// <summary>Builds the Word to PDF page.</summary>
        public WordToPdfPage()
            : base("word2pdf", "Word → PDF", true, "Word files", FileHelpers.WordFilter, FileHelpers.IsWord, true, false, "Convert to PDF")
        {
            Options.Children.Add(Ui.Hint(WordConverter.WordInstalled
                ? "Uses Microsoft Word on this PC, so the PDF looks exactly like your document."
                : WordConverter.FindLibreOffice() != null
                    ? "Uses LibreOffice on this PC."
                    : "Needs Microsoft Word or the free LibreOffice installed on this PC."));
        }

        /// <summary>Turns each document into a PDF.</summary>
        protected override async Task<ToolResult> RunAsync(IProgress<string> progress)
        {
            List<string> files = new List<string>(Files);
            ToolResult result = new ToolResult();
            for (int i = 0; i < files.Count; i++)
            {
                progress.Report(Lang.T("Converting {0} of {1}…", i + 1, files.Count));
                result.Outputs.Add(await WordConverter.ConvertAsync(files[i]));
            }
            result.Message = Lang.T("Saved {0}.", Count(result.Outputs.Count, "PDF"));
            result.Summary = Lang.T("You turned {0} into PDF.", Count(files.Count, "Word file"));
            return result;
        }
    }

    public class OcrPage : ToolPage
    {
        /// <summary>The PDF's password, when it has one.</summary>
        private readonly PasswordBox _password;
        /// <summary>Also make a searchable PDF.</summary>
        private readonly CheckBox _searchable;
        /// <summary>The text read, to copy.</summary>
        private readonly TextBox _text;
        /// <summary>The part with that text.</summary>
        private readonly StackPanel _textPanel;

        /// <summary>Builds the copy-text-from-scans page.</summary>
        public OcrPage()
            : base("ocr", "Scan → Text", true, "scans (images or PDFs)",
                   "Scans|*.pdf;*.jpg;*.jpeg;*.png;*.bmp;*.tif;*.tiff;*.webp|All files|*.*",
                   p => FileHelpers.IsPdf(p) || FileHelpers.IsImage(p), true, false, "Read text")
        {
            _password = new PasswordBox();
            Options.Children.Add(Ui.Field("PDF password (only if it has one)", _password));
            _searchable = new CheckBox { Content = "Also make a PDF you can search and copy text from", IsChecked = true, Margin = new Thickness(0, 10, 0, 0) };
            Options.Children.Add(_searchable);
            Options.Children.Add(Ui.Hint("Reads the text from scanned pages and photos of documents, shows it here to copy, and saves it as a .txt file. " +
                                         "The searchable PDF looks the same as the scan, but you can select and copy its words in any PDF viewer. " +
                                         "Uses the text recognition built into Windows, in your Windows display languages."));

            // The text read, to copy straight away.
            _text = new TextBox
            {
                IsReadOnly = true, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, Height = 220,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto, FontSize = 12.5, Margin = new Thickness(0, 4, 0, 0)
            };
            Button copy = new Button { Content = "Copy all", Margin = new Thickness(0, 6, 0, 0), HorizontalAlignment = HorizontalAlignment.Left };
            copy.Click += (s, e) =>
            {
                try
                {
                    Clipboard.SetText(_text.Text ?? string.Empty);
                    SetStatus(Lang.T("The text is copied. Paste it anywhere with Ctrl+V."), "SuccessBrush");
                }
                catch (System.Runtime.InteropServices.COMException) { SetStatus("The clipboard is busy. Try again.", "ErrorBrush"); }
            };
            _textPanel = Ui.Field("The text read", _text);
            _textPanel.Margin = new Thickness(0, 12, 0, 0);
            _textPanel.Children.Add(copy);
            _textPanel.Visibility = Visibility.Collapsed;
            Options.Children.Add(_textPanel);
        }

        /// <summary>
        /// Reads the text of each picture or scanned PDF and saves it (and a searchable PDF when asked).
        /// </summary>
        protected override async Task<ToolResult> RunAsync(IProgress<string> progress)
        {
            string pw = _password.Password;
            bool searchable = _searchable.IsChecked == true;
            List<string> files = new List<string>(Files);
            ToolResult result = new ToolResult();
            System.Text.StringBuilder all = new System.Text.StringBuilder();
            int pdfs = 0;
            for (int i = 0; i < files.Count; i++)
            {
                progress.Report(Lang.T("Reading {0} of {1}…", i + 1, files.Count));
                string f = files[i];
                string text;
                if (FileHelpers.IsPdf(f))
                {
                    List<WinRt.ReadPage> pages = await Task.Run(() => WinRt.ReadPdfAsync(f, pw, progress));
                    text = string.Join(Environment.NewLine + Environment.NewLine,
                        pages.Select((p, n) => (n > 0 ? Lang.T("----- Page {0} -----", n + 1) + Environment.NewLine + Environment.NewLine : string.Empty) + p.Text));
                    if (searchable)
                    {
                        result.Outputs.Add(await Task.Run(() => TextLayer.AddToPdf(f, pw, pages.Select(p => p.Words).ToList())));
                        pdfs++;
                    }
                }
                else
                {
                    WinRt.ReadPage page = await Task.Run(() => WinRt.ReadImageAsync(f));
                    text = page.Text;
                    if (searchable)
                    {
                        result.Outputs.Add(await Task.Run(() =>
                        {
                            using (ImageMagick.MagickImage img = ImageEngine.Load(f))
                            {
                                byte[] png = img.ToByteArray(ImageMagick.MagickFormat.Png32);
                                var picture = new List<(byte[], int, int, List<WordBox>)> { (png, (int)img.Width, (int)img.Height, page.Words) };
                                return TextLayer.FromPictures(picture, FileHelpers.OutputPath(f, "_searchable", ".pdf"));
                            }
                        }));
                        pdfs++;
                    }
                }
                string output = FileHelpers.OutputPath(f, "_text", ".txt");
                File.WriteAllText(output, text, new System.Text.UTF8Encoding(true));
                result.Outputs.Insert(0, output);
                if (files.Count > 1) all.AppendLine(Lang.T("===== {0} =====", Path.GetFileName(f))).AppendLine();
                all.AppendLine(text);
            }
            _text.Text = all.ToString().Trim();
            _textPanel.Visibility = Visibility.Visible;
            int texts = result.Outputs.Count - pdfs;
            result.Message = pdfs > 0
                ? Lang.T("Saved {0} and {1}. The text is below to copy.", Count(texts, "text file"), Count(pdfs, "searchable PDF"))
                : Lang.T("Saved {0}. The text is below to copy.", Count(texts, "text file"));
            result.Summary = Lang.T("You read the text from {0}.", Count(files.Count, "scan"));
            return result;
        }
    }
}
