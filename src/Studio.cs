using System;
using System.Globalization;
using System.ComponentModel;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Threading;
using Forms = System.Windows.Forms;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace Ember
{
    sealed class PreviewHandle : SafeHandleZeroOrMinusOneIsInvalid
    {
        public PreviewHandle(Pointer[] p) : base(true) { SetHandle(p.Length == 1 ? Native.Create(p[0]) : Native.Animated(p)); }
        protected override bool ReleaseHandle() { return Native.DestroyCursor(handle); }
    }
    partial class Studio
    {
        Role role;
        int frame;
        Pointer[] frames;
        readonly DispatcherTimer spin = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
        void SelectRole(Role value)
        {
            role = value;
            for (int i = 0; i < 4; i++) Choose(Find<Button>("Role" + i), i == (int)value);
            Refresh();
        }
        Pointer[] Make(Role value)
        {
            var result = new Pointer[(int)value < 2 ? 1 : Pointer.Frames];
            for (int i = 0; i < result.Length; i++) result[i] = new Pointer(glow, (int)strength.Value, (int)spread.Value, (int)arrow.Value, value, i);
            return result;
        }
        bool ClosePrevious()
        {
            foreach (string suffix in new[] { "26", "27" })
            {
                Mutex check;
                if (!Mutex.TryOpenExisting(@"Local\EmberPointer.App.749703" + suffix, out check)) continue;
                check.Dispose();
                MessageBox.Show(window, "Exit the earlier version of Ember before applying changes.", "Ember 4");
                return false;
            }
            return true;
        }
        void ApplyAll()
        {
            if (!ClosePrevious()) return;
            ApplySet();
        }
        void ApplySet()
        {
            Refresh();
            var pack = new Pointer[4][];
            for (int i = 0; i < 4; i++) pack[i] = i == (int)role ? frames : Make((Role)i);
            Native.Apply(pack); active = true; State(); Save(); TrayState();
        }
        Window window;
        Border stage;
        Image sample;
        Button apply, revert;
        TextBlock hint, status;
        TextBox glowBox, bgBox;
        Slider strength, spread, arrow;
        Color glow = Pointer.Orange, bg = Pointer.Background;
        Pointer current;
        Cursor preview;
        bool active, busy;
        DispatcherTimer timer = new DispatcherTimer();
        string config = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EmberPointer", "colors.txt");
        T Find<T>(string key) where T : class { return window.FindName(key) as T; }
        static SolidColorBrush Brush(Color c) { return new SolidColorBrush(c); }
        static string Hex(Color c) { return "#" + c.R.ToString("X2") + c.G.ToString("X2") + c.B.ToString("X2"); }
        static Color Parse(string s)
        {
            s = s.Trim().TrimStart('#'); if (s.Length != 6) throw new FormatException();
            uint n = uint.Parse(s, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture);
            return Color.FromRgb((byte)(n >> 16), (byte)(n >> 8), (byte)n);
        }
        Studio(bool testing)
        {
            var assembly = Assembly.GetExecutingAssembly();
            using (var stream = assembly.GetManifestResourceStream("Studio.xaml")) window = (Window)XamlReader.Load(stream);
            window.Icon = Imaging.CreateBitmapSourceFromHIcon(System.Drawing.Icon.ExtractAssociatedIcon(assembly.Location).Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            stage = Find<Border>("Stage"); sample = Find<Image>("Sample"); hint = Find<TextBlock>("Hint");
            glowBox = Find<TextBox>("GlowHex"); bgBox = Find<TextBox>("BgHex");
            apply = Find<Button>("Apply"); revert = Find<Button>("Revert"); status = Find<TextBlock>("Status");
            strength = Find<Slider>("Strength"); spread = Find<Slider>("Spread"); arrow = Find<Slider>("Arrow");
            timer.Interval = TimeSpan.FromMilliseconds(28); timer.Tick += delegate { Try(Refresh); };
            spin.Tick += delegate
            {
                if (keys || startupPage || !Visible || frames == null) return;
                frame = (frame + 1) % frames.Length; sample.Source = frames[frame].Image;
            };
            for (int i = 0; i < 4; i++) { int idx = i; Find<Button>("Role" + i).Click += delegate { Try(delegate { SelectRole((Role)idx); }); }; }
            SetupLights(testing);
            foreach (var slider in new[] { strength, spread, arrow }) slider.ValueChanged += delegate { Queue(); };
            foreach (string item in new[] { "#FF5400", "#FFB523", "#33DA9D", "#31BFFF", "#8874FF", "#FE64AE", "#FFFFFF" })
            {
                Color c = Parse(item);
                var b = new Button
                {
                    Background = Brush(c),
                    Width = 26,
                    Height = 26,
                    MinHeight = 26,
                    Margin = new Thickness(0, 0, 9, 0),
                    Padding = new Thickness(0),
                    ToolTip = item,
                    Cursor = Cursors.Hand
                };
                b.Click += delegate { glow = c; UpdateColors(); };
                Find<StackPanel>("Palette").Children.Add(b);
            }
            BindBox(glowBox, true); BindBox(bgBox, false);
            Find<Button>("PickGlow").Click += delegate { Pick(true); };
            Find<Button>("PickBg").Click += delegate { Pick(false); };
            Find<Button>("Reset").Click += delegate { Set(Pointer.Orange, Pointer.Background, 39, 100, 34); };
            Find<Button>("Export").Click += delegate { Try(Export); };
            apply.Click += delegate { Try(ApplyAll); };
            revert.Click += delegate { Try(Restore); };
            stage.MouseEnter += delegate { sample.Visibility = hint.Visibility = Visibility.Hidden; };
            stage.MouseLeave += delegate { sample.Visibility = hint.Visibility = Visibility.Visible; };
            window.Closing += delegate (object sender, CancelEventArgs e)
            {
                if (!testing && !quitting) { e.Cancel = true; HidePanel(); return; }
                SaveLights(); retry.Stop(); pulse.Stop();
                try { lighting.Stop(); } catch { }
                if (active) try { Restore(); } catch { }
                DisposeTray();
            };
            window.SourceInitialized += delegate { Refresh(); };
            window.Closed += delegate { pulse.Stop(); spin.Stop(); timer.Stop(); if (preview != null) preview.Dispose(); };
            State();
            if (!testing && File.Exists(config))
            {
                try
                {
                    string[] s = File.ReadAllLines(config);
                    Set(Parse(s[0]), Parse(s[1]), int.Parse(s[2]), int.Parse(s[3]), int.Parse(s[4]));
                }
                catch { Set(Pointer.Orange, Pointer.Background, 39, 100, 34); }
            }
            else UpdateColors();
            SelectRole(Role.Arrow);
            SetupStartup();
        }
        void Set(Color c, Color b, int power, int radius, int size)
        {
            glow = c; bg = b; strength.Value = power; spread.Value = radius; arrow.Value = size; UpdateColors();
        }
        void BindBox(TextBox field, bool isGlow)
        {
            field.GotKeyboardFocus += delegate { field.SelectAll(); };
            field.TextChanged += delegate
            {
                if (busy) return;
                try
                {
                    Color value = Parse(field.Text);
                    if (isGlow) glow = value; else bg = value;
                    field.Foreground = Brush(Colors.White);
                    Paint(); Queue();
                }
                catch (FormatException) { field.Foreground = Brush(Colors.Salmon); }
            };
            field.LostKeyboardFocus += delegate { UpdateColors(); };
            field.KeyDown += delegate (object sender, KeyEventArgs e) { if (e.Key == Key.Enter) { UpdateColors(); field.SelectAll(); e.Handled = true; } };
        }
        void UpdateColors()
        {
            busy = true; glowBox.Text = Hex(glow); bgBox.Text = Hex(bg);
            glowBox.Foreground = bgBox.Foreground = Brush(Colors.White); busy = false; Paint(); Queue();
        }
        void Paint()
        {
            Find<Button>("PickGlow").Background = Brush(glow);
            Find<Button>("PickBg").Background = stage.Background = Brush(bg);
            hint.Foreground = Brush((.3 * bg.R + .59 * bg.G + .11 * bg.B) > 150 ? Color.FromArgb(185, 0, 0, 0) : Color.FromArgb(169, 255, 255, 255));
        }
        sealed class Owner : Forms.IWin32Window { public IntPtr Handle { get; set; } }
        void Pick(bool isGlow)
        {
            var c = isGlow ? glow : bg;
            using (var picker = new Forms.ColorDialog { FullOpen = true, AnyColor = true, Color = System.Drawing.Color.FromArgb(c.R, c.G, c.B) })
            {
                if (picker.ShowDialog(new Owner { Handle = new WindowInteropHelper(window).Handle }) != Forms.DialogResult.OK) return;
                var chosen = Color.FromRgb(picker.Color.R, picker.Color.G, picker.Color.B);
                if (isGlow) glow = chosen; else bg = chosen; UpdateColors();
            }
        }
        void Queue()
        {
            Find<TextBlock>("StrengthValue").Text = strength.Value + "%";
            Find<TextBlock>("SpreadValue").Text = Math.Round(spread.Value * 1.2) + " px";
            Find<TextBlock>("SizeValue").Text = arrow.Value + " px";
            if ((int)role >= 2) timer.Stop();
            timer.Interval = TimeSpan.FromMilliseconds((int)role < 2 ? 28 : 150);
            timer.Start();
        }
        void Refresh()
        {
            timer.Stop();
            spin.Stop(); frame = 0; frames = Make(role); current = frames[0];
            if (!keys && !startupPage && Visible && frames.Length > 1) spin.Start();
            sample.Source = current.Image;
            var source = PresentationSource.FromVisual(window);
            double dpi = source == null ? 1 : source.CompositionTarget.TransformToDevice.M11;
            sample.Stretch = Stretch.Fill;
            sample.Width = sample.Height = current.N / dpi;
            var old = preview;
            preview = CursorInteropHelper.Create(new PreviewHandle(frames));
            stage.Cursor = preview; if (old != null) old.Dispose();
        }
        void Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(config));
                File.WriteAllLines(config, new[] { Hex(glow), Hex(bg), strength.Value.ToString(), spread.Value.ToString(), arrow.Value.ToString() });
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
        void State()
        {
            revert.Visibility = active ? Visibility.Visible : Visibility.Collapsed;
            apply.Content = active ? "Update desktop" : "Use on desktop";
            status.Text = active ? "Active in the tray. Exit Ember to restore Windows cursors." : "Applies all four cursors until you exit Ember.";
        }
        void Restore() { if (active) Native.Restore(); active = false; State(); TrayState(); }
        void Export()
        {
            Refresh();
            var dlg = new SaveFileDialog
            {
                Title = "Export " + role,
                AddExtension = true,
                FileName = "Ember-" + role + "-" + Hex(glow).Substring(1),
                Filter = (frames.Length > 1 ? "Animated cursor (*.ani)|*.ani" : "Windows cursor (*.cur)|*.cur") + "|Transparent PNG (*.png)|*.png|PNG with preview background (*.png)|*.png",
                OverwritePrompt = true
            };
            if (dlg.ShowDialog(window) != true) return;
            if (dlg.FilterIndex == 1) File.WriteAllBytes(dlg.FileName, frames.Length > 1 ? Native.Ani(frames) : current.Cur());
            else current.Png(dlg.FileName, dlg.FilterIndex == 3 ? (Color?)bg : null);
            status.Text = "Saved " + Path.GetFileName(dlg.FileName) + (active ? "  •  Desktop active" : "");
        }
        void Try(Action action) { try { action(); } catch (Exception ex) { Error(ex); } }
        void Error(Exception ex) { MessageBox.Show(window, ex.Message, "Ember", MessageBoxButton.OK, MessageBoxImage.Warning); }
        [STAThread]
        static int Main(string[] args)
        {
            bool login = args.Length == 1 && args[0] == StartupLink.Argument;
            using (var mutex = new Mutex(false, "Local\\EmberPointer.App.74970328"))
            {
                {
                    try
                    {
                        if (!mutex.WaitOne(0))
                        {
                            if (!login) try { using (var wake = EventWaitHandle.OpenExisting(WakeName)) wake.Set(); }
                                catch (WaitHandleCannotBeOpenedException) { MessageBox.Show("Ember is starting. Check your system tray.", "Ember"); }
                            return 0;
                        }
                    }
                    catch (AbandonedMutexException) { }
                }
                Studio studio = null;
                try
                {
                    var app = new Application();
                    studio = new Studio(false);
                    if (login) { app.MainWindow = studio.window; studio.Login(); app.Run(); }
                    else app.Run(studio.window);
                    return 0;
                }
                catch (Exception e)
                {
                    if (!login) MessageBox.Show(e.Message, "Ember");
                    return 1;
                }
                finally { if (studio != null) { studio.DisposeTray(); if (studio.active) try { studio.Restore(); } catch { } try { studio.lighting.Dispose(); } catch { } } }
            }
        }
    }
}
