using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Ember
{
    // Render endpoint only. Windows supplies one normalized scalar per poll.
    // No loopback stream, microphone, media files or sample buffers.
    internal sealed class PlaybackMeter : IDisposable
    {
        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
        class Enumerator { }

        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IDevices
        {
            void EnumAudioEndpoints(int flow, uint mask, out IntPtr devices);
            void GetDefaultAudioEndpoint(int flow, int role, out IEndpoint endpoint);
        }
        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IEndpoint
        {
            void Activate(ref Guid id, uint context, IntPtr parameters, [MarshalAs(UnmanagedType.IUnknown)] out object instance);
            void OpenPropertyStore(uint access, out IntPtr properties);
            void GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
        }
        [ComImport, Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IPeak
        {
            void GetPeakValue(out float peak);
        }
        readonly Stopwatch clock = Stopwatch.StartNew();
        long refresh;
        string device;
        IPeak peak;
        IDevices devices;

        void Connect()
        {
            IEndpoint endpoint = null;
            try
            {
                if (devices == null) devices = (IDevices)new Enumerator();
                devices.GetDefaultAudioEndpoint(0, 1, out endpoint); // eRender, eMultimedia
                string id;
                endpoint.GetId(out id);
                if (peak != null && id == device) return;
                Disconnect();
                Guid iid = typeof(IPeak).GUID;
                object instance;
                endpoint.Activate(ref iid, 23, IntPtr.Zero, out instance);
                peak = (IPeak)instance;
                device = id;
            }
            finally { if (endpoint != null) Marshal.ReleaseComObject(endpoint); }
        }
        public bool Read(out double level)
        {
            level = 0;
            try
            {
                if (clock.ElapsedMilliseconds >= refresh)
                {
                    refresh = clock.ElapsedMilliseconds + 1200;
                    Connect();
                }
                if (peak == null) return false;
                float value;
                peak.GetPeakValue(out value);
                if (!float.IsNaN(value)) level = Math.Max(0, Math.Min(1, value));
                return true;
            }
            catch (COMException) { }
            catch (InvalidCastException) { }
            Dispose();
            refresh = clock.ElapsedMilliseconds + 1200;
            return false;
        }
        void Disconnect()
        {
            if (peak != null) Marshal.ReleaseComObject(peak);
            peak = null; device = null;
        }
        public void Dispose()
        {
            Disconnect();
            if (devices != null) Marshal.ReleaseComObject(devices);
            devices = null; refresh = 0;
        }
    }
}
