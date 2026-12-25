using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Runtime.InteropServices;
using System.ComponentModel;

namespace Ember
{
    public enum Role { Arrow, Link, Busy, Working }
    public sealed class Pointer
    {
        // Two rounded contours in reference coordinates. The click is at the leading edge.
        static readonly Geometry outer = Geometry.Parse(
            "M 92.50,108.17 C 92.43,104.07 95.91,101.54 99.95,102.82 " +
            "L 122.04,110.41 C 126.85,112.00 127.01,118.60 122.57,120.69 " +
            "L 114.03,124.84 L 109.93,134.03 C 107.90,138.48 101.51,138.01 100.06,133.35 " +
            "L 92.80,110.07 Q 92.48,109.12 92.50,108.17 Z");
        static readonly Geometry inner = Geometry.Parse(
            "M 96.02,108.95 C 95.41,106.75 96.67,105.42 98.90,106.08 " +
            "L 120.87,113.63 C 122.82,114.27 122.82,116.90 120.99,117.73 " +
            "L 112.45,121.81 Q 111.47,122.22 111.04,123.12 L 106.98,132.34 " +
            "C 106.31,134.10 104.03,133.98 103.50,132.41 Z");
        // Measured radial falloff, in 5 px steps.
        static readonly double[] falloff = { 90, 89.35, 87.4, 84.1, 80.51, 75.3, 69.59, 63.36, 56.4, 48.89, 41.94, 35.38, 29.16, 22.88, 18.10, 13.51, 10.43, 7.19, 4.71, 3.82, 2.47, 1.5, .75, .3, 0 };
        public readonly int N, HotX, HotY;
        public readonly byte[] Pixels;
        public readonly BitmapSource Image;
        public static Color Orange = Color.FromRgb(255, 84, 0);
        public static Color Background = Color.FromRgb(26, 26, 26);
        static readonly Geometry hand = Geometry.Parse(
            "M10.8 17.8 L10.8 5 C10.8 .8 16.7 .8 16.7 5 L16.7 12.8 " +
            "C16.7 9.5 21.8 9.5 21.8 13.2 L21.8 14 C22.1 11.1 26.8 11.3 26.8 14.7 L26.8 16.2 " +
            "C27.7 13.5 31.6 14.4 31.6 17.3 L31.6 21.6 C31.4 26.2 29.8 27.5 29.1 30.4 " +
            "Q28.8 32.1 26.7 32.1 L13.9 32.1 Q12.4 32.1 11.7 30.6 Q10.7 28.4 8.7 26.4 " +
            "L3.3 20.7 C.6 17.2 4.6 13.3 7.7 15.7 L10.8 18.4 Z");
        static readonly Geometry creases = Geometry.Parse("M16.8 12 L16.8 16 M21.8 13 L21.8 16.8 M26.8 14.9 L26.8 18.2");
        static Geometry Stroke(Geometry g, double width)
        {
            var pen = new Pen(Brushes.White, width) { LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
            return g.GetWidenedPathGeometry(pen, .01, ToleranceType.Absolute);
        }
        public const int Frames = 18;
        public Pointer(Color color, int intensity, int spread, int size, Role role = Role.Arrow, int frame = 0)
        {
            double scale = size / 34.0;
            N = intensity == 0 ? ((size + 11) / 8) * 8 : 256;
            double cx = N / 2 + 0.5, cy = cx;
            if (intensity == 0 && role == Role.Arrow) { cx -= 5 * scale; cy -= 4.5 * scale; }
            double tx = cx - 104.5 * scale, ty = cy - 115.5 * scale;
            HotX = (int)Math.Floor(tx + 94.55 * scale); HotY = (int)Math.Floor(ty + 104.55 * scale);
            Pixels = new byte[N * N * 4];
            if (intensity > 0)
            {
                for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
                    {
                        double dx = x + .5 - cx, dy = y + .5 - cy;
                        double u = Math.Sqrt(dx * dx + dy * dy) * 20 / spread;
                        int i = (int)u;
                        if (i >= falloff.Length - 1) continue;
                        double a = (falloff[i] + (u - i) * (falloff[i + 1] - falloff[i])) / 90;
                        int pos = 4 * (x + y * N);
                        Pixels[pos] = (byte)color.B; Pixels[pos + 1] = color.G; Pixels[pos + 2] = color.R;
                        Pixels[pos + 3] = (byte)Math.Round(2.55 * intensity * a);
                    }
            }
            double ox = N / 2.0 - 17 * scale;
            if (role == Role.Link)
            {
                HotX = (int)(ox + 13.75 * scale); HotY = (int)(ox + 2.7 * scale);
                Draw(Stroke(hand, 6.1), ox, ox, scale, 226, .87);
                Draw(Stroke(hand, 3.5), ox, ox, scale, 206, 1);
                Draw(hand, ox, ox, scale, 8, 1);
                Draw(Stroke(creases, 1.45), ox, ox, scale, 206, 1);
            }
            else if (role == Role.Busy)
            {
                HotX = HotY = N / 2;
                Ring(color, frame, ox, ox, scale);
            }
            else
            {
                if (role == Role.Working)
                {
                    scale *= .77;
                    tx = ox - 92.4 * scale; ty = ox - 102.4 * scale;
                    HotX = (int)(tx + 94.55 * scale); HotY = (int)(ty + 104.55 * scale);
                }
                Draw(outer, tx, ty, scale, 255, .8);
                Draw(inner.GetWidenedPathGeometry(new Pen(Brushes.White, 3.6), .01, ToleranceType.Absolute), tx, ty, scale, 206, 1);
                Draw(inner, tx, ty, scale, 8, 1);
                if (role == Role.Working)
                {
                    double r = size * .49 / 34;
                    Ring(color, frame, ox + size * .51, ox + size * .51, r);
                }
            }
            Image = BitmapSource.Create(N, N, 96, 96, PixelFormats.Bgra32, null, Pixels, 4 * N);
            Image.Freeze();
        }
        void Ring(Color color, int frame, double x, double y, double scale)
        {
            var circle = new EllipseGeometry(new Point(17, 17), 11.55, 11.55);
            Draw(Stroke(circle, 10.1), x, y, scale, 221, .98);
            Draw(Stroke(circle, 5.55), x, y, scale, 8, 1);
            double angle = (frame * 2.0 / Frames - .5) * Math.PI;
            Func<double, Point> pt = t => new Point(17 + 11.55 * Math.Cos(t), 17 + 11.55 * Math.Sin(t));
            var part = new PathFigure { StartPoint = pt(angle - 2.1), IsClosed = false };
            part.Segments.Add(new ArcSegment(pt(angle), new Size(11.55, 11.55), 0, false, SweepDirection.Clockwise, true));
            Draw(Stroke(new PathGeometry(new[] { part }), 3.4), x, y, scale, 0, 1, color);
            Draw(new EllipseGeometry(pt(angle), 1.72, 1.72), x, y, scale, 248, 1);
        }
        void Draw(Geometry path, double tx, double ty, double scale, int shade, double opacity, Color? tint = null)
        {
            const int s = 8;
            Rect bounds = path.Bounds;
            int x0 = Math.Max(0, (int)(tx + bounds.Left * scale) - 1), y0 = Math.Max(0, (int)(ty + bounds.Top * scale) - 1);
            int w = Math.Min(N - x0, (int)Math.Ceiling(bounds.Width * scale) + 4), h = Math.Min(N - y0, (int)Math.Ceiling(bounds.Height * scale) + 4);
            var paint = tint.HasValue ? new int[] { tint.Value.B, tint.Value.G, tint.Value.R } : new int[] { shade, shade, shade };
            var v = new DrawingVisual();
            using (var g = v.RenderOpen())
            {
                g.PushTransform(new MatrixTransform(scale * s, 0, 0, scale * s, (tx - x0) * s, (ty - y0) * s));
                g.DrawGeometry(Brushes.White, null, path);
                g.Pop();
            }
            var bmp = new RenderTargetBitmap(w * s, h * s, 96, 96, PixelFormats.Pbgra32);
            bmp.Render(v);
            var buf = new byte[w * h * s * s * 4]; bmp.CopyPixels(buf, w * s * 4, 0);
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
                {
                    int sum = 0;
                    for (int j = 0; j < s; j++) for (int k = 0; k < s; k++)
                            sum += buf[4 * ((y * s + j) * w * s + x * s + k) + 3];
                    if (sum == 0) continue;
                    int p = ((y0 + y) * N + x0 + x) * 4;
                    double a = opacity * sum / (s * s * 255.0), b = Pixels[p + 3] / 255.0 * (1 - a);
                    for (int c = 0; c < 3; c++) Pixels[p + c] = (byte)Math.Round((a * paint[c] + b * Pixels[p + c]) / (a + b));
                    Pixels[p + 3] = (byte)Math.Round(255 * (a + b));
                }
        }
        public void Png(string file, Color? bg)
        {
            BitmapSource result = Image;
            if (bg.HasValue)
            {
                var v = new DrawingVisual(); var rect = new Rect(0, 0, N, N);
                using (var g = v.RenderOpen()) { g.DrawRectangle(new SolidColorBrush(bg.Value), null, rect); g.DrawImage(Image, rect); }
                var bitmap = new RenderTargetBitmap(N, N, 96, 96, PixelFormats.Pbgra32); bitmap.Render(v); result = bitmap;
            }
            var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(result));
            using (var output = File.Create(file)) encoder.Save(output);
        }
        public byte[] Cur(bool icon = false)
        {
            int stride = ((N + 31) / 32) * 4;
            using (var ms = new MemoryStream()) using (var w = new BinaryWriter(ms))
            {
                w.Write((ushort)0); w.Write((ushort)(icon ? 1 : 2)); w.Write((ushort)1);
                w.Write((byte)(N % 256)); w.Write((byte)(N % 256)); w.Write((ushort)0);
                w.Write((ushort)(icon ? 1 : HotX)); w.Write((ushort)(icon ? 32 : HotY));
                w.Write(40 + Pixels.Length + N * stride); w.Write(22);
                w.Write(40); w.Write(N); w.Write(2 * N); w.Write((ushort)1); w.Write((ushort)32); w.Write(0);
                w.Write(Pixels.Length); w.Write(new byte[16]);
                byte[] mask = new byte[N * stride];
                for (int y = N - 1; y >= 0; y--)
                {
                    w.Write(Pixels, y * N * 4, N * 4);
                    for (int x = 0; x < N; x++) if (Pixels[(y * N + x) * 4 + 3] == 0)
                            mask[(N - 1 - y) * stride + x / 8] |= (byte)(128 >> (x % 8));
                }
                w.Write(mask); return ms.ToArray();
            }
        }
    }
    public static class Native
    {
        [DllImport("user32.dll", SetLastError = true)] static extern IntPtr CreateIconFromResourceEx(byte[] data, int length, bool icon, uint version, int cx, int cy, uint flags);
        [DllImport("user32.dll", SetLastError = true)] static extern bool SetSystemCursor(IntPtr cursor, uint id);
        [DllImport("user32.dll", SetLastError = true)] static extern bool SystemParametersInfo(uint action, uint param, IntPtr v, uint flags);
        [DllImport("user32.dll")] public static extern bool DestroyCursor(IntPtr h);
        public static IntPtr Create(Pointer pointer)
        {
            byte[] cur = pointer.Cur(), data = new byte[cur.Length - 18];
            Array.Copy(cur, 10, data, 0, 4); Array.Copy(cur, 22, data, 4, cur.Length - 22);
            IntPtr h = CreateIconFromResourceEx(data, data.Length, false, 0x30000, pointer.N, pointer.N, 0);
            if (h == IntPtr.Zero) throw new Win32Exception();
            return h;
        }
        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr LoadImage(IntPtr mod, string path, int type, int w, int h, uint flags);
        public static IntPtr Animated(Pointer[] frames)
        {
            string temp = Path.Combine(Path.GetTempPath(), "Ember-" + Guid.NewGuid() + ".ani");
            try
            {
                File.WriteAllBytes(temp, Ani(frames));
                IntPtr h = LoadImage(IntPtr.Zero, temp, 2, frames[0].N, frames[0].N, 16);
                if (h == IntPtr.Zero) throw new Win32Exception();
                return h;
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
        public static byte[] Ani(Pointer[] frames)
        {
            using (var s = new MemoryStream()) using (var w = new BinaryWriter(s))
            {
                Action<string> tag = t => w.Write(System.Text.Encoding.ASCII.GetBytes(t));
                tag("RIFF"); w.Write(0); tag("ACON"); tag("anih"); w.Write(36); w.Write(36);
                w.Write(frames.Length); w.Write(frames.Length); w.Write(new byte[16]); w.Write(3); w.Write(1);
                tag("LIST"); long pos = s.Position; w.Write(0); tag("fram");
                foreach (Pointer f in frames) { var cur = f.Cur(); tag("icon"); w.Write(cur.Length); w.Write(cur); if (cur.Length % 2 != 0) w.Write((byte)0); }
                s.Position = pos; w.Write((int)(s.Length - pos - 4)); s.Position = 4; w.Write((int)s.Length - 8); return s.ToArray();
            }
        }
        public static void Apply(Pointer[][] set)
        {
            uint[] ids = { 32512, 32649, 32514, 32650 };
            var handles = new IntPtr[ids.Length];
            bool changed = false;
            try
            {
                for (int i = 0; i < ids.Length; i++) handles[i] = set[i].Length > 1 ? Animated(set[i]) : Create(set[i][0]);
                for (int i = 0; i < ids.Length; i++)
                {
                    IntPtr h = handles[i]; handles[i] = IntPtr.Zero;
                    if (!SetSystemCursor(h, ids[i])) throw new Win32Exception();
                    changed = true;
                }
            }
            catch { if (changed) Restore(); throw; }
            finally { foreach (var h in handles) if (h != IntPtr.Zero) DestroyCursor(h); }
        }
        public static void Restore()
        {
            if (!SystemParametersInfo(0x0057, 0, IntPtr.Zero, 0)) throw new Win32Exception();
        }
    }
}
