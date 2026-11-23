// The duck on the desktop (when it's switched on): drop files on it, click it for the tools, and its bubble offers to
// do the last thing again.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Kuduck.Controls;
using Kuduck.Services;

namespace Kuduck.Views
{
    /// <summary>The little duck that sits on the desktop. Click = open KUDUCK, drag = move, drop files = open the right tool.</summary>
    public partial class DuckWindow : Window
    {
        /// <summary>The tools window the duck opens.</summary>
        private readonly WidgetWindow _widget;
        /// <summary>Hides the bubble a moment after the mouse leaves.</summary>
        private readonly DispatcherTimer _hideBubble = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) };
        /// <summary>Where the mouse was pressed (to tell a click from a drag).</summary>
        private Point _pressPoint;
        /// <summary>True while the mouse is down on the duck.</summary>
        private bool _pressed;
        /// <summary>True once the duck was moved during this press.</summary>
        private bool _dragged;

        /// <summary>The duck, at its size and place.</summary>
        public DuckWindow(WidgetWindow widget)
        {
            InitializeComponent();
            _widget = widget;
            DismissButton.Content = Ui.Icon("IcoClose", "MutedBrush", 12, 2.5);
            _hideBubble.Tick += (s, e) => { _hideBubble.Stop(); Bubble.Visibility = Visibility.Collapsed; };

            DragEnter += (s, e) => { if (e.Data.GetDataPresent(DataFormats.FileDrop)) Bounce(); };
            Drop += OnDrop;
            ContextMenu = BuildMenu();

            History.Changed += (s, e) => Dispatcher.BeginInvoke(new Action(() => ShowBubbleFor(TimeSpan.FromSeconds(8))));
            ApplySize();
            Loaded += (s, e) =>
            {
                PlaceOnScreen();
                if (SettingsStore.Current.LastAction != null && !SettingsStore.Current.SuggestionDismissed)
                    ShowBubbleFor(TimeSpan.FromSeconds(8));
            };
            LocationChanged += (s, e) =>
            {
                SettingsStore.Current.DuckLeft = Left;
                SettingsStore.Current.DuckTop = Top;
            };
        }

        /// <summary>
        /// Makes the duck the size chosen in Settings. The window grows or shrinks with it, upwards, so the duck's
        /// feet stay where they are.
        /// </summary>
        public void ApplySize()
        {
            double k = DuckSizes.Nearest(SettingsStore.Current.DuckSize);
            double oldHeight = Height;
            DuckArea.Width = 104 * k;
            DuckArea.Height = 92 * k;
            Shadow.Width = 80 * k;
            Shadow.Height = 8 * k;
            Width = Math.Max(300, 104 * k + 24);
            Height = 158 + 92 * k;
            if (IsLoaded && !double.IsNaN(Top)) Top -= Height - oldHeight;
        }

        /// <summary>
        /// Puts the duck where it was, or at the bottom right; and back on a screen if it's off them.
        /// </summary>
        private void PlaceOnScreen()
        {
            Rect work = SystemParameters.WorkArea;
            double left = SettingsStore.Current.DuckLeft;
            double top = SettingsStore.Current.DuckTop;
            bool valid = !double.IsNaN(left) && !double.IsNaN(top)
                         && left > SystemParameters.VirtualScreenLeft - Width / 2
                         && left < SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth - Width / 2
                         && top > SystemParameters.VirtualScreenTop - Height / 2
                         && top < SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight - Height / 2;
            if (!valid)
            {
                // Default: bottom-right corner, above the taskbar.
                left = work.Right - Width - 24;
                top = work.Bottom - Height - 12;
            }
            Left = left;
            Top = top;
        }

        /// <summary>The duck's own area on screen (used to place the widget next to it).</summary>
        public Rect DuckBounds
        {
            get
            {
                Point topLeft = DuckArea.TranslatePoint(new Point(0, 0), this);
                return new Rect(Left + topLeft.X, Top + topLeft.Y, DuckArea.ActualWidth, DuckArea.ActualHeight);
            }
        }

        // ------------------------------------------------------------------ bubble

        /// <summary>True while the bubble offers a newer version.</summary>
        private bool _updateMode;
        /// <summary>True when the newer version was put off till later.</summary>
        private bool _updateLater;

        /// <summary>Called when a new version is found: the duck offers the update.</summary>
        public void ShowUpdate()
        {
            _updateLater = false;
            ShowBubbleFor(TimeSpan.FromSeconds(15));
        }

        /// <summary>The bubble's words: a newer version, or the last thing done.</summary>
        private void UpdateBubbleText()
        {
            UpdateInfo update = UpdateService.Available;
            _updateMode = update != null && !_updateLater;
            if (_updateMode)
            {
                BubbleLabel.Text = "UPDATE";
                BubbleText.Text = Lang.T("KUDUCK {0} is ready. It takes a few seconds and keeps your settings.", update.Version);
                RepeatButton.Content = "Update";
                RepeatButton.Visibility = Visibility.Visible;
                AllToolsButton.Content = "Later";
                return;
            }
            RepeatButton.Content = "Repeat";
            AllToolsButton.Content = "All tools";
            LastAction last = SettingsStore.Current.LastAction;
            if (last != null && ToolRegistry.Find(last.Tool) != null)
            {
                BubbleLabel.Text = "LAST TIME";
                BubbleText.Text = (last.Summary ?? "You used KUDUCK.") + " Do it again?";
                RepeatButton.Visibility = Visibility.Visible;
            }
            else
            {
                BubbleLabel.Text = "KUDUCK";
                BubbleText.Text = "Hi! Click me for image and PDF tools, or drop files on me.";
                RepeatButton.Visibility = Visibility.Collapsed;
            }
        }

        /// <summary>Shows the bubble.</summary>
        private void ShowBubble()
        {
            if (_widget.IsVisible) return;
            UpdateBubbleText();
            Bubble.Visibility = Visibility.Visible;
            _hideBubble.Stop();
        }

        /// <summary>Shows the bubble for a while.</summary>
        private void ShowBubbleFor(TimeSpan time)
        {
            ShowBubble();
            _hideBubble.Interval = time;
            _hideBubble.Start();
        }

        /// <summary>The mouse over the duck: shows the bubble.</summary>
        private void Duck_MouseEnter(object sender, MouseEventArgs e)
        {
            bool updatePending = UpdateService.Available != null && !_updateLater;
            if (updatePending || !SettingsStore.Current.SuggestionDismissed || SettingsStore.Current.LastAction == null) ShowBubble();
        }

        /// <summary>The mouse over the bubble: keeps it showing.</summary>
        private void Bubble_MouseEnter(object sender, MouseEventArgs e) => _hideBubble.Stop();

        /// <summary>The mouse gone: hides the bubble soon.</summary>
        private void Root_MouseLeave(object sender, MouseEventArgs e)
        {
            if (Bubble.Visibility == Visibility.Visible)
            {
                _hideBubble.Interval = TimeSpan.FromSeconds(1.5);
                _hideBubble.Start();
            }
        }

        /// <summary>Closes the bubble (the newer version: later).</summary>
        private void Dismiss_Click(object sender, RoutedEventArgs e)
        {
            if (_updateMode)
            {
                _updateLater = true;
            }
            else
            {
                SettingsStore.Current.SuggestionDismissed = true;
                SettingsStore.Save();
            }
            Bubble.Visibility = Visibility.Collapsed;
        }

        /// <summary>Does the last thing again (or installs the newer version).</summary>
        private async void Repeat_Click(object sender, RoutedEventArgs e)
        {
            if (_updateMode)
            {
                _hideBubble.Stop();
                AllToolsButton.Visibility = Visibility.Collapsed;
                await HomePage.RunUpdate(RepeatButton, BubbleText);
                AllToolsButton.Visibility = Visibility.Visible;
                return;
            }
            LastAction last = SettingsStore.Current.LastAction;
            Bubble.Visibility = Visibility.Collapsed;
            if (last == null) { OpenWidget(); return; }
            _widget.OpenTool(last.Tool, null, last.Settings);
            _widget.ShowNear(DuckBounds);
        }

        /// <summary>Opens the tools window.</summary>
        private void AllTools_Click(object sender, RoutedEventArgs e)
        {
            Bubble.Visibility = Visibility.Collapsed;
            if (_updateMode)
            {
                // "Later": stop offering the update until the next check or restart.
                _updateLater = true;
                return;
            }
            _widget.ShowHome();
            _widget.ShowNear(DuckBounds);
        }

        // ------------------------------------------------------------------ click vs drag

        /// <summary>Pressing the duck: may become a click or a drag.</summary>
        private void Duck_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            _pressed = true;
            _dragged = false;
            _pressPoint = e.GetPosition(this);
            DuckArea.CaptureMouse();
        }

        /// <summary>Moving with the button down: drags the duck, and keeps where it is.</summary>
        private void Duck_MouseMove(object sender, MouseEventArgs e)
        {
            if (!_pressed || e.LeftButton != MouseButtonState.Pressed) return;
            Vector moved = e.GetPosition(this) - _pressPoint;
            if (Math.Abs(moved.X) > 4 || Math.Abs(moved.Y) > 4)
            {
                _dragged = true;
                _pressed = false;
                DuckArea.ReleaseMouseCapture();
                Bubble.Visibility = Visibility.Collapsed;
                try { DragMove(); } catch (InvalidOperationException) { }
                SettingsStore.Save();
            }
        }

        /// <summary>Let go: a click (not a drag) opens or hides the tools.</summary>
        private void Duck_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            DuckArea.ReleaseMouseCapture();
            if (_pressed && !_dragged) ToggleWidget();
            _pressed = false;
        }

        /// <summary>Opens the tools window, or hides it when it's open.</summary>
        private void ToggleWidget()
        {
            if (_widget.IsVisible) { _widget.Hide(); return; }
            OpenWidget();
        }

        /// <summary>Opens the tools window beside the duck.</summary>
        public void OpenWidget()
        {
            Bubble.Visibility = Visibility.Collapsed;
            _widget.ShowNear(DuckBounds);
        }

        // ------------------------------------------------------------------ drop files on the duck

        /// <summary>Files dropped on the duck open the tools that take them.</summary>
        private void OnDrop(object sender, DragEventArgs e)
        {
            if (!(e.Data.GetData(DataFormats.FileDrop) is string[] paths)) return;
            List<string> files = FileHelpers.ExpandDropped(paths).ToList();
            string tool = ToolRegistry.RouteFor(files);
            if (tool == null) return;
            Bubble.Visibility = Visibility.Collapsed;
            _widget.OpenTool(tool, files, null);
            _widget.ShowNear(DuckBounds);
        }

        /// <summary>A little bounce, when files are dropped.</summary>
        private void Bounce()
        {
            DoubleAnimation up = new DoubleAnimation(1, 1.12, TimeSpan.FromMilliseconds(140)) { AutoReverse = true };
            DuckScale.BeginAnimation(System.Windows.Media.ScaleTransform.ScaleYProperty, up);
            DuckScale.BeginAnimation(System.Windows.Media.ScaleTransform.ScaleXProperty, new DoubleAnimation(1, 1.06, TimeSpan.FromMilliseconds(140)) { AutoReverse = true });
        }

        // ------------------------------------------------------------------ right-click menu

        /// <summary>The duck's right-click menu.</summary>
        private ContextMenu BuildMenu()
        {
            ContextMenu menu = new ContextMenu();
            menu.Items.Add(Item("Open KUDUCK", () => OpenWidget()));
            menu.Items.Add(Item("Settings", () => { _widget.ShowSettings(); _widget.ShowNear(DuckBounds); }));
            menu.Items.Add(Item("Hide the duck (KUDUCK stays by the clock)", () => { App.Current.SetDuckShown(false); App.Current.ShowTrayHint(); }));
            menu.Items.Add(new Separator());
            menu.Items.Add(Item("Quit KUDUCK", () => App.Current.Quit()));
            return menu;
        }

        /// <summary>A menu item that does `action`.</summary>
        private static MenuItem Item(string header, Action action)
        {
            MenuItem item = new MenuItem { Header = header };
            item.Click += (s, e) => action();
            return item;
        }

        /// <summary>Closing the duck only hides it, unless KUDUCK is quitting.</summary>
        protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
        {
            if (!App.IsQuitting)
            {
                e.Cancel = true;
                Hide();
            }
            base.OnClosing(e);
        }
    }
}
