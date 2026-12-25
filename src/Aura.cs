using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Media;
namespace Ember
{
    internal sealed class Aura : IOutput
    {
        dynamic sdk, device;
        readonly List<object> lamps = new List<object>();
        bool control;
        static bool Supported(uint type, string name, int count, Computer c)
        {
            if (count < 1 || count > 2048) return false;
            if (type == 0xF7EFF) return c.Asus && name == "WindowsLighting_LED" && count == 1;
            uint family = type > 0xFFF ? type >> 12 : type;
            return family == 0x80 || family == 0x81 || family == 0x82 || family == 0x8F;
        }
        static void Release(object obj) { if (obj != null && Marshal.IsComObject(obj)) Marshal.ReleaseComObject(obj); }
        static object Connect()
        {
            var type = Type.GetTypeFromProgID("aura.sdk.1");
            if (type == null) throw new InvalidOperationException("SDK not installed");
            return Activator.CreateInstance(type);
        }
        static string Id(uint type, string name, int count) { return type + "|" + name + "|" + count; }
        public static List<Target> Find(Computer c)
        {
            var result = new List<Target>(); var keys = new HashSet<string>(); var repeats = new HashSet<string>();
            dynamic client = Connect();
            try
            {
                foreach (dynamic d in client.Enumerate(0u))
                {
                    try
                    {
                        uint type = (uint)d.Type; string name = (string)d.Name; int n = (int)d.Lights.Count;
                        if (!Supported(type, name, n, c)) continue;
                        string key = Id(type, name, n);
                        if (!keys.Add(key)) { repeats.Add("ASUS Aura:" + key); continue; }
                        result.Add(new Target("ASUS Aura", type == 0xF7EFF ? c.Model + " keyboard" : name, key, n, delegate { return new Aura(key, c); }));
                    }
                    finally { Release((object)d); }
                }
            }
            finally { Release((object)client); }
            result.RemoveAll(t => repeats.Contains(t.Key)); return result;
        }
        Aura(string key, Computer c)
        {
            sdk = Connect();
            try
            {
                sdk.SwitchMode(); control = true;
                foreach (dynamic d in sdk.Enumerate(0u))
                {
                    uint type = (uint)d.Type; string name = (string)d.Name; int n = (int)d.Lights.Count;
                    if (!Supported(type, name, n, c) || Id(type, name, n) != key) { Release((object)d); continue; }
                    if (device != null) throw new InvalidOperationException("Ambiguous Aura keyboard. Rescan after disconnecting duplicates.");
                    device = d; dynamic lights = d.Lights;
                    for (int j = 0; j < n; j++) lamps.Add(lights[j]);
                    Release((object)lights);
                }
                if (device == null) throw new InvalidOperationException("Aura keyboard is no longer available.");
            }
            catch { Dispose(); throw; }
        }
        public int Interval { get { return lamps.Count > 32 ? 80 : 35; } }
        public string Pause { get { return ""; } }
        public void Send(Color color)
        {
            foreach (dynamic light in lamps) { light.Red = color.R; light.Green = color.G; light.Blue = color.B; }
            device.Apply();
        }
        public void Dispose()
        {
            try { if (control) sdk.ReleaseControl(0u); }
            finally
            {
                control = false; foreach (object light in lamps) Release(light); lamps.Clear();
                Release((object)device); Release((object)sdk); device = null; sdk = null;
            }
        }
    }
}
