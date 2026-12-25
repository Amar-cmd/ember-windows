using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Windows.Devices.Enumeration;
using Windows.Devices.Lights;
using Windows.Foundation.Metadata;
using System.Windows.Media;
namespace Ember
{
    // This class is only resolved inside the optional Windows discovery path.
    internal sealed class WindowsLights : IOutput
    {
        LampArray array;
        static bool Has(string property) { return ApiInformation.IsPropertyPresent("Windows.Devices.Lights.LampArray", property); }
        static void Close(LampArray a) { if (a != null && Marshal.IsComObject(a)) Marshal.FinalReleaseComObject(a); }
        internal static int CountRgb(LampArray a)
        {
            if (a == null || !a.IsConnected || a.LampArrayKind != LampArrayKind.Keyboard) return 0;
            int count = 0;
            for (int j = 0; j < a.LampCount; j++)
            {
                var p = a.GetLampInfo(j);
                if (!p.FixedColor.HasValue && p.RedLevelCount > 1 && p.GreenLevelCount > 1 && p.BlueLevelCount > 1) count++;
            }
            return count;
        }
        public static List<Target> Find(Computer c)
        {
            var result = new List<Target>();
            var devices = DeviceInformation.FindAllAsync(LampArray.GetDeviceSelector()).AsTask().GetAwaiter().GetResult();
            foreach (var d in devices)
            {
                LampArray a = null;
                try
                {
                    string id = d.Id;
                    a = LampArray.FromIdAsync(id).AsTask().GetAwaiter().GetResult();
                    int count = CountRgb(a);
                    if (count == 0) continue;
                    string name = d.Name;
                    if (String.IsNullOrWhiteSpace(name) || String.Equals(name, Environment.MachineName, StringComparison.OrdinalIgnoreCase))
                        name = id.IndexOf("VID_", StringComparison.OrdinalIgnoreCase) < 0 ? c.Model + " keyboard" : "RGB keyboard";
                    if (Has("HardwareVendorId")) name += " (" + a.HardwareVendorId.ToString("X4") + " · " + a.HardwareProductId.ToString("X4") + ")";
                    result.Add(new Target("Windows RGB", name, id, count, delegate { return new WindowsLights(id); }));
                }
                catch (Exception) { continue; }
                finally { Close(a); }
            }
            return result;
        }
        readonly bool availability;
        readonly bool wasEnabled;
        WindowsLights(string id)
        {
            var open = Task.Run(async delegate { return await LampArray.FromIdAsync(id).AsTask().ConfigureAwait(false); });
            if (!open.Wait(2500))
            {
                open.ContinueWith(t => { if (t.Status == TaskStatus.RanToCompletion) Close(t.Result); });
                throw new TimeoutException("Windows did not open this keyboard. Rescan and retry.");
            }
            array = open.GetAwaiter().GetResult();
            try
            {
                if (CountRgb(array) == 0) throw new InvalidOperationException("Keyboard disconnected. Rescan for keyboards.");
                availability = Has("IsAvailable");
                wasEnabled = array.IsEnabled;
                if (!wasEnabled) array.IsEnabled = true;
            }
            catch { Close(array); array = null; throw; }
        }
        public int Interval { get { return (int)Math.Min(2000, Math.Ceiling(array.MinUpdateInterval.TotalMilliseconds)); } }
        public string Pause
        {
            get
            {
                if (!array.IsConnected) throw new InvalidOperationException("Keyboard disconnected. Reconnect and rescan.");
                return availability && !array.IsAvailable ? "Windows has paused RGB. Focus Ember or check Dynamic Lighting priority." : "";
            }
        }
        public void Send(Color color) { array.SetColor(Windows.UI.Color.FromArgb(255, color.R, color.G, color.B)); }
        public void Dispose()
        {
            var old = array; array = null;
            try { if (old != null && !wasEnabled && old.IsConnected) old.IsEnabled = false; } finally { Close(old); }
        }
    }
}
