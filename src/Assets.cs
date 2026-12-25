using System;
using System.IO;
using Ember;
class Assets
{
    [STAThread]
    static void Main()
    {
        var p = new Pointer(Pointer.Orange, 39, 100, 34);
        File.WriteAllBytes("../Ember.cur", p.Cur());
        p.Png("../Ember.png", null);
        p.Png("../Preview.png", Pointer.Background);
        foreach (Role role in new[] { Role.Link, Role.Busy, Role.Working })
        {
            var frames = new Pointer[role == Role.Link ? 1 : Pointer.Frames];
            for (int i = 0; i < frames.Length; i++) frames[i] = new Pointer(Pointer.Orange, 39, 100, 34, role, i);
            frames[0].Png("../" + role + ".png", null);
            frames[0].Png("../" + role + " preview.png", Pointer.Background);
            if (frames.Length == 1) File.WriteAllBytes("../" + role + ".cur", frames[0].Cur());
            else File.WriteAllBytes("../" + role + ".ani", Native.Ani(frames));
            var h = frames.Length == 1 ? Native.Create(frames[0]) : Native.Animated(frames);
            Native.DestroyCursor(h);
        }
        var plain = new Pointer(Pointer.Orange, 0, 100, 34);
        File.WriteAllBytes("../Ember - no glow.cur", plain.Cur());
        var icon = new Pointer(Pointer.Orange, 0, 100, 60);
        File.WriteAllBytes("Ember.ico", icon.Cur(true));
        Console.WriteLine("Cursor " + p.N + " with hotspot " + p.HotX + "," + p.HotY);
        foreach (var pointer in new[] { p, plain, icon })
        {
            var handle = Native.Create(pointer); Native.DestroyCursor(handle);
        }
    }
}
