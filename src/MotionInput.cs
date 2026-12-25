using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Interop;
using System.Runtime.InteropServices;
using Forms = System.Windows.Forms;

namespace Ember
{
    internal struct Reading
    {
        internal double Distance, Dx, Dy, X, Y, Wheel;
        internal int Button, Cue, Presses;
        internal double Peak;
        internal bool Unavailable;
        internal IntPtr Foreground;
        internal bool Sampled;
    }
    // Mouse-only packets preserve short turns that cancel between screen samples.
    // Desktop coordinates work as a second source for pens, touchpads and remote sessions.
    internal sealed class MotionInput : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)] struct Device { public ushort page, usage; public uint flags; public IntPtr target; }
        [StructLayout(LayoutKind.Sequential)] struct Point32 { public int x, y; }
        [StructLayout(LayoutKind.Sequential)] struct CursorInfo { public int size, flags; public IntPtr cursor; public int x, y; }
        [DllImport("user32.dll")] static extern bool RegisterRawInputDevices(Device[] list, uint count, uint size);
        [DllImport("user32.dll")] static extern uint GetRawInputData(IntPtr raw, uint command, IntPtr bytes, ref uint length, uint header);
        [DllImport("user32.dll")] static extern bool GetPhysicalCursorPos(out Point32 pt);
        [DllImport("user32.dll")] static extern bool GetCursorPos(out Point32 pt);
        [DllImport("user32.dll")] static extern bool GetCursorInfo(ref CursorInfo info);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
        [DllImport("user32.dll")] static extern IntPtr LoadCursor(IntPtr instance, IntPtr id);
        readonly IntPtr buffer = Marshal.AllocHGlobal(128);
        readonly int header = 8 + 2 * IntPtr.Size;
        HwndSource source;
        bool registered, started, typing;
        internal bool Typing { get { return typing; } }
        int held;
        Point32 last;
        Reading data;
        public void Attach(Window w)
        {
            source = HwndSource.FromHwnd(new WindowInteropHelper(w).Handle);
            source.AddHook(Hook);
        }
        public void Enable(bool enabled)
        {
            if (source == null || registered == enabled || source.IsDisposed) return;
            var device = new Device { page = 1, usage = 2, flags = enabled ? 0x100u : 1u, target = enabled ? source.Handle : IntPtr.Zero };
            if (RegisterRawInputDevices(new[] { device }, 1, (uint)Marshal.SizeOf(device))) registered = enabled;
            Reset();
        }
        // Count make events, including auto-repeat. Never decode a key, character or layout.
        internal void EnableTyping(bool enabled)
        {
            if (source == null || source.IsDisposed || typing == enabled) return;
            var device = new Device { page = 1, usage = 6, flags = enabled ? 0x100u : 1u,
                                      target = enabled ? source.Handle : IntPtr.Zero };
            if (RegisterRawInputDevices(new[] { device }, 1, (uint)Marshal.SizeOf(device))) typing = enabled;
            data.Presses = 0;
        }
        internal void CountPress(int flags)
        {
            if ((flags & 1) == 0) data.Presses++;
        }
        internal void Reset() { started = false; held = 0; data = new Reading(); }
        internal void Packet(int dx, int dy, int flags, int delta)
        {
            data.Distance += Math.Sqrt((double)dx * dx + (double)dy * dy); data.Dx += dx; data.Dy += dy;
            if ((flags & 1) != 0) data.Button = 1;
            if ((flags & 4) != 0) data.Button = 2;
            if ((flags & 16) != 0) data.Button = 3;
            if ((flags & 0x400) != 0) data.Wheel += delta / 120.0;
        }
        IntPtr Hook(IntPtr hwnd, int msg, IntPtr wp, IntPtr lp, ref bool handled)
        {
            if (msg == 0xFF && (registered || typing))
            {
                uint len = 128;
                uint n = GetRawInputData(lp, 0x10000003, buffer, ref len, (uint)header);
                if (n > 128 || n < header + 16) return IntPtr.Zero;
                int kind = Marshal.ReadInt32(buffer);
                if (kind == 1)
                {
                    if (typing) CountPress(Marshal.ReadInt16(buffer, header + 2));
                    Marshal.WriteInt64(buffer, header, 0);
                    Marshal.WriteInt64(buffer, header + 8, 0);
                }
                else if (registered && n >= header + 24 && kind == 0)
                {
                    bool absolute = (Marshal.ReadInt16(buffer, header) & 1) != 0;
                    Packet(absolute ? 0 : Marshal.ReadInt32(buffer, header + 12), absolute ? 0 : Marshal.ReadInt32(buffer, header + 16),
                        Marshal.ReadInt16(buffer, header + 4), Marshal.ReadInt16(buffer, header + 6));
                }
            }
            return IntPtr.Zero;
        }
        internal Reading Drain(bool valid, int x, int y)
        {
            Reading r = data; data = new Reading(); r.Sampled = valid || r.Distance > 0;
            if (valid)
            {
                if (started)
                {
                    double dx = x - last.x, dy = y - last.y;
                    double displacement = Math.Sqrt(dx * dx + dy * dy);
                    if (displacement > r.Distance || r.Distance == 0) { r.Distance = displacement; r.Dx = dx; r.Dy = dy; }
                }
                started = true; last.x = x; last.y = y;
            }
            return r;
        }
        internal static int Cue(IntPtr cursor)
        {
            if (cursor == IntPtr.Zero) return 0;
            if (cursor == LoadCursor(IntPtr.Zero, new IntPtr(32649))) return 1;
            if (cursor == LoadCursor(IntPtr.Zero, new IntPtr(32514)) || cursor == LoadCursor(IntPtr.Zero, new IntPtr(32650))) return 2;
            return 0;
        }
        internal Reading Read(int mode)
        {
            if (mode == 8) return Drain(false, 0, 0);
            Point32 p;
            bool valid = GetPhysicalCursorPos(out p) || GetCursorPos(out p);
            Reading r = Drain(valid, p.x, p.y);
            if (mode == 0)
            {
                var info = new CursorInfo { size = Marshal.SizeOf(typeof(CursorInfo)) };
                if (GetCursorInfo(ref info)) r.Cue = Cue(info.cursor);
            }
            else if (mode == 4)
            {
                int down = GetAsyncKeyState(1) < 0 ? 1 : GetAsyncKeyState(2) < 0 ? 2 : GetAsyncKeyState(4) < 0 ? 3 : 0;
                if (r.Button == 0 && down != held) r.Button = down;
                held = down;
            }
            else if (mode == 5)
            {
                var b = Forms.Screen.FromPoint(new System.Drawing.Point(p.x, p.y)).Bounds;
                r.X = (p.x - b.Left) / (double)Math.Max(1, b.Width - 1); r.Y = (p.y - b.Top) / (double)Math.Max(1, b.Height - 1);
            }
            else if (mode == 7) r.Foreground = GetForegroundWindow();
            return r;
        }
        public void Dispose()
        {
            EnableTyping(false); Enable(false);
            if (source != null && !source.IsDisposed) source.RemoveHook(Hook);
            Marshal.FreeHGlobal(buffer);
        }
    }
}
