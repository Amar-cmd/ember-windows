using System;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Ember
{
    partial class Studio
    {
        void Snapshot(string path)
        {
            window.Measure(new Size(1154, 747)); window.Arrange(new Rect(0, 0, 1154, 747)); window.UpdateLayout();
            var root = (FrameworkElement)window.Content;
            root.Measure(new Size(1154, 747)); root.Arrange(new Rect(0, 0, 1154, 747)); root.UpdateLayout();
            var bmp = new RenderTargetBitmap(1154, 747, 96, 96, PixelFormats.Pbgra32);
            var v = new DrawingVisual(); using (var g = v.RenderOpen()) { g.DrawRectangle(window.Background, null, new Rect(0, 0, 1154, 747)); g.DrawRectangle(new VisualBrush(root), null, new Rect(24, 18, 1106, 709)); }
            bmp.Render(v); var png = new PngBitmapEncoder(); png.Frames.Add(BitmapFrame.Create(bmp));
            using (var output = File.Create(path)) { png.Save(output); }
        }
        sealed class TestOutput : IOutput
        {
            public Color Last;
            public int Count;
            public string Pause { get { return ""; } }
            public int Interval { get { return 35; } }
            public void Send(Color color) { Last = color; Count++; }
            public void Dispose() { }
        }
        void CheckSignalPath()
        {
            var simulated = new TestOutput();
            var before = lighting.Selected;
            lighting.Selected = new Target("Preview", "Test device", "local", 1, delegate { return simulated; });
            try
            {
                lighting.Start();
                SelectMode(8);
                PaintLight(new Reading { Presses = 1 }, .02, 0);
                if (simulated.Count != 1 || simulated.Last != keyEdge.Color) throw new Exception("Missing tap on hardware output");
                var tap = simulated.Last;
                SelectMode(9);
                PaintLight(new Reading { Peak = .56 }, .016, 0);
                if (simulated.Count != 2 || simulated.Last != keyEdge.Color || tap == simulated.Last)
                    throw new Exception("Audio output differs from preview");
            }
            finally { lighting.Stop(); lighting.Selected = before; previous = null; }
        }
        void Test(string path)
        {
            Snapshot(path);
            if (current.N != 256 || current.HotX != 118 || current.HotY != 117) throw new Exception("Default size or hotspot");
            glowBox.Text = "#357AFF"; bgBox.Text = "#FEF2D1"; Refresh();
            if (glow != Parse("357AFF") || bg != Parse("FEF2D1")) throw new Exception("Color controls");
            current.Png(path + ".custom.png", bg);
            foreach (int size in new[] { 18, 34, 64 }) foreach (int power in new[] { 0, 1, 39, 100 })
                {
                    arrow.Value = size; strength.Value = power; Refresh();
                    IntPtr h = Native.Create(current); Native.DestroyCursor(h);
                    if (current.Pixels[(current.HotY * current.N + current.HotX) * 4 + 3] < 100) throw new Exception("Hotspot outside arrow");
                }
            Find<Button>("Reset").RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Refresh();
            if (glow != Pointer.Orange || bg != Pointer.Background || arrow.Value != 34 || strength.Value != 39) throw new Exception("Reset");
            foreach (Role value in new[] { Role.Link, Role.Busy, Role.Working })
            {
                SelectRole(value); Snapshot(path + "." + value + ".png");
                if (value != Role.Busy && current.Pixels[(current.HotY * current.N + current.HotX) * 4 + 3] < 100) throw new Exception("Invalid hotspot");
                if (value != Role.Link && frames.Length != 18) throw new Exception("Animation");
            }
            Page(true);
            ShowDevices(new Discovery());
            if (Find<Button>("StartLights").IsEnabled || !apply.IsEnabled) throw new Exception("No RGB fallback failed");
            Snapshot(path + ".no-rgb.png");
            var simulated = new Discovery();
            simulated.Items.Add(new Target("Windows RGB", "RGB keyboard", "test", 4, delegate { throw new Exception("UI preview only"); }));
            ShowDevices(simulated);
            if (!Find<Button>("StartLights").IsEnabled) throw new Exception("Device choice failed");
            for (int i = 0; i < effects.Length; i++)
            {
                modes[i].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                if (mode != i) throw new Exception("Mode selection");
                PaintLight(new Reading { Presses = 2, Peak = .53, Distance = 13, Dx = 12, Dy = -5, Sampled = true, Wheel = -1, Button = 1, X = .4, Y = .78 }, .035, 25);
                Snapshot(path + ".keys" + i + ".png");
            }
            SelectMode(2);
            var f = Fx;
            var reading = input.Drain(true, 300, 500);
            if (reading.Distance != 0) throw new Exception("Startup spike");
            input.Packet(12, 0, 0, 0); input.Packet(-12, 0, 0, 0); reading = input.Drain(true, 300, 500);
            if (reading.Distance != 24) throw new Exception("Reversed motion missed");
            var idle = live.Compute(2, f, new Reading(), .035, 0);
            var moving = live.Compute(2, f, reading, .035, .035);
            if (moving == idle) throw new Exception("Missing movement");
            var fast = live.Compute(2, f, input.Drain(true, 500, 500), .035, .07);
            if (fast != f.At(4)) throw new Exception("Desktop fallback failed");
            for (int i = 0; i < 30; i++) live.Compute(2, f, new Reading(), .035, i * .035);
            if (live.Meter != 0) throw new Exception("No decay");
            for (int i = 0; i < effects.Length; i++)
            {
                SelectMode(i); var a = new Reading { Sampled = true, Foreground = new IntPtr(1) };
                var b = new Reading { Presses = 1, Peak = .52, Cue = 2, Distance = 80, Dx = -80, X = 1, Y = 1, Wheel = 2, Button = 2, Foreground = new IntPtr(2), Sampled = true };
                var start = live.Compute(i, Fx, a, .035, 0);
                live.Compute(i, Fx, b, .035, .1);
                live.Compute(i, Fx, b, .035, .35);
                var end = live.Compute(i, Fx, b, .035, i == 1 ? 1600 : 1.5);
                if (start == end) throw new Exception("No effect " + i);
            }
            CheckSignalPath();
            SelectMode(8);
            input.CountPress(1);
            if (input.Drain(false,0,0).Presses != 0) throw new Exception("Key release counted");
            input.CountPress(0);
            if (live.Compute(8,Fx,input.Drain(false,0,0),.02,0) != Fx.At(1)) throw new Exception("First key");
            input.CountPress(0); input.CountPress(0);
            if (live.Compute(8,Fx,input.Drain(false,0,0),.02,.02) != Fx.At(3)) throw new Exception("Fast taps");
            if (live.Compute(8,Fx,new Reading(),1,1.02) != Fx.At(0)) throw new Exception("Key fade");
            SelectMode(9);
            var quiet = live.Compute(9,Fx,new Reading(),.016,0);
            var hit = live.Compute(9,Fx,new Reading { Peak=.6 },.016,.016);
            if (hit == quiet || !live.Beat || live.Meter < .5) throw new Exception("Audio attack");
            for(int n=2; n<=40; n++) live.Compute(9,Fx,new Reading { Peak=.6 },.016,n*.016);
            if (live.Beat) throw new Exception("False beat on sustain");
            if (live.Compute(9,Fx,new Reading(),1,1.64) != quiet || live.Meter!=0) throw new Exception("Audio decay");
            live.Compute(9,Fx,new Reading { Peak=.68 },.016,1.66);
            if (!live.Beat) throw new Exception("Second onset");
            live.Compute(9,Fx,new Reading { Unavailable=true },1,2.66);
            if (live.Meter != 0 || live.Label != "No playback device") throw new Exception("Output disconnected");
            Find<Button>("AdjustColor").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Snapshot(path + ".editor.png");
            SelectMode(2); SelectColor(2); hex.Text = "#127EEF";
            if (Fx.Paint[2] != Parse("#127EEF") || number[0].Text != "18") throw new Exception("HEX edit failed");
            number[2].Text = "231"; if (Fx.Paint[2].B != 231) throw new Exception("RGB failed");
            Find<Button>("HSV").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            number[0].Text = "120"; number[1].Text = "100"; number[2].Text = "100"; number[3].Text = "50";
            if (Fx.At(2) != Color.FromRgb(0, 128, 0)) throw new Exception("HSV / intensity");
            TestStartup(path);
            StartupPage();
            Snapshot(path + ".startup-off.png");
            if (Find<CheckBox>("AutoCursor").IsEnabled) throw new Exception("Startup controls should be off");
            registered = true; TrayState(); Snapshot(path + ".startup-on.png");
            if (!Find<CheckBox>("AutoKeys").IsEnabled) throw new Exception("Startup controls unavailable");
            Page(false); window.Close();
        }
        void TestStartup(string path)
        {
            string folder = Path.Combine(Path.GetDirectoryName(path), "Startup-" + Guid.NewGuid().ToString("N"));
            var check = new StartupLink(folder, Assembly.GetExecutingAssembly().Location);
            if (check.Enabled()) throw new Exception("Unexpected shortcut");
            check.Change(true);
            if (!check.Enabled()) throw new Exception("Shortcut registration did not point to this build");
            check.Change(false);
            if (File.Exists(check.FileName)) throw new Exception("Shortcut could not be disabled");
        }

        [STAThread]
        internal static int TestEntry(string[] args)
        {
            try { var app = new Application(); new Studio(true).Test(args[0]); return 0; }
            catch (Exception e) { Console.Error.WriteLine(e); return 1; }
        }
    }
    class TestRunner { [STAThread] static int Main(string[] args) { return Studio.TestEntry(args); } }
}
