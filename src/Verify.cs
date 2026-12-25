using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Drawing;
using System.Drawing.Imaging;
using Ember;
class Verify
{
    [StructLayout(LayoutKind.Sequential)] struct Info { public int icon, x, y; public IntPtr mask, color; }
    [DllImport("user32.dll")] static extern bool GetIconInfo(IntPtr h, out Info info);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr LoadImage(IntPtr app, string file, int type, int w, int h, int flags);
    [DllImport("user32.dll")] static extern bool DrawIconEx(IntPtr dc, int x, int y, IntPtr cursor, int w, int h, int frame, IntPtr brush, uint flags);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr bitmap);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
    [STAThread]
    static void Main(string[] args)
    {
        foreach (Role role in Enum.GetValues(typeof(Role)))
        {
            int count = (int)role < 2 ? 1 : Pointer.Frames;
            string file = role == Role.Arrow ? "Ember.cur" : role + (count == 1 ? ".cur" : ".ani");
            var h = LoadImage(IntPtr.Zero, Path.GetFullPath("../" + file), 2, 256, 256, 16);
            Console.WriteLine(file);
            var p = new Pointer(Pointer.Orange, 39, 100, 34, role);
            Info info;
            if (!GetIconInfo(h, out info)) throw new Exception("Invalid handle");
            using (var b = Image.FromHbitmap(info.color))
            {
                Console.WriteLine("Windows: {0} x {1}, hotspot ({2},{3})", b.Width, b.Height, info.x, info.y);
                if (b.Width != 256 || b.Height != 256 || info.icon != 0 || info.x != p.HotX || info.y != p.HotY) throw new Exception("Size or hotspot mismatch");
            }
            // Use a populated GDI surface. Graphics.GetHdc on a GDI+ bitmap is write-only.
            int max = 0;
            for (int frame = 0; frame < count; frame++)
            {
                p = new Pointer(Pointer.Orange, 39, 100, 34, role, frame);
                var dc = CreateCompatibleDC(IntPtr.Zero);
                IntPtr surface;
                using (var blank = new Bitmap(256, 256, PixelFormat.Format32bppArgb))
                {
                    using (var g = Graphics.FromImage(blank)) g.Clear(Color.FromArgb(26, 26, 26));
                    surface = blank.GetHbitmap();
                }
                var old = SelectObject(dc, surface);
                bool ok = DrawIconEx(dc, 0, 0, h, 0, 0, frame, IntPtr.Zero, 3);
                SelectObject(dc, old); DeleteDC(dc);
                if (!ok) throw new Exception("DrawIconEx");
                using (var b = Image.FromHbitmap(surface))
                {
                    {
                        for (int x = 0; x < 256; x++) for (int y = 0; y < 256; y++)
                            {
                                int offset = 4 * (x + 256 * y);
                                double alpha = p.Pixels[offset + 3] / 255.0;
                                Color a = b.GetPixel(x, y), c = Color.FromArgb((int)Math.Round(26 + (p.Pixels[offset + 2] - 26) * alpha), (int)Math.Round(26 + (p.Pixels[offset + 1] - 26) * alpha), (int)Math.Round(26 + (p.Pixels[offset] - 26) * alpha));
                                max = Math.Max(max, Math.Max(Math.Abs(a.R - c.R), Math.Max(Math.Abs(a.G - c.G), Math.Abs(a.B - c.B))));
                            }
                        if (max > 4) throw new Exception("Rendering mismatch on frame " + frame + ", error " + max);
                    }
                }
                DeleteObject(surface);
            }
            Console.WriteLine("Verified " + count + " frame(s), maximum color channel difference: " + max);
            DeleteObject(info.mask); DeleteObject(info.color); Native.DestroyCursor(h);
        }
    }
}
