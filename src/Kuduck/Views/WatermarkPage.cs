// The Watermark page: words or a picture (a logo) put on many photos at once, in one of nine places or repeated across
// the whole photo, at a size and strength chosen once, with a preview of the first photo. The photos can be made smaller
// in the same go. Words are drawn by Windows (so every language's letters come out right), then put on the photos by
// Tools/Watermark.cs. The choices are kept for next time.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Kuduck.Controls;
using Kuduck.Services;
using Kuduck.Tools;

namespace Kuduck.Views
{
    public class WatermarkPage : ToolPage
    {
        /// <summary>Words or a picture.</summary>
        private readonly ChipGroup _kind;
        /// <summary>The words.</summary>
        private readonly TextBox _text;
        /// <summary>White or black words.</summary>
        private readonly ChipGroup _colour;
        /// <summary>The boxes for words.</summary>
        private readonly StackPanel _textPanel;
        /// <summary>The boxes for a picture.</summary>
        private readonly StackPanel _picturePanel;
        /// <summary>The picture's name, or what to choose.</summary>
        private readonly TextBlock _pictureName;
        /// <summary>Where it goes.</summary>
        private readonly ChipGroup _place;
        /// <summary>Repeated across the whole photo.</summary>
        private readonly CheckBox _across;
        /// <summary>How big, in percent of the photo's width.</summary>
        private readonly Slider _size;
        /// <summary>How strong, in percent.</summary>
        private readonly Slider _strength;
        /// <summary>Made smaller too: keep, or the longest side in pixels.</summary>
        private readonly ChipGroup _resize;
        /// <summary>The format to save as.</summary>
        private readonly ChipGroup _format;
        /// <summary>Leave out the hidden details.</summary>
        private readonly CheckBox _strip;
        /// <summary>The first photo with the watermark.</summary>
        private readonly Image _preview;
        /// <summary>What the preview shows, or why there's none.</summary>
        private readonly TextBlock _previewNote;
        /// <summary>Waits a moment after a change before the preview is made again.</summary>
        private readonly DispatcherTimer _debounce;
        /// <summary>The picture chosen, as a PNG.</summary>
        private byte[] _picture;
        /// <summary>Where the picture came from (kept for next time).</summary>
        private string _picturePath;
        /// <summary>Counts the previews, so an older one that ends late is dropped.</summary>
        private int _previewCount;

        /// <summary>Builds the page.</summary>
        public WatermarkPage()
            : base("watermark", "Watermark photos", false, "images", FileHelpers.ImageFilter, FileHelpers.IsImage,
                   true, false, "Watermark & save")
        {
            // ---- what
            Options.Children.Add(Ui.Section("Watermark", "ImageAccentBrush"));
            _kind = new ChipGroup(2).Add("text", "Words").Add("picture", "A picture (logo)");
            Options.Children.Add(_kind);

            _text = new TextBox { Text = "© " + DateTime.Now.Year, Margin = new Thickness(0, 8, 0, 0) };
            _colour = new ChipGroup(2).Add("white", "White").Add("black", "Black");
            _textPanel = new StackPanel();
            _textPanel.Children.Add(Ui.Field("Words", _text));
            _textPanel.Children.Add(Ui.Field("Colour", _colour));
            Options.Children.Add(_textPanel);

            _pictureName = Ui.Hint("A PNG with a see-through background looks best.");
            Button choose = new Button { Content = "Choose a picture…", HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 8, 0, 0) };
            choose.Click += (s, e) => ChoosePicture();
            _picturePanel = new StackPanel();
            _picturePanel.Children.Add(choose);
            _picturePanel.Children.Add(_pictureName);
            Options.Children.Add(_picturePanel);

            // ---- where
            Options.Children.Add(Ui.Section("Where", "ImageAccentBrush"));
            _place = new ChipGroup(3)
                .Add("tl", "Top left").Add("t", "Top").Add("tr", "Top right")
                .Add("l", "Left").Add("m", "Middle").Add("r", "Right")
                .Add("bl", "Bottom left").Add("b", "Bottom").Add("br", "Bottom right");
            _place.Value = "br";
            Options.Children.Add(_place);
            _across = new CheckBox { Content = "Repeat it across the whole photo", Margin = new Thickness(0, 8, 0, 0) };
            Options.Children.Add(_across);

            // ---- how big and how strong
            _size = AddSlider("Size (of the photo's width)", 5, 60, 25);
            _strength = AddSlider("Strength (lower shows more of the photo)", 10, 100, 60);

            // ---- preview
            Options.Children.Add(Ui.Section("Preview", "ImageAccentBrush"));
            _preview = new Image { Stretch = Stretch.Uniform };
            RenderOptions.SetBitmapScalingMode(_preview, BitmapScalingMode.HighQuality);
            Border frame = new Border { Height = 190, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4), Child = _preview, ClipToBounds = true };
            frame.SetResourceReference(Border.BorderBrushProperty, "InputBorderBrush");
            frame.SetResourceReference(Border.BackgroundProperty, "SurfaceBrush");
            Options.Children.Add(frame);
            _previewNote = Ui.Hint("Add photos to see how the first one will look.");
            Options.Children.Add(_previewNote);

            // ---- size and format of the results
            Options.Children.Add(Ui.Section("Also make them smaller", "ImageAccentBrush"));
            _resize = new ChipGroup(4).Add("0", "Keep size").Add("1920", "1920 px").Add("1280", "1280 px").Add("1080", "1080 px");
            Options.Children.Add(_resize);
            Options.Children.Add(Ui.Hint("The longest side, for sharing. Smaller photos are never made bigger."));
            Options.Children.Add(Ui.Section("Save as", "ImageAccentBrush"));
            _format = new ChipGroup(4).Add("keep", "Same").Add("jpg", "JPG").Add("png", "PNG").Add("webp", "WEBP");
            Options.Children.Add(_format);
            _strip = new CheckBox { Content = "Remove hidden info (location, camera details)", IsChecked = true, Margin = new Thickness(0, 10, 0, 0) };
            Options.Children.Add(_strip);
            Options.Children.Add(Ui.Hint("Watermarked copies are saved next to the photos (\"name_watermarked\"); the photos themselves aren't changed."));

            _debounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
            _debounce.Tick += async (s, e) => { _debounce.Stop(); await RefreshPreview(); };
            _kind.Changed += (s, e) => { UpdatePanels(); Schedule(); };
            _colour.Changed += (s, e) => Schedule();
            _text.TextChanged += (s, e) => Schedule();
            _place.Changed += (s, e) => Schedule();
            _across.Click += (s, e) => { _place.IsEnabled = _across.IsChecked != true; Schedule(); };

            if (SettingsStore.Current.Watermark != null) ApplyPreset(SettingsStore.Current.Watermark);
            UpdatePanels();
        }

        /// <summary>A slider with its name and value.</summary>
        private Slider AddSlider(string label, double min, double max, double value)
        {
            Grid row = new Grid { Margin = new Thickness(0, 12, 0, 4) };
            row.Children.Add(Ui.Text(label, 12, FontWeights.SemiBold, "MutedBrush"));
            TextBlock shown = Ui.Text((int)value + "%", 12, FontWeights.SemiBold, "MutedBrush");
            shown.HorizontalAlignment = HorizontalAlignment.Right;
            row.Children.Add(shown);
            Options.Children.Add(row);
            Slider slider = new Slider { Minimum = min, Maximum = max, Value = value, IsSnapToTickEnabled = true, TickFrequency = 5 };
            slider.ValueChanged += (s, e) =>
            {
                shown.Text = (int)slider.Value + "%";
                Schedule();
            };
            Options.Children.Add(slider);
            return slider;
        }

        /// <summary>Shows the boxes for words or for a picture.</summary>
        private void UpdatePanels()
        {
            if (_picturePanel == null) return;
            bool words = _kind.Value != "picture";
            _textPanel.Visibility = words ? Visibility.Visible : Visibility.Collapsed;
            _picturePanel.Visibility = words ? Visibility.Collapsed : Visibility.Visible;
            _place.IsEnabled = _across.IsChecked != true;
        }

        /// <summary>Asks for the picture to put on the photos.</summary>
        private void ChoosePicture()
        {
            Microsoft.Win32.OpenFileDialog dialog = new Microsoft.Win32.OpenFileDialog { Filter = Lang.T("Pictures") + "|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff;*.webp" };
            if (dialog.ShowDialog() != true) return;
            LoadPicture(dialog.FileName, true);
        }

        /// <summary>Reads the picture to put on the photos; says what went wrong when it can't.</summary>
        public bool LoadPicture(string path, bool tell)
        {
            try
            {
                using (ImageMagick.MagickImage img = ImageEngine.Load(path))
                    _picture = img.ToByteArray(ImageMagick.MagickFormat.Png32);
                _picturePath = path;
                _pictureName.Text = Path.GetFileName(path);
                Schedule();
                return true;
            }
            catch (Exception ex)
            {
                _picture = null;
                if (tell) SetStatus(Lang.T("That picture couldn't be opened: {0}", FileHelpers.Friendly(ex)), "ErrorBrush");
                return false;
            }
        }

        /// <summary>The mark as a PNG: the words drawn, or the picture chosen; null when there's none yet.</summary>
        private byte[] Mark()
        {
            if (_kind.Value == "picture") return _picture;
            string words = _text.Text.Trim();
            if (words.Length == 0) return null;
            return DrawWords(words, _colour.Value == "black");
        }

        /// <summary>Words drawn as a mark (PNG, see-through around them): white or black, with a soft shade behind.</summary>
        public static byte[] DrawWords(string words, bool black)
        {
            Brush ink = black ? new SolidColorBrush(Color.FromRgb(20, 20, 20)) : Brushes.White;
            // A soft shade behind the words keeps them readable on light and dark parts of a photo alike.
            Brush shade = new SolidColorBrush(black ? Color.FromArgb(110, 255, 255, 255) : Color.FromArgb(120, 0, 0, 0));
            Typeface face = new Typeface(new FontFamily("Segoe UI, Nirmala UI, Leelawadee UI, Segoe UI Symbol"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
            FormattedText Words(Brush b) => new FormattedText(words, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, face, 200, b, 1.0);
            FormattedText front = Words(ink), back = Words(shade);
            double w = Math.Max(1, front.WidthIncludingTrailingWhitespace) + 30, h = front.Height + 30;
            DrawingVisual visual = new DrawingVisual();
            using (DrawingContext dc = visual.RenderOpen())
            {
                dc.DrawText(back, new Point(18, 18));
                dc.DrawText(front, new Point(10, 10));
            }
            RenderTargetBitmap bitmap = new RenderTargetBitmap((int)Math.Ceiling(w), (int)Math.Ceiling(h), 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(visual);
            PngBitmapEncoder encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using (MemoryStream ms = new MemoryStream())
            {
                encoder.Save(ms);
                return ms.ToArray();
            }
        }

        /// <summary>The choices as a job for the engine.</summary>
        private WatermarkJob BuildJob() => new WatermarkJob
        {
            Mark = Mark(),
            Place = Watermark.Places.TryGetValue(_place.Value ?? string.Empty, out MarkPlace p) ? p : MarkPlace.BottomRight,
            Across = _across.IsChecked == true,
            SizePercent = (int)_size.Value,
            Strength = (int)_strength.Value,
            MaxSide = int.TryParse(_resize.Value, out int side) ? side : 0,
            Format = _format.Value ?? "keep",
            Quality = 90,
            StripMetadata = _strip.IsChecked == true
        };

        /// <summary>Makes the preview again in a moment.</summary>
        private void Schedule()
        {
            if (_debounce == null) return;
            _debounce.Stop();
            _debounce.Start();
        }

        /// <summary>A new photo list: the preview follows the first photo.</summary>
        protected override void OnFilesChanged() => Schedule();

        /// <summary>The preview being made now (for checks).</summary>
        public Task PreviewTask { get; private set; } = Task.CompletedTask;

        /// <summary>Shows the first photo with the watermark.</summary>
        private Task RefreshPreview() => PreviewTask = MakePreview();

        /// <summary>Makes the preview in the background.</summary>
        private async Task MakePreview()
        {
            int count = ++_previewCount;
            if (Files.Count == 0)
            {
                _preview.Source = null;
                _previewNote.Text = Lang.T("Add photos to see how the first one will look.");
                return;
            }
            WatermarkJob job = BuildJob();
            if (job.Mark == null)
            {
                _preview.Source = null;
                _previewNote.Text = _kind.Value == "picture" ? Lang.T("Choose a picture for the watermark.") : Lang.T("Type the words for the watermark.");
                return;
            }
            string first = Files[0];
            try
            {
                byte[] png = await Task.Run(() => Watermark.Preview(first, job, 520));
                if (count != _previewCount) return;
                BitmapImage img = new BitmapImage();
                img.BeginInit();
                img.CacheOption = BitmapCacheOption.OnLoad;
                img.StreamSource = new MemoryStream(png);
                img.EndInit();
                img.Freeze();
                _preview.Source = img;
                _previewNote.Text = Files.Count == 1 ? Lang.T("How the photo will look.") : Lang.T("How the first photo will look; the others get the same.");
            }
            catch (Exception ex)
            {
                if (count != _previewCount) return;
                _preview.Source = null;
                _previewNote.Text = FileHelpers.Friendly(ex);
            }
        }

        /// <summary>True when the preview shows a picture (for checks).</summary>
        public bool HasPreview => _preview.Source != null;

        /// <summary>Checks there's something to put on the photos.</summary>
        protected override string Validate()
        {
            if (_kind.Value == "picture" && _picture == null) return Lang.T("Choose a picture for the watermark first.");
            if (_kind.Value != "picture" && _text.Text.Trim().Length == 0) return Lang.T("Type the words for the watermark first.");
            return null;
        }

        /// <summary>The choices as kept for next time.</summary>
        private Dictionary<string, string> Choices() => new Dictionary<string, string>
        {
            { "kind", _kind.Value }, { "text", _text.Text }, { "colour", _colour.Value }, { "picture", _picturePath ?? "" },
            { "place", _place.Value }, { "across", _across.IsChecked == true ? "1" : "0" },
            { "size", ((int)_size.Value).ToString() }, { "strength", ((int)_strength.Value).ToString() },
            { "resize", _resize.Value }, { "format", _format.Value }, { "strip", _strip.IsChecked == true ? "1" : "0" }
        };

        /// <summary>Uses the choices of last time.</summary>
        public override void ApplyPreset(Dictionary<string, string> s)
        {
            if (s == null) return;
            _kind.Value = Get(s, "kind", _kind.Value);
            if (s.TryGetValue("text", out string text) && text != null) _text.Text = text;
            _colour.Value = Get(s, "colour", _colour.Value);
            string picture = Get(s, "picture", "");
            if (picture.Length > 0 && File.Exists(picture)) LoadPicture(picture, false);
            _place.Value = Get(s, "place", _place.Value);
            _across.IsChecked = Get(s, "across", "0") == "1";
            if (double.TryParse(Get(s, "size", ""), NumberStyles.Number, CultureInfo.InvariantCulture, out double size)) _size.Value = size;
            if (double.TryParse(Get(s, "strength", ""), NumberStyles.Number, CultureInfo.InvariantCulture, out double strength)) _strength.Value = strength;
            _resize.Value = Get(s, "resize", _resize.Value);
            _format.Value = Get(s, "format", _format.Value);
            _strip.IsChecked = Get(s, "strip", "1") == "1";
            UpdatePanels();
            Schedule();
        }

        /// <summary>Puts the watermark on each photo and saves new files.</summary>
        protected override async Task<ToolResult> RunAsync(IProgress<string> progress)
        {
            WatermarkJob job = BuildJob();
            List<string> files = new List<string>(Files);
            ToolResult result = new ToolResult();
            int failed = 0;
            string firstError = null;
            await Task.Run(() =>
            {
                for (int i = 0; i < files.Count; i++)
                {
                    progress.Report(Lang.T("Saving {0} of {1}…", i + 1, files.Count));
                    try
                    {
                        result.Outputs.Add(Watermark.Process(files[i], job));
                    }
                    catch (Exception ex)
                    {
                        if (FileHelpers.IsPermissionProblem(ex)) throw;
                        failed++;
                        if (firstError == null) firstError = FileHelpers.Friendly(ex);
                    }
                }
            });
            if (result.Outputs.Count == 0) throw new InvalidOperationException(firstError ?? "Nothing was saved.");
            result.Message = failed == 0
                ? Lang.T("Saved {0}.", Count(result.Outputs.Count, "image"))
                : Lang.T("Saved {0}, {1} failed: {2}", result.Outputs.Count, failed, firstError);
            result.Summary = Lang.T("You put a watermark on {0}.", Count(result.Outputs.Count, "image"));
            result.Settings = Choices();
            SettingsStore.Current.Watermark = new Dictionary<string, string>(result.Settings); // kept for next time (saved with the history)
            return result;
        }
    }
}
