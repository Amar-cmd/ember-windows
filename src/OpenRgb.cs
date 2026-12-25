using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Net;
using System.Net.Sockets;
using System.Diagnostics;
using System.Windows.Media;

namespace Ember
{
    // OpenRGB network SDK, negotiated at v3 (stable controller layout).
    // No remote hosts, saved hardware modes, profiles, or controller resizing.
    internal sealed class OpenRgb : IOutput
    {
        const int Magic = 0x4247524F, Version = 3;
        internal sealed class Board
        {
            public string Name, Id;
            public int Count, Index, Mode;
            public byte[] Colors, Original;
        }
        TcpClient client; BinaryReader reader; BinaryWriter writer; Board active;
        internal OpenRgb(int port)
        {
            client = new TcpClient(AddressFamily.InterNetwork) { ReceiveTimeout = 1100, SendTimeout = 650, NoDelay = true };
            try
            {
                var connection = client.ConnectAsync(IPAddress.Loopback, port);
                if (!connection.Wait(650)) throw new TimeoutException("Local OpenRGB server unavailable.");
                var s = client.GetStream(); reader = new BinaryReader(s); writer = new BinaryWriter(s);
                if (BitConverter.ToInt32(Request(0, 40, BitConverter.GetBytes(Version)), 0) < Version)
                    throw new IOException("OpenRGB SDK v3 or later is required.");
                SendPacket(0, 50, Encoding.ASCII.GetBytes("Ember 4\0"));
            }
            catch { client.Close(); throw; }
        }
        void SendPacket(int id, int packet, byte[] payload)
        {
            writer.Write(Magic); writer.Write(id); writer.Write(packet); writer.Write(payload.Length); writer.Write(payload); writer.Flush();
        }
        static byte[] Read(BinaryReader r, int count)
        {
            if (count < 0 || count > 4194304) throw new InvalidDataException("Invalid OpenRGB packet size.");
            var b = r.ReadBytes(count); if (b.Length != count) throw new EndOfStreamException(); return b;
        }
        byte[] Request(int index, int packet, byte[] payload)
        {
            SendPacket(index, packet, payload);
            if (reader.ReadInt32() != Magic || reader.ReadInt32() != index || reader.ReadInt32() != packet)
                throw new IOException("OpenRGB device list changed. Rescan to reconnect.");
            return Read(reader, reader.ReadInt32());
        }
        static string Text(BinaryReader r) { return Encoding.UTF8.GetString(Read(r, r.ReadUInt16())).TrimEnd('\0'); }
        internal static Board Parse(byte[] bytes, int index)
        {
            using (var r = new BinaryReader(new MemoryStream(bytes)))
            {
                if (r.ReadInt32() != bytes.Length || r.ReadInt32() != 5) return null;
                string name = Text(r), vendor = Text(r); Text(r); Text(r); string serial = Text(r), location = Text(r);
                int modes = r.ReadUInt16(), mode = r.ReadInt32();
                if (modes > 512 || mode < 0 || mode >= modes) return null;
                byte[] original = null; bool direct = false;
                for (int j = 0; j < modes; j++)
                {
                    int start = (int)r.BaseStream.Position;
                    string title = Text(r).ToLowerInvariant();
                    if (title == "direct" || title == "custom" || title == "per-key" || title == "static per key") direct = true;
                    Read(r, 48); Read(r, 4 * r.ReadUInt16());
                    if (j == mode)
                    {
                        original = new byte[(int)r.BaseStream.Position - start];
                        Buffer.BlockCopy(bytes, start, original, 0, original.Length);
                    }
                }
                int zones = r.ReadUInt16(); if (zones > 4096 || !direct) return null;
                for (int j = 0; j < zones; j++) { Text(r); Read(r, 16); Read(r, r.ReadUInt16()); }
                int n = r.ReadUInt16(); if (n < 1 || n > 8192) return null;
                for (int j = 0; j < n; j++) { Text(r); r.ReadInt32(); }
                if (r.ReadUInt16() != n) return null;
                var colors = Read(r, 4 * n);
                if (r.BaseStream.Position != bytes.Length) return null;
                return new Board
                {
                    Index = index,
                    Name = name,
                    Id = String.Join("|", index.ToString(), vendor, name, location, serial, n.ToString()),
                    Count = n,
                    Mode = mode,
                    Original = original,
                    Colors = colors
                };
            }
        }
        Board Get(int index) { return Parse(Request(index, 1, BitConverter.GetBytes(Version)), index); }
        internal List<Target> Discover(int port)
        {
            int n = BitConverter.ToInt32(Request(0, 0, new byte[0]), 0);
            if (n < 0 || n > 128) throw new IOException("Unexpected OpenRGB device count.");
            var list = new List<Target>();
            for (int i = 0; i < n; i++)
            {
                var d = Get(i); if (d == null) continue;
                list.Add(new Target("OpenRGB", d.Name, d.Id, d.Count, delegate
                {
                    var sdk = new OpenRgb(port);
                    try
                    {
                        var now = sdk.Get(d.Index);
                        if (now == null || now.Id != d.Id) throw new IOException("Keyboard changed. Rescan to connect.");
                        sdk.Check(); sdk.SendPacket(now.Index, 1100, new byte[0]); sdk.active = now; return sdk;
                    }
                    catch { sdk.Dispose(); throw; }
                }));
            }
            return list;
        }
        public static List<Target> Find()
        {
            var running = Process.GetProcessesByName("OpenRGB"); foreach (var p in running) p.Dispose();
            if (running.Length == 0) throw new InvalidOperationException("Local SDK not running");
            using (var sdk = new OpenRgb(6742)) return sdk.Discover(6742);
        }
        void Check()
        {
            if (client.Client.Poll(0, SelectMode.SelectRead)) throw new IOException("OpenRGB disconnected or devices changed. Rescan to reconnect.");
        }
        void Colors(byte[] b)
        {
            using (var stream = new MemoryStream()) using (var w = new BinaryWriter(stream))
            {
                w.Write(b.Length + 6); w.Write((ushort)active.Count); w.Write(b); SendPacket(active.Index, 1050, stream.ToArray());
            }
        }
        public int Interval { get { return 40; } }
        public string Pause { get { Check(); return ""; } }
        public void Send(Color color)
        {
            Check(); byte[] bytes = new byte[active.Count * 4];
            for (int i = 0; i < bytes.Length; i += 4) { bytes[i] = color.R; bytes[i + 1] = color.G; bytes[i + 2] = color.B; }
            Colors(bytes);
        }
        public void Dispose()
        {
            if (client == null) return;
            try
            {
                if (active != null)
                {
                    Check(); Colors(active.Colors);
                    using (var stream = new MemoryStream()) using (var w = new BinaryWriter(stream))
                    {
                        w.Write(active.Original.Length + 8); w.Write(active.Mode); w.Write(active.Original);
                        SendPacket(active.Index, 1101, stream.ToArray());
                    }
                }
            }
            finally { client.Close(); client = null; active = null; }
        }
    }
}
