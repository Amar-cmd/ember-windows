using System;
using System.IO;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using System.Runtime.InteropServices;
using System.Windows.Shapes;
using System.Diagnostics;
using Forms = System.Windows.Forms;
using Path = System.IO.Path;

namespace Ember
{
    partial class Studio
    {

        readonly DispatcherTimer pulse = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(35) };
        readonly Stopwatch session = new Stopwatch();
        readonly SolidColorBrush keyEdge = new SolidColorBrush(), keyInk = new SolidColorBrush();
        readonly GradientStop pool = new GradientStop(), fringe = new GradientStop { Offset = 1 };
        readonly MotionInput input = new MotionInput();
        readonly Stopwatch ticks = Stopwatch.StartNew(), sweep = new Stopwatch(), editor = new Stopwatch();
        readonly PlaybackMeter audio = new PlaybackMeter();
        readonly Border[] bars = new Border[40];
        readonly Button[] modes = new Button[10], chips = new Button[5];
        readonly Border[] marks = new Border[5];
        readonly TextBlock[] stopLabels = new TextBlock[5];
        readonly Slider[] channel = new Slider[4], knobs = new Slider[3];
        readonly TextBox[] number = new TextBox[4];
        readonly DispatcherTimer persist = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(450) };
        Live live = new Live();
        int mode = 2, selected;
        bool testing, keys, updating, hsv;
        Color? previous;
        double lastTick, lastSend;
        Slider level;
        TextBox hex;
        TextBlock lightStatus;
        string LightConfig { get { return Path.Combine(Path.GetDirectoryName(config), "keyboard-v4.txt"); } }
        static Color Mix(Color from, Color to, double t)
        {
            t = Math.Max(0, Math.Min(1, t));
            return Color.FromRgb((byte)Math.Round(from.R + (to.R - from.R) * t), (byte)Math.Round(from.G + (to.G - from.G) * t), (byte)Math.Round(from.B + (to.B - from.B) * t));
        }
        void Choose(Button button, bool selected)
        {
            button.Background = Brush(Parse(selected ? "493126" : "232327"));
            button.Foreground = Brush(Parse(selected ? "FFA473" : "DBDBE1"));
        }
        void Page(bool lights)
        {
            keys = lights; startupPage = false;
            Choose(Find<Button>("StartupTab"), false);
            Find<Grid>("StartupPage").Visibility = Visibility.Collapsed;
            Find<Grid>("StartupFooter").Visibility = Visibility.Collapsed;
            Choose(Find<Button>("LightsTab"), lights); Choose(Find<Button>("CursorsTab"), !lights);
            Find<StackPanel>("CursorTools").Visibility = lights ? Visibility.Collapsed : Visibility.Visible;
            Find<StackPanel>("ScanBar").Visibility = lights ? Visibility.Visible : Visibility.Collapsed;
            foreach (var part in new[] { "Page", "Footer" })
            {
                Find<Grid>("Light" + part).Visibility = lights ? Visibility.Visible : Visibility.Collapsed;
                Find<Grid>("Cursor" + part).Visibility = lights ? Visibility.Collapsed : Visibility.Visible;
            }
            Listen();
            if (keys || !Visible) spin.Stop(); else if (frames != null && frames.Length > 1) spin.Start();
            if (keys) TickLights();
        }
        void Board()
        {
            var canvas = Find<Canvas>("Board");
            var halo = new RadialGradientBrush(); halo.GradientStops.Add(pool); halo.GradientStops.Add(fringe);
            Find<Rectangle>("AuraLight").Fill = halo;
            string[] rows ={
            "esc F1 F2 F3 F4 F5 F6 F7 F8 F9 F10 F11 F12 del | home end ins",
            "~ 1 2 3 4 5 6 7 8 9 0 - = back:2 | num / × −",
            "tab:1.5 Q W E R T Y U I O P [ ] \\:1.5 | 7 8 9 +",
            "caps:1.8 A S D F G H J K L ; ' enter:2.2 | 4 5 6 _",
            "shift:2.3 Z X C V B N M , . ? shift:1.7 ↑ | 1 2 3 ↵",
            "ctrl:1.3 fn ❖ alt _:5.4 alt ctrl ← ↓ → | 0:2 . _"};
            for (int row = 0; row < rows.Length; row++)
            {
                double x = 2;
                foreach (string spec in rows[row].Split(' '))
                {
                    if (spec == "|") { x = 449; continue; }
                    var split = spec.Split(':'); string name = split[0];
                    double u = split.Length == 1 ? 1 : double.Parse(split[1], CultureInfo.InvariantCulture);
                    double unit = x >= 449 ? 27.5 : (row == 0 ? 31.3 : 29.3);
                    if (name != "_" || u > 1)
                    {
                        var key = new Border
                        {
                            Width = unit * u - 4,
                            Height = row == 0 ? 17 : 24,
                            CornerRadius = new CornerRadius(4),
                            Background = Brush(Parse("151518")),
                            BorderBrush = keyEdge,
                            BorderThickness = new Thickness(1.25)
                        };
                        if (name == "+" || name == "↵") key.Height += 29;
                        key.Child = new TextBlock
                        {
                            Text = name == "_" ? "━━━━" : name,
                            Foreground = keyInk,
                            FontFamily = new FontFamily("Segoe UI"),
                            FontSize = row == 0 ? 9 : 10.5,
                            FontWeight = FontWeights.SemiBold,
                            HorizontalAlignment = HorizontalAlignment.Center,
                            VerticalAlignment = VerticalAlignment.Center
                        };
                        Canvas.SetTop(key, row == 0 ? 3 : 26 + (row - 1) * 29); Canvas.SetLeft(key, x); canvas.Children.Add(key);
                    }
                    x += unit * u;
                }
            }
        }

        void Listen()
        {
            bool on = (keys && Visible) || lighting.Active;
            input.Enable(!testing && on && (mode == 2 || mode == 3 || mode == 4 || mode == 6));
            input.EnableTyping(!testing && on && mode == 8);
            if (!on || mode != 9) audio.Dispose();
            pulse.Interval = TimeSpan.FromMilliseconds(mode == 9 ? 16 : 35);
            if (on && !testing) pulse.Start(); else pulse.Stop();
        }
        void LoadLights()
        {
            if (testing) return;
            string old = Path.Combine(Path.GetDirectoryName(config), "keyboard-v2.txt");
            try
            {
                var prior = Path.Combine(Path.GetDirectoryName(config), "keyboard-v3.txt");
                string settings = File.Exists(LightConfig) ? LightConfig : prior;
                if (File.Exists(settings))
                {
                    var lines = File.ReadAllLines(settings);
                    mode = Math.Max(0, Math.Min(effects.Length - 1, int.Parse(lines[0]))); hsv = lines[1] == "HSV";
                    for (int i = 0; i < effects.Length && i + 2 < lines.Length; i++)
                    {
                        Effect f = effects[i]; var a = lines[i + 2].Split(' '); int n = 0;
                        f.Level = Math.Max(0, Math.Min(100, int.Parse(a[n++]))); f.Blend = Math.Max(0, Math.Min(2, int.Parse(a[n++])));
                        foreach (var knob in f.Settings) knob.Value = Math.Max(knob.Min, Math.Min(knob.Max, int.Parse(a[n++])));
                        for (int j = 0; j < f.Paint.Length; j++) { f.Paint[j] = Parse(a[n++]); f.Power[j] = Math.Max(0, Math.Min(100, int.Parse(a[n++]))); }
                    }
                }
                else if (File.Exists(old))
                {
                    var lines = File.ReadAllLines(old); effects[1].Settings[0].Value = Math.Max(1, Math.Min(180, int.Parse(lines[1])));
                    for (int j = 0; j < 3; j++)
                    {
                        var f = effects[j]; f.Level = Math.Max(0, Math.Min(100, int.Parse(lines[2])));
                        for (int i = 0; i < 3; i++) f.Paint[j == 0 ? i : 2 * i] = Parse(lines[3 + j * 3 + i]);
                        if (j > 0) { f.Paint[1] = Mix(f.Paint[0], f.Paint[2], .5); f.Paint[3] = Mix(f.Paint[2], f.Paint[4], .5); }
                    }
                }
            }
            catch (Exception) { mode = 2; }
        }
        void Changed()
        {
            if (updating || testing) return;
            persist.Stop(); persist.Start();
        }
        void SaveLights()
        {
            persist.Stop();
            if (testing) return;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(config));
                string tmp = LightConfig + ".new";
                using (var file = new StreamWriter(tmp))
                {
                    file.WriteLine(mode); file.WriteLine(hsv ? "HSV" : "RGB");
                    foreach (var f in effects)
                    {
                        file.Write(f.Level + " " + f.Blend);
                        foreach (var knob in f.Settings) file.Write(" " + knob.Value);
                        for (int i = 0; i < f.Paint.Length; i++) file.Write(" " + Hex(f.Paint[i]) + " " + f.Power[i]);
                        file.WriteLine();
                    }
                }
                if (File.Exists(LightConfig)) File.Replace(tmp, LightConfig, null); else File.Move(tmp, LightConfig);
            }
            catch (IOException) { lightStatus.Text = "Unable to save lighting settings."; }
            catch (UnauthorizedAccessException) { lightStatus.Text = "Settings folder is read-only."; }
        }
        void SetupLights(bool test)
        {
            testing = test; Board(); SetIcons();
            var segments = Find<System.Windows.Controls.Primitives.UniformGrid>("Segments");
            for (int i = 0; i < bars.Length; i++)
            {
                bars[i] = new Border { Margin = new Thickness(1, 0, 1, 0), CornerRadius = new CornerRadius(2) };
                segments.Children.Add(bars[i]);
            }
            Find<Button>("AdjustColor").Click += delegate
            {
                var panel = Find<StackPanel>("FineTune");
                bool show = panel.Visibility != Visibility.Visible;
                panel.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
                Find<Button>("AdjustColor").Content = show ? "Done" : "Fine tune";
                Find<StackPanel>("ColorSpace").Visibility = panel.Visibility;
            }; level = Find<Slider>("Level"); lightStatus = Find<TextBlock>("LightStatus");
            SetupDevices(); LoadLights(); hex = Find<TextBox>("PaintHex");
            window.SourceInitialized += delegate { input.Attach(window); Listen(); };
            window.StateChanged += delegate { Listen(); };
            window.Closed += delegate { pulse.Stop(); input.Dispose(); audio.Dispose(); };
            Find<Ellipse>("LightDot").Fill = keyEdge;
            persist.Tick += delegate { SaveLights(); };
            for (int i = 0; i < effects.Length; i++)
            {
                int idx = i;
                var b = modes[i] = new Button { Margin = new Thickness(0, 0, 8, 8), Padding = new Thickness(1) };
                string[] names = { "Cursor", "Focus", "Motion", "Compass", "Click", "Screen", "Scroll", "Window", "Key pulse", "Audio sync" };
                Decorate(b, symbols[i], names[i], effects[i].Title + "  ·  " + effects[i].Note, true);
                b.Click += delegate { SelectMode(idx); Changed(); };
                Find<System.Windows.Controls.Primitives.UniformGrid>("Modes").Children.Add(b);
            }
            for (int i = 0; i < 5; i++)
            {
                int idx = i;
                marks[i] = new Border { Height = 25, CornerRadius = new CornerRadius(7), Margin = new Thickness(0, 0, 0, 4) };
                stopLabels[i] = new TextBlock { TextAlignment = TextAlignment.Center, FontSize = 12 };
                var stack = new StackPanel { Width = 68 }; stack.Children.Add(marks[i]); stack.Children.Add(stopLabels[i]);
                var c = chips[i] = new Button { Content = stack, Margin = new Thickness(0, 0, 6, 0), Padding = new Thickness(4, 6, 4, 6) };
                c.Click += delegate { SelectColor(idx); ShowEdited(); };
                Find<System.Windows.Controls.Primitives.UniformGrid>("ColorStops").Children.Add(c);
            }
            for (int i = 0; i < 3; i++)
            {
                int idx = i; knobs[i] = Find<Slider>("Param" + i);
                knobs[i].ValueChanged += delegate
                {
                    if (updating || idx >= Fx.Settings.Length) return;
                    Fx.Settings[idx].Value = (int)Math.Round(knobs[idx].Value); Values(); Changed();
                };
                Find<Button>("Blend" + i).Click += delegate { Fx.Blend = idx; Values(); Changed(); };
            }
            for (int i = 0; i < 4; i++)
            {
                int idx = i; channel[i] = Find<Slider>("Channel" + i); number[i] = Find<TextBox>("Number" + i);
                channel[i].ValueChanged += delegate
                {
                    if (updating) return;
                    if (idx == 3) Fx.Power[selected] = (int)channel[3].Value;
                    else Fx.Paint[selected] = hsv ? Rgb(channel[0].Value, channel[1].Value / 100, channel[2].Value / 100) :
                        Color.FromRgb((byte)channel[0].Value, (byte)channel[1].Value, (byte)channel[2].Value);
                    updating = true;
                    if (!number[idx].IsKeyboardFocused) number[idx].Text = channel[idx].Value.ToString();
                    hex.Text = Hex(Fx.Paint[selected]); hex.Foreground = Brush(Colors.White);
                    updating = false; PaintChips(); ShowEdited(); Changed();
                };
                number[i].ToolTip = i == 3 ? "Intensity from 0 to 100 percent" : "Enter a value or use the slider";
                number[i].GotKeyboardFocus += delegate { number[idx].SelectAll(); };
                number[i].TextChanged += delegate
                {
                    if (updating) return;
                    int val;
                    bool ok = int.TryParse(number[idx].Text, out val) && val >= 0 && val <= channel[idx].Maximum;
                    number[idx].Foreground = Brush(ok ? Colors.White : Colors.Salmon);
                    if (ok) channel[idx].Value = val;
                };
                number[i].LostKeyboardFocus += delegate { number[idx].Text = channel[idx].Value.ToString(); number[idx].Foreground = Brush(Colors.White); };
                number[i].KeyDown += delegate (object sender, System.Windows.Input.KeyEventArgs e) { if (e.Key == System.Windows.Input.Key.Enter) channel[idx].Focus(); };
            }
            hex.TextChanged += delegate
            {
                if (updating) return;
                try
                {
                    Fx.Paint[selected] = Parse(hex.Text); hex.Foreground = Brush(Colors.White); SyncEditor(false); ShowEdited(); Changed();
                }
                catch (FormatException) { hex.Foreground = Brush(Colors.Salmon); }
            };
            hex.GotKeyboardFocus += delegate { hex.SelectAll(); };
            hex.LostKeyboardFocus += delegate { updating = true; hex.Text = Hex(Fx.Paint[selected]); hex.Foreground = Brush(Colors.White); updating = false; };
            hex.KeyDown += delegate (object sender, System.Windows.Input.KeyEventArgs e) { if (e.Key == System.Windows.Input.Key.Enter) channel[0].Focus(); };
            Find<Button>("RGB").Click += delegate { hsv = false; SyncEditor(true); Changed(); };
            Find<Button>("HSV").Click += delegate { hsv = true; SyncEditor(true); Changed(); };
            Find<Button>("MatchGlow").Click += delegate { Fx.Paint[selected] = glow; SyncEditor(true); ShowEdited(); Changed(); };
            Find<Button>("PaintChoice").Click += delegate
            {
                var c = Fx.Paint[selected];
                using (var picker = new Forms.ColorDialog { FullOpen = true, AnyColor = true, Color = System.Drawing.Color.FromArgb(c.R, c.G, c.B) })
                {
                    if (picker.ShowDialog(new Owner { Handle = new System.Windows.Interop.WindowInteropHelper(window).Handle }) == Forms.DialogResult.OK)
                    {
                        Fx.Paint[selected] = Color.FromRgb(picker.Color.R, picker.Color.G, picker.Color.B);
                        SyncEditor(true); ShowEdited(); Changed();
                    }
                }
            };
            level.ValueChanged += delegate { if (!updating) { Fx.Level = (int)level.Value; Values(); Changed(); } };
            Find<Button>("Sweep").Click += delegate
            {
                editor.Reset(); if (sweep.IsRunning) sweep.Reset(); else sweep.Restart();
                Find<Button>("Sweep").Content = sweep.IsRunning ? "Stop test" : "Test palette";
            };
            Find<Button>("DefaultEffect").Click += delegate { effects[mode] = Defaults()[mode]; SelectMode(mode); Changed(); };
            Find<Button>("CursorsTab").Click += delegate { Page(false); };
            Find<Button>("LightsTab").Click += delegate { Page(true); };
            Find<Button>("StartLights").Click += delegate
            {
                try
                {
                    if (!lighting.Active)
                    {
                        if (lighting.Selected == null || !ClosePrevious()) return;
                        lightStatus.Text = "Connecting to " + lighting.Selected.Provider + "…";
                        window.Dispatcher.Invoke(DispatcherPriority.Render, new Action(delegate { }));
                        CancelRetry(); paused = ""; lighting.Start(); RememberDevice();
                    }
                    previous = null; Restart(); Listen(); StateLights(); TickLights(); SaveLights();
                }
                catch (Exception e) { Failure(e); }
            };
            Find<Button>("Release").Click += delegate { Try(delegate { try { CancelRetry(); lighting.Stop(); } finally { paused = ""; previous = null; Restart(); Listen(); StateLights(); } }); };
            pulse.Tick += delegate { TickLights(); };
            SelectMode(mode); Page(false);
        }
        void Restart()
        {
            live = new Live(); input.Reset(); lastTick = ticks.Elapsed.TotalSeconds; session.Restart(); sweep.Reset(); editor.Reset();
            Find<Button>("Sweep").Content = "Test palette";
        }
        void SelectMode(int idx)
        {
            mode = idx; Restart(); previous = null;
            for (int i = 0; i < effects.Length; i++) {
                Choose(modes[i], i == idx);
                if (i != idx) modes[i].Background = Brush(Parse("1A1A20"));
            }
            Find<Border>("Continuous").Visibility = mode == 9 ? Visibility.Collapsed : Visibility.Visible;
            Find<System.Windows.Controls.Primitives.UniformGrid>("Segments").Visibility = mode == 9 ? Visibility.Visible : Visibility.Collapsed;
            Find<TextBlock>("FxTitle").Text = Fx.Title; Find<TextBlock>("FxNote").Text = Fx.Note;
            updating = true; level.Value = Fx.Level;
            for (int i = 0; i < 3; i++)
            {
                Find<StackPanel>("Row" + i).Visibility = i < Fx.Settings.Length ? Visibility.Visible : Visibility.Collapsed;
                if (i >= Fx.Settings.Length) continue;
                var s = Fx.Settings[i]; var slider = knobs[i];
                knobs[i].ToolTip = s.Unit == " u/s" ? "Movement units per second. Lower values respond to smaller movements." : "Use the arrow keys for fine adjustments.";
                Find<TextBlock>("KnobName" + i).Text = s.Title; slider.Minimum = s.Min; slider.Maximum = s.Max;
                slider.SmallChange = slider.TickFrequency = s.Step; slider.Value = s.Value;
            }
            updating = false; Values(); SelectColor(0); Listen(); StateLights();
        }
        void Values()
        {
            for (int i = 0; i < Fx.Settings.Length; i++) Find<TextBlock>("KnobValue" + i).Text = Fx.N(i) + Fx.Settings[i].Unit;
            Find<TextBlock>("LevelVal").Text = Fx.Level + "%";
            for (int i = 0; i < 3; i++) Choose(Find<Button>("Blend" + i), Fx.Blend == i);
        }
        void SelectColor(int idx)
        {
            selected = idx;
            for (int i = 0; i < 5; i++)
            {
                chips[i].Visibility = i < Fx.Paint.Length ? Visibility.Visible : Visibility.Collapsed;
                if (i >= Fx.Paint.Length) continue;
                Choose(chips[i], i == idx); stopLabels[i].Text = Fx.Names[i];
            }
            Find<TextBlock>("Editing").Text = Fx.Names[idx]; SyncEditor(true);
        }
        void PaintChips()
        {
            for (int i = 0; i < Fx.Paint.Length; i++)
            {
                marks[i].Background = Brush(Fx.At(i)); chips[i].ToolTip = Hex(Fx.Paint[i]) + "  ·  " + Fx.Power[i] + "%";
            }
            if (mode == 9)
                for (int j = 0; j < bars.Length; j++) bars[j].Background = Brush(Fx.Ramp(j / (bars.Length - 1.0)));
            Find<Button>("PaintChoice").Background = Brush(Fx.Paint[selected]);
        }
        void SyncEditor(bool updateHex)
        {
            updating = true; var c = Fx.Paint[selected];
            Choose(Find<Button>("RGB"), !hsv); Choose(Find<Button>("HSV"), hsv);
            double h, s, v; Hsv(c, out h, out s, out v);
            var fields = hsv ? new[] { "Hue", "Saturation", "Value", "Intensity" } : new[] { "Red", "Green", "Blue", "Intensity" };
            double[] values = hsv ? new[] { Math.Round(h) % 360, Math.Round(100 * s), Math.Round(100 * v) } : new double[] { c.R, c.G, c.B };
            for (int i = 0; i < 4; i++)
            {
                Find<TextBlock>("Field" + i).Text = fields[i];
                channel[i].Maximum = i == 3 ? 100 : !hsv ? 255 : i == 0 ? 359 : 100;
                channel[i].Value = i == 3 ? Fx.Power[selected] : values[i];
                number[i].Text = channel[i].Value.ToString(); number[i].Foreground = Brush(Colors.White);
            }
            if (updateHex) { hex.Text = Hex(c); hex.Foreground = Brush(Colors.White); }
            PaintChips(); updating = false;
        }
        void ShowEdited()
        {
            sweep.Reset(); Find<Button>("Sweep").Content = "Test palette"; editor.Restart();
        }
        void TickLights()
        {
            if (!lighting.Active && (!keys || (!Visible && !testing))) return;
            var r = testing || mode == 9 ? new Reading { Sampled = true } : input.Read(mode);
            if (!testing && mode == 9) r.Unavailable = !audio.Read(out r.Peak);
            if (!testing && mode == 8) r.Unavailable = !input.Typing;
            double now = ticks.Elapsed.TotalSeconds, dt = now - lastTick; lastTick = now;
            PaintLight(r, dt, session.Elapsed.TotalSeconds);
        }
        void PaintLight(Reading r, double dt, double sec)
        {
            Color raw = live.Compute(mode, Fx, r, dt, sec); string label = live.Label; double meter = live.Meter;
            if (editor.IsRunning)
            {
                if (editor.ElapsedMilliseconds >= 850) editor.Reset();
                else { raw = Fx.At(selected); label = "Editing " + Fx.Names[selected]; meter = Fx.Power[selected] * .01; }
            }
            if (sweep.IsRunning)
            {
                if (sweep.ElapsedMilliseconds >= 4500) { sweep.Reset(); Find<Button>("Sweep").Content = "Test palette"; }
                else { meter = sweep.Elapsed.TotalSeconds / 4.5; raw = Fx.Ramp(meter); label = "Testing palette  ·  " + Math.Round(meter * 100) + "%"; }
            }
            Color output = Mix(Colors.Black, raw, Fx.Level * .01);
            if (keys && (testing || Visible))
            {
                if (mode == 9)
                {
                    int lit = (int)Math.Ceiling(Clamp(meter) * bars.Length);
                    for (int j = 0; j < bars.Length; j++)
                        bars[j].Opacity = j < lit ? 1 : .14;
                }
                Find<TextBlock>("LightLabel").Text = label;
                ((ScaleTransform)Find<Border>("Meter").RenderTransform).ScaleX = Clamp(meter);
                if (output != keyEdge.Color || String.IsNullOrEmpty(Find<TextBlock>("LightHex").Text))
                {
                    Find<TextBlock>("LightHex").Text = Hex(output);
                    keyEdge.Color = output; keyInk.Color = Mix(output, Colors.White, .48);
                    pool.Color = Color.FromArgb(155, output.R, output.G, output.B); fringe.Color = Color.FromArgb(0, output.R, output.G, output.B);
                }
            }
            Output(output);
        }
    }
}
