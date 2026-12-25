using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace Ember
{
    internal sealed class StartupLink
    {
        const string Label = "Ember 4 • Start in the system tray";
        public const string Argument = "--startup";
        internal readonly string FileName;
        readonly string executable;
        public StartupLink(string folder, string exe)
        {
            FileName = Path.Combine(folder, "Ember 4.lnk"); executable = exe;
        }
        public bool Enabled() { return Change(null); }
        public bool Change(bool? enable)
        {
            bool exists = File.Exists(FileName);
            if (!exists && enable != true) return false;
            if (enable == true) Directory.CreateDirectory(Path.GetDirectoryName(FileName));
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", true));
            dynamic link = null;
            try
            {
                link = shell.CreateShortcut(FileName);
                bool owner = exists && String.Equals((string)link.Description, Label, StringComparison.Ordinal) &&
                    String.Equals((string)link.Arguments, Argument, StringComparison.Ordinal);
                if (enable == null) return owner && String.Equals((string)link.TargetPath, executable, StringComparison.OrdinalIgnoreCase);
                if (exists && !owner) throw new IOException("An unrelated Ember 4 shortcut is already in your Startup folder.");
                if (enable == true)
                {
                    link.TargetPath = executable; link.WorkingDirectory = Path.GetDirectoryName(executable);
                    link.Arguments = Argument; link.Description = Label;
                    link.IconLocation = executable + ",0"; link.WindowStyle = 1; link.Save();
                    if (!File.Exists(FileName)) throw new IOException("Unable to create the Ember startup shortcut.");
                    return true;
                }
                if (owner) File.Delete(FileName);
                return false;
            }
            finally
            {
                if (link != null) Marshal.FinalReleaseComObject((object)link);
                Marshal.FinalReleaseComObject((object)shell);
            }
        }
    }

    partial class Studio
    {
        const string WakeName = @"Local\Ember4.ShowWindow.74970328";
        readonly DispatcherTimer retry = new DispatcherTimer();
        readonly DispatcherTimer activation = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
        EventWaitHandle wake;
        Forms.NotifyIcon tray;
        Forms.ContextMenuStrip menu;
        Forms.ToolStripMenuItem runAtLogin;
        System.Drawing.Icon trayIcon;
        StartupLink link;
        bool startupPage, quitting, loadPointer = true, loadLights = true, waitingForDevice, registered;
        string preferred = "", bootError = "", shortcutError = "";
        int attempts;
        string OptionsPath { get { return Path.Combine(Path.GetDirectoryName(config), "startup-v4.txt"); } }
        bool Visible { get { return window.IsVisible && window.WindowState != WindowState.Minimized; } }
        void LoadOptions()
        {
            if (testing || !File.Exists(OptionsPath)) return;
            try
            {
                var data = File.ReadAllLines(OptionsPath);
                if (data.Length >= 3) { loadPointer = data[0] == "1"; loadLights = data[1] == "1"; preferred = data[2]; }
            }
            catch (Exception e) { shortcutError = e.Message; }
        }
        void StoreOptions()
        {
            if (testing) return;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(config));
                var tmp = OptionsPath + ".new";
                File.WriteAllLines(tmp, new[] { loadPointer ? "1" : "0", loadLights ? "1" : "0", preferred });
                if (File.Exists(OptionsPath)) File.Replace(tmp, OptionsPath, null); else File.Move(tmp, OptionsPath);
            }
            catch (Exception e) { shortcutError = "Could not save startup choices. " + e.Message; }
        }
        void RememberDevice()
        {
            if (lighting.Selected == null || lighting.Selected.Key == preferred) return;
            preferred = lighting.Selected.Key; StoreOptions();
        }
        void CheckRegistration()
        {
            if (testing) return;
            try { registered = link.Enabled(); shortcutError = ""; } catch (Exception e) { registered = false; shortcutError = e.Message; }
        }
        void SetRegistration(bool enabled)
        {
            if (testing) return;
            try
            {
                registered = link.Change(enabled);
                shortcutError = "";
                if (enabled && lighting.Selected != null && preferred.Length == 0) RememberDevice();
                StoreOptions(); CheckRegistration();
            }
            catch (Exception e) { shortcutError = e.Message; Error(e); }
            TrayState();
        }
        void StartupPage()
        {
            Page(false); startupPage = true; spin.Stop();
            Choose(Find<Button>("CursorsTab"), false); Choose(Find<Button>("StartupTab"), true);
            Find<StackPanel>("CursorTools").Visibility = Visibility.Collapsed;
            foreach (var suffix in new[] { "Page", "Footer" })
            {
                Find<Grid>("Cursor" + suffix).Visibility = Visibility.Collapsed;
                Find<Grid>("Startup" + suffix).Visibility = Visibility.Visible;
            }
            CheckRegistration(); TrayState();
        }
        void TrayState()
        {
            if (runAtLogin != null) runAtLogin.Checked = registered;
            if (tray != null)
            {
                var msg = "Ember 4  |  " + (active ? "Cursors on" : "Cursors off") + "  |  " +
                    (lighting.Active ? (paused == "" ? Fx.Title : "RGB paused") : waitingForDevice ? "Connecting" : "Lighting off");
                tray.Text = msg.Length <= 63 ? msg : msg.Substring(0, 63);
            }
            if (!startupPage) return;
            Find<CheckBox>("Launch").IsChecked = registered;
            var ptr = Find<CheckBox>("AutoCursor"); var kb = Find<CheckBox>("AutoKeys");
            ptr.IsChecked = loadPointer; kb.IsChecked = loadLights;
            ptr.IsEnabled = kb.IsEnabled = registered;
            Find<TextBlock>("StartupNote").Text = registered ?
                "Enabled for this Windows account." :
                "Enable startup to choose what to restore.";
            Find<TextBlock>("SessionCursor").Text = "Cursor   ·   " + (active ? "Applied" : "Windows default");
            Find<TextBlock>("SessionKeys").Text = "Keyboard   ·   " + (lighting.Active ?
                (paused == "" ? Fx.Title + "  /  " + lighting.Selected.Provider : "Paused by Windows") : waitingForDevice ? "Waiting for keyboard" : "Inactive");
            Find<TextBlock>("StartupStatus").Text = shortcutError != "" ? shortcutError : bootError != "" ? bootError :
                (lighting.Selected != null && lighting.Selected.Provider == "Windows RGB" ?
                 "Windows RGB may pause in the tray." :
                 "Exit restores your cursors and releases lighting.");
        }
        void SetupStartup()
        {
            LoadOptions();
            Find<Button>("StartupTab").Click += delegate { StartupPage(); };
            Find<Button>("SendToTray").Click += delegate { HidePanel(); };
            Find<Button>("ExitEmber").Click += delegate { ExitEmber(); };
            Find<CheckBox>("Launch").Click += delegate { SetRegistration(Find<CheckBox>("Launch").IsChecked == true); };
            Find<CheckBox>("AutoCursor").Click += delegate { loadPointer = Find<CheckBox>("AutoCursor").IsChecked == true; StoreOptions(); TrayState(); };
            Find<CheckBox>("AutoKeys").Click += delegate
            {
                loadLights = Find<CheckBox>("AutoKeys").IsChecked == true;
                if (!loadLights) CancelRetry();
                else if (lighting.Selected != null) RememberDevice();
                StoreOptions(); TrayState();
            };
            if (testing) return;
            link = new StartupLink(Environment.GetFolderPath(Environment.SpecialFolder.Startup), Assembly.GetExecutingAssembly().Location);
            CheckRegistration();
            trayIcon = System.Drawing.Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location);
            menu = new Forms.ContextMenuStrip();
            menu.Items.Add("Open Ember", null, delegate { OpenPanel(); });
            menu.Items.Add("Startup settings", null, delegate { OpenPanel(); StartupPage(); });
            runAtLogin = new Forms.ToolStripMenuItem("Start with Windows");
            runAtLogin.Click += delegate { SetRegistration(!registered); };
            menu.Items.Add(runAtLogin);
            menu.Opening += delegate { CheckRegistration(); TrayState(); };
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add("Exit Ember", null, delegate { window.Dispatcher.BeginInvoke(new Action(ExitEmber)); });
            tray = new Forms.NotifyIcon { Icon = trayIcon, Text = "Ember 4", ContextMenuStrip = menu, Visible = true };
            tray.MouseDoubleClick += delegate (object sender, Forms.MouseEventArgs e) { if (e.Button == Forms.MouseButtons.Left) OpenPanel(); };
            wake = new EventWaitHandle(false, EventResetMode.AutoReset, WakeName);
            activation.Tick += delegate { if (wake.WaitOne(0)) OpenPanel(); }; activation.Start();
            retry.Tick += delegate { retry.Stop(); if (waitingForDevice && !lighting.Active) ScanNow(); };
            window.StateChanged += delegate
            {
                if (window.WindowState == WindowState.Minimized && !quitting) HidePanel();
            };
            window.IsVisibleChanged += delegate
            {
                Listen();
                if (Visible && !keys && !startupPage && frames != null && frames.Length > 1) spin.Start(); else spin.Stop();
            };
            Application.Current.SessionEnding += delegate { quitting = true; SaveLights(); };
            TrayState();
        }
        void OpenPanel()
        {
            if (quitting || closed) return;
            if (window.WindowState == WindowState.Minimized) window.WindowState = WindowState.Normal;
            if (!window.IsVisible) window.Show();
            window.Activate(); Listen(); TrayState();
        }
        void HidePanel()
        {
            if (quitting || closed || testing) return;
            SaveLights(); window.Hide(); spin.Stop(); Listen(); TrayState();
        }
        void ExitEmber()
        {
            if (quitting) return;
            quitting = true; window.Close();
        }
        void DisposeTray()
        {
            retry.Stop(); activation.Stop();
            if (tray != null) { tray.Visible = false; tray.Dispose(); tray = null; }
            if (menu != null) { menu.Dispose(); menu = null; runAtLogin = null; }
            if (trayIcon != null) { trayIcon.Dispose(); trayIcon = null; }
            if (wake != null) { wake.Dispose(); wake = null; }
        }
        void CancelRetry()
        {
            waitingForDevice = false; retry.Stop(); attempts = 0;
        }
        void AwaitKeyboard()
        {
            if (!waitingForDevice || lighting.Active || closed || quitting || testing) return;
            var match = preferred.Length == 0 ? lighting.Selected : catalog.Items.FirstOrDefault(t => t.Key == preferred);
            if (match != null)
            {
                try
                {
                    lighting.Selected = match; paused = ""; lighting.Start();
                    previous = null; Restart(); Listen(); RememberDevice(); CancelRetry();
                    StateLights(); TickLights(); SaveLights(); return;
                }
                catch (Exception e)
                {
                    try { lighting.Stop(); } catch { }
                    lightStatus.Text = "Waiting for keyboard. " + e.GetBaseException().Message;
                }
            }
            int[] intervals = { 4, 8, 15, 30, 60, 120 };
            if (attempts < intervals.Length)
            {
                retry.Interval = TimeSpan.FromSeconds(intervals[attempts++]); retry.Start();
            }
            TrayState();
        }
        void Login()
        {
            new WindowInteropHelper(window).EnsureHandle();
            foreach (string id in new[] { "26", "27" })
            {
                Mutex old;
                if (Mutex.TryOpenExisting(@"Local\EmberPointer.App.749703" + id, out old))
                {
                    old.Dispose(); bootError = "An older Ember is open. Close it before applying your preferences."; TrayState(); return;
                }
            }
            if (loadPointer) try { ApplySet(); } catch (Exception e) { bootError = "Cursor startup failed. " + e.GetBaseException().Message; }
            waitingForDevice = loadLights;
            if (loadLights) ScanNow();
            TrayState();
        }
    }
}
