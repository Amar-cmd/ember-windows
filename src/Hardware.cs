using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Media;
using Microsoft.Win32;
using System.Threading.Tasks;

namespace Ember
{
    internal interface IOutput : IDisposable
    {
        string Pause { get; }
        int Interval { get; }
        void Send(Color c);
    }
    internal sealed class Target
    {
        public readonly string Provider, Name, Key;
        public readonly int Count;
        public readonly Func<IOutput> Open;
        public Target(string provider, string name, string key, int lamps, Func<IOutput> open)
        {
            Provider = provider; Name = name.Replace('\r', ' ').Replace('\n', ' ').Trim();
            Key = provider + ":" + key; Count = lamps; Open = open;
        }
        public string Detail { get { return Count == 1 ? "1 RGB light" : Count + " RGB lights"; } }
        public override string ToString() { return Name + "    ·    " + Provider + "    ·    " + Detail; }
    }
    internal sealed class Computer
    {
        public string Brand = "Windows", Model = "PC";
        public bool Asus { get { return Brand.IndexOf("ASUS", StringComparison.OrdinalIgnoreCase) >= 0; } }
        public string Display { get { return Model.StartsWith(Brand, StringComparison.OrdinalIgnoreCase) ? Model : Brand + " " + Model; } }
        public static Computer Identify()
        {
            var c = new Computer();
            try
            {
                using (var k = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\BIOS"))
                {
                    string b = Convert.ToString(k.GetValue("SystemManufacturer")).Trim();
                    string model = Convert.ToString(k.GetValue("SystemProductName")).Trim();
                    if (b.Length > 0) c.Brand = b;
                    if (c.Asus) c.Brand = "ASUS";
                    if (model.Length > 0) c.Model = model;
                    if (c.Asus && model.IndexOf('_') > 0) c.Model = model.Split('_')[0];
                }
            }
            catch { }
            return c;
        }
    }
    internal sealed class Discovery
    {
        public List<Target> Items = new List<Target>();
        public List<string> Notes = new List<string>();
        public void Report(string name, Func<List<Target>> scan)
        {
            try
            {
                var devices = scan(); Items.AddRange(devices); Notes.Add(name + "  ·  " + devices.Count + " compatible");
            }
            catch (Exception e) { Notes.Add(name + "  ·  " + e.GetBaseException().Message); }
        }
        public static Discovery Scan(Computer c)
        {
            var d = new Discovery();
            string[] names = { "Windows", "ASUS Aura", "OpenRGB" };
            Func<List<Target>>[] sources = { delegate { return WindowsLights.Find(c); }, delegate { return Aura.Find(c); }, delegate { return OpenRgb.Find(); } };
            var jobs = new Task<Discovery>[sources.Length];
            for (int j = 0; j < jobs.Length; j++)
            {
                int ix = j;
                jobs[ix] = Task.Run(delegate
                {
                    var partial = new Discovery();
                    partial.Report(names[ix], sources[ix]);
                    return partial;
                });
            }
            Task.WaitAll(jobs, 6500);
            for (int i = 0; i < jobs.Length; i++)
            {
                if (jobs[i].Status != TaskStatus.RanToCompletion) { d.Notes.Add(names[i] + "  ·  scan timed out"); continue; }
                d.Items.AddRange(jobs[i].Result.Items); d.Notes.AddRange(jobs[i].Result.Notes);
            }
            d.Items = d.Items.OrderBy(t => t.Provider == "ASUS Aura" && c.Asus ? 0 : t.Provider == "Windows RGB" ? 1 : 2).ToList();
            return d;
        }
    }
    internal sealed class Outputs : IDisposable
    {
        public Target Selected;
        IOutput output;
        public bool Active { get { return output != null; } }
        public string Pause { get { return Active ? output.Pause : ""; } }
        public int Interval { get { return Active ? Math.Max(35, output.Interval) : 35; } }
        public void Start()
        {
            if (Selected == null) throw new InvalidOperationException("Select a compatible keyboard first.");
            if (output == null) output = Selected.Open();
        }
        public void Send(Color color) { if (output != null) output.Send(color); }
        public void Stop() { var old = output; output = null; if (old != null) old.Dispose(); }
        public void Dispose() { Stop(); }
    }
}
