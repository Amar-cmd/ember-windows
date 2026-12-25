using System;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Windows.Shapes;

namespace Ember
{
    partial class Studio
    {
        readonly Computer pc = Computer.Identify();
        readonly Outputs lighting = new Outputs();
        readonly DispatcherTimer plug = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1200) };
        Discovery catalog = new Discovery();
        bool scanning, closed, changedHardware;
        string paused = "";
        void SetupDevices()
        {
            var pcLabel = Find<TextBlock>("PcName");
            pcLabel.Text = pc.Display; pcLabel.ToolTip = pc.Display;
            Find<Button>("Scan").Click += delegate { ScanNow(); };
            Find<Button>("DevicePicker").Click += delegate { DeviceMenu(); };
            plug.Tick += delegate { plug.Stop(); if (!lighting.Active) ScanNow(); };
            window.SourceInitialized += delegate
            {
                var handle = new WindowInteropHelper(window).Handle;
                HwndSource.FromHwnd(handle).AddHook(Watch);
            };
            window.Loaded += delegate { if (!testing && !scanning && !lighting.Active && catalog.Items.Count == 0) ScanNow(); };
            window.Closed += delegate { closed = true; plug.Stop(); };
            if (!testing)
            {
                window.Width = Math.Min(window.Width, SystemParameters.WorkArea.Width);
                window.Height = Math.Min(window.Height, SystemParameters.WorkArea.Height);
                window.SizeChanged += delegate
                {
                    var root = Find<Grid>("Layout");
                    double factor = Math.Min(1, Math.Min(Math.Max(1, window.ActualWidth - 64) / 1000, Math.Max(1, window.ActualHeight - 81) / 633));
                    if (factor > .2) root.LayoutTransform = new ScaleTransform(factor, factor);
                };
            }
        }
        IntPtr Watch(IntPtr h, int m, IntPtr w, IntPtr l, ref bool handled)
        {
            if (m == 0x219 && (w.ToInt64() == 7 || w.ToInt64() == 0x8000 || w.ToInt64() == 0x8004))
            {
                changedHardware = true;
                if (!testing && !lighting.Active) { plug.Stop(); plug.Start(); }
            }
            return IntPtr.Zero;
        }
        void ScanNow()
        {
            if (closed || scanning || lighting.Active || testing) return;
            scanning = true; changedHardware = false; StateLights();
            var dispatcher = window.Dispatcher;
            Task.Run(() => Discovery.Scan(pc)).ContinueWith(job =>
            {
                var result = job.Status == TaskStatus.RanToCompletion ? job.Result : new Discovery();
                if (job.IsFaulted) result.Notes.Add(job.Exception.GetBaseException().Message);
                if (dispatcher.HasShutdownStarted) return;
                dispatcher.BeginInvoke(new Action(delegate
                {
                    if (closed) return;
                    scanning = false; ShowDevices(result);
                }));
            });
        }
        void ShowDevices(Discovery result)
        {
            string keep = preferred.Length > 0 ? preferred : lighting.Selected == null ? "" : lighting.Selected.Key;
            catalog = result; lighting.Selected = catalog.Items.FirstOrDefault(t => t.Key == keep) ?? catalog.Items.FirstOrDefault();
            StateLights(); AwaitKeyboard();
        }
        void DeviceMenu()
        {
            var button = Find<Button>("DevicePicker");
            var menu = new ContextMenu { PlacementTarget = button, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
            if (catalog.Items.Count == 0) menu.Items.Add(new MenuItem { Header = "No compatible keyboard detected", IsEnabled = false });
            int i = 0;
            foreach (var target in catalog.Items)
            {
                var selected = target;
                var option = new MenuItem
                {
                    Header = new TextBlock { Text = (++i) + ".  " + selected.ToString(), MaxWidth = 540, TextWrapping = TextWrapping.Wrap },
                    IsChecked = selected == lighting.Selected,
                    IsEnabled = !lighting.Active
                };
                option.Click += delegate { CancelRetry(); lighting.Selected = selected; RememberDevice(); StateLights(); };
                menu.Items.Add(option);
            }
            menu.Items.Add(new Separator());
            foreach (string note in catalog.Notes) menu.Items.Add(new MenuItem { Header = new TextBlock { Text = note, MaxWidth = 480, TextWrapping = TextWrapping.Wrap }, IsEnabled = false });
            if (lighting.Active) menu.Items.Add(new MenuItem { Header = "Release lighting to switch keyboards.", IsEnabled = false });
            menu.IsOpen = true;
        }
        void StateLights()
        {
            var t = lighting.Selected; bool live = lighting.Active, found = t != null;
            var btn = Find<Button>("StartLights");
            btn.IsEnabled = !scanning && found;
            btn.Content = live ? "Restart" : "Start lighting";
            Find<Button>("Release").Visibility = live ? Visibility.Visible : Visibility.Collapsed;
            Find<Button>("Scan").IsEnabled = !live && !scanning;
            Find<Button>("DevicePicker").IsEnabled = !scanning;
            Find<TextBlock>("DeviceName").Text = scanning ? "Scanning for keyboards…" : found ? t.Provider + "   ·   " + t.Detail : "No RGB keyboard";
            Find<Ellipse>("ReadyDot").Fill = Brush(Parse(live && paused == "" ? "51DDAA" : found && !scanning ? "FF9E66" : "96969D"));
            Find<TextBlock>("KeyboardName").Text = found ? t.Name : "Keyboard preview";
            Find<TextBlock>("KeyboardName").ToolTip = found ? t.ToString() : pc.Display;
            Find<TextBlock>("DeviceText").Text = live ? (paused == "" ? "Live" : "Paused") : "Preview";
            lightStatus.Text = scanning ? "Checking Windows, ASUS Aura and local OpenRGB…" :
                !found ? "Preview only · Connect an RGB keyboard and rescan." :
                live ? (paused != "" ? paused : "Connected · " + t.Provider + "") :
                t.Provider == "Windows RGB" ? "Windows RGB may pause in the background." :
                "Ready · " + t.Provider + ".";
            if (!live && changedHardware && !testing) plug.Start();
            TrayState();
        }
        void Failure(Exception ex)
        {
            try { lighting.Stop(); } catch { }
            previous = null; paused = ""; StateLights(); Listen();
            Find<Button>("StartLights").Content = "Retry";
            lightStatus.Text = "Lighting stopped. " + ex.GetBaseException().Message;
        }
        void Output(Color color)
        {
            if (!lighting.Active) return;
            try
            {
                string message = lighting.Pause;
                if (paused != message) { paused = message; previous = null; StateLights(); }
                if (paused != "") return;
                double now = ticks.Elapsed.TotalSeconds, age = now - lastSend;
                if (previous.HasValue && (age < lighting.Interval * .001 || (previous == color && age < 1.2))) return;
                lighting.Send(color); previous = color; lastSend = now;
            }
            catch (Exception e) { Failure(e); }
        }
    }
}
