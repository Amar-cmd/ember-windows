using System;
using System.Windows.Media;
using System.Globalization;

namespace Ember
{
    partial class Studio
    {
        sealed class Knob
        {
            public string Title, Unit;
            public int Min, Max, Value, Step;
            public Knob(string name, string unit, int min, int max, int start, int step = 1)
            {
                Title = name; Unit = unit; Min = min; Max = max; Value = start; Step = step;
            }
        }
        sealed class Effect
        {
            public string Title, Note;
            public string[] Names;
            public Color[] Paint;
            public int[] Power;
            public int Blend, Level = 75;
            public Knob[] Settings;
            public Effect(string name, string note, string names, string colors, params Knob[] knobs)
            {
                Title = name; Note = note; Names = names.Split('|'); Settings = knobs;
                Paint = Array.ConvertAll(colors.Split(' '), s => Parse(s));
                Power = Array.ConvertAll(Paint, c => 100);
            }
            public int N(int i) { return Settings[i].Value; }
            public Color At(int i) { return Mix(Colors.Black, Paint[i], Power[i] * .01); }
            public Color BlendPair(Color a, Color b, double t)
            {
                t = Clamp(t);
                if (Blend == 2) return t < .5 ? a : b;
                if (Blend != 1) return Mix(a, b, t);
                double h, s, v, j, u, w; Hsv(a, out h, out s, out v); Hsv(b, out j, out u, out w);
                if (s == 0) h = j; if (u == 0) j = h;
                return Rgb(h + ((j - h + 540) % 360 - 180) * t, s + (u - s) * t, v + (w - v) * t);
            }
            public Color Ramp(double progress)
            {
                double t = Clamp(progress) * (Paint.Length - 1);
                int i = Math.Min((int)t, Paint.Length - 2);
                return BlendPair(At(i), At(i + 1), t - i);
            }
        }
        static double Clamp(double v) { return Math.Max(0, Math.Min(1, v)); }
        static void Hsv(Color c, out double h, out double s, out double v)
        {
            double r = c.R, g = c.G, b = c.B, m = Math.Max(r, Math.Max(g, b)), d = m - Math.Min(r, Math.Min(g, b));
            v = m / 255; s = m == 0 ? 0 : d / m;
            h = d == 0 ? 0 : ((m == r ? (g - b) / d : m == g ? 2 + (b - r) / d : 4 + (r - g) / d) * 60 + 360) % 360;
        }
        static Color Rgb(double h, double s, double v)
        {
            Func<int, byte> component = n =>
            {
                double k = (n + (h + 720) / 60) % 6;
                return (byte)Math.Round(255 * Clamp(v * (1 - s * Clamp(Math.Min(k, 4 - k)))));
            };
            return Color.FromRgb(component(5), component(3), component(1));
        }
        static Effect[] Defaults()
        {
            return new[]{
            new Effect("Cursor cues","Follow the pointer state.","Arrow|Link|Loading","FF713C 44DEDF BD92FF",
                new Knob("Transition"," ms",0,1500,90,10)),
            new Effect("Focus timer","A timed shift through five colors.","Start|25%|Half|75%|Done","6578FF C985F0 FFAD45 F3D566 54DEAA",
                new Knob("Duration"," min",1,180,25),new Knob("Progress curve","%",30,250,100)),
            new Effect("Mouse motion","Faster movement, brighter colors.","Rest|Slow|Cruise|Brisk|Fast","3051FA 14D9EF 42F692 FFA12C FF3079",
                new Knob("Full speed"," u/s",50,4000,750,10),new Knob("Hold"," ms",0,1000,100,10),new Knob("Fade back"," ms",50,3000,520,10)),
            new Effect("Compass","Swipe to blend directions.","Rest|Right|Down|Left|Up","293353 FFC043 FF4A65 8E5CFF 42EBDD",
                new Knob("Rotation","°",-180,180,0),new Knob("Min. speed"," u/s",5,500,40,5),new Knob("Afterglow"," ms",50,3000,650,10)),
            new Effect("Click echo","One color per click type.","Rest|Left|Right|Middle|Double","15366F FA9F24 46E0D5 E44AAF FFE48C",
                new Knob("Hold"," ms",20,1000,130,10),new Knob("Decay"," ms",50,3000,700,10),new Knob("Double click"," ms",100,650,330,10)),
            new Effect("Screen map","Blend the corners and center.","Top L|Top R|Center|Low L|Low R","1AE4FF 8757FF FFC05C 25E399 FF457B",
                new Knob("Center reach","%",10,100,58),new Knob("Edge inset","%",0,40,8),new Knob("Glide"," ms",0,1500,100,10)),
            new Effect("Scroll tide","Follow the scroll direction.","Down +|Down|Rest|Up|Up +","EA305B FF9155 24264F 46EDC3 6E80FF",
                new Knob("Gain per notch","%",5,100,34),new Knob("Return"," ms",80,3000,800,10)),
            new Effect("Window hop","Shift colors as you switch apps.","First|Second|Third|Fourth|Fifth","FF7341 E950BE 9B6AFF 3AC7FD 78E99B",
                new Knob("Crossfade"," ms",0,2500,470,10),new Knob("Settle time"," ms",0,1000,100,10),new Knob("Step size","",1,4,1)),
            new Effect("Key pulse","Type anywhere to cycle colors.","Idle|Tap 1|Tap 2|Tap 3|Tap 4","15172E 39E6CE 51AAFF A682FF FF7893",
                new Knob("Keys per color","",1,12,1),new Knob("Hold"," ms",0,1200,130,10),new Knob("Fade"," ms",60,3000,480,10)),
            new Effect("Audio sync","Follows your default audio output.","Silent|Soft|Mid|Loud|Beat","10142B 21AACF 48E6B2 FFB943 FF536E",
                new Knob("Gain"," dB",-18,30,3),new Knob("Beat boost","%",0,100,75),new Knob("Release"," ms",60,1500,260,10))
        };
        }
        readonly Effect[] effects = Defaults();
        Effect Fx { get { return effects[mode]; } }
        sealed class Live
        {
            int tapIndex, inGroup;
            double mean, previousPeak, accent, lastBeat = -1;
            public double Level;
            public bool Beat;
            double energy, hold, angle, lastClick = -10, changed, settling;
            int btn, click, windowSlot, oldCue;
            IntPtr foreground, candidate;
            Color origin, last;
            bool initialized;
            public string Label;
            public double Meter;
            public Color Compute(int mode, Effect f, Reading r, double dt, double now)
            {
                dt = Math.Max(.001, dt);
                double speed = r.Distance / dt;
                Meter = 0;
                Color raw = f.At(0);
                switch (mode)
                {
                    case 0:
                        if (oldCue != r.Cue) { oldCue = r.Cue; changed = now; origin = last; }
                        raw = f.At(r.Cue); Label = f.Names[r.Cue]; Meter = r.Cue / 2.0;
                        if (initialized && origin.A > 0 && f.N(0) > 0 && now - changed < f.N(0) * .001) raw = f.BlendPair(origin, raw, (now - changed) * 1000 / f.N(0));
                        break;
                    case 1:
                        double duration = f.N(0) * 60;
                        Meter = Clamp(now / duration); raw = f.Ramp(Math.Pow(Meter, f.N(1) * .01));
                        Label = Meter >= 1 ? "Session complete" : TimeSpan.FromSeconds(Math.Ceiling(duration * (1 - Meter))).ToString(@"hh\:mm\:ss") + " remaining";
                        break;
                    case 2:
                        double target = Clamp(speed / f.N(0));
                        if (r.Distance > 0) target = Math.Max(.08, Math.Pow(target, .75));
                        if (target >= energy) { energy = target; hold = f.N(1) * .001; }
                        else if (hold > 0) hold -= dt;
                        else energy = Math.Max(target, energy - dt * 1000 / f.N(2));
                        Meter = energy; raw = f.Ramp(Meter);
                        Label = !r.Sampled ? "Waiting for mouse input" : speed > 0 ? f.Names[Math.Max(1, (int)Math.Round(energy * 4))] + "  ·  " + Math.Round(speed) + " units/s" :
                          energy <= 0 ? "Rest  ·  0 units/s" : (hold > 0 ? "Holding" : "Fading") + "  ·  " + Math.Round(energy * 100) + "%";
                        break;
                    case 3:
                        if (speed >= f.N(1) && (r.Dx != 0 || r.Dy != 0))
                        {
                            angle = ((Math.Atan2(r.Dy, r.Dx) / Math.PI + f.N(0) / 180.0) * 2 + 8) % 4; energy = 1;
                        }
                        else energy = Math.Max(0, energy - dt * 1000 / f.N(2));
                        int sector = (int)angle;
                        Color compass = f.BlendPair(f.At(1 + sector), f.At(1 + (sector + 1) % 4), angle - sector);
                        raw = f.BlendPair(f.At(0), compass, energy); Meter = energy;
                        Label = energy <= 0 ? "Rest" : f.Names[1 + (int)Math.Round(angle) % 4] + "  ·  " + Math.Round(90 * angle) % 360 + "°";
                        break;
                    case 4:
                        if (r.Button > 0)
                        {
                            bool twice = btn == r.Button && now - lastClick <= f.N(2) * .001;
                            click = twice ? 4 : r.Button; btn = r.Button; lastClick = twice ? -10 : now;
                            energy = 1; hold = f.N(0) * .001;
                        }
                        else if (hold > 0) hold -= dt;
                        else energy = Math.Max(0, energy - dt * 1000 / f.N(1));
                        Meter = energy; raw = f.BlendPair(f.At(0), f.At(click), energy);
                        Label = f.Names[energy <= 0 ? 0 : click]; break;
                    case 5:
                        double inset = f.N(1) * .01;
                        double x = Clamp((r.X - inset) / (1 - 2 * inset)), y = Clamp((r.Y - inset) / (1 - 2 * inset));
                        var top = f.BlendPair(f.At(0), f.At(1), x); var bottom = f.BlendPair(f.At(3), f.At(4), x);
                        Meter = Clamp(1 - Math.Sqrt((x - .5) * (x - .5) + (y - .5) * (y - .5)) * 200 / f.N(0));
                        raw = f.BlendPair(f.BlendPair(top, bottom, y), f.At(2), Meter * Meter * (3 - 2 * Meter));
                        if (initialized && f.N(2) > 0) raw = f.BlendPair(last, raw, 1 - Math.Exp(-dt * 3000 / f.N(2)));
                        Label = "X " + Math.Round(100 * x) + "%   Y " + Math.Round(100 * y) + "%"; break;
                    case 6:
                        if (r.Wheel != 0) energy = Math.Sign(r.Wheel) * Clamp((Math.Sign(energy) == Math.Sign(r.Wheel) ? Math.Abs(energy) : 0) + Math.Abs(r.Wheel) * f.N(0) * .01);
                        else energy = Math.Sign(energy) * Math.Max(0, Math.Abs(energy) - dt * 1000 / f.N(1));
                        Meter = .5 + energy * .5; raw = f.Ramp(Meter);
                        Label = energy == 0 ? "At rest" : (energy > 0 ? "Up" : "Down") + "  ·  " + Math.Round(Math.Abs(energy) * 100) + "%"; break;
                    case 7:
                        if (foreground == IntPtr.Zero) foreground = r.Foreground;
                        if (candidate != r.Foreground) { settling = now; candidate = r.Foreground; }
                        if (candidate != IntPtr.Zero && foreground != candidate && now - settling >= f.N(1) * .001)
                        {
                            foreground = candidate; windowSlot = (windowSlot + f.N(2)) % 5; changed = now; origin = last;
                        }
                        raw = f.At(windowSlot); Meter = windowSlot / 4.0; Label = "Window color " + (windowSlot + 1) + " of 5";
                        if (initialized && origin.A > 0 && f.N(0) > 0 && now - changed < f.N(0) * .001) raw = f.BlendPair(origin, raw, (now - changed) * 1000 / f.N(0)); break;
                    case 8:
                        if (r.Presses > 0)
                        {
                            int next = inGroup + r.Presses;
                            tapIndex = (tapIndex + (next - 1) / f.N(0)) % 4;
                            inGroup = 1 + (next - 1) % f.N(0);
                            energy = 1;
                            hold = f.N(1) * .001;
                        }
                        else
                        {
                            double fade = Math.Max(0, dt - hold);
                            hold = Math.Max(0, hold - dt);
                            energy = Math.Max(0, energy - fade * 1000 / f.N(2));
                        }
                        Meter = energy;
                        raw = f.BlendPair(f.At(0), f.At(tapIndex + 1), energy);
                        Label = r.Unavailable ? "Keyboard input unavailable" :
                            energy > 0 ? f.Names[tapIndex + 1] : "Ready to type";
                        break;
                    case 9:
                        // Detect a rising transient relative to the recent envelope, with
                        // a minimum gap so a sustained sound cannot repeatedly fire.
                        double peak = r.Unavailable ? 0 : r.Peak * Math.Pow(10, f.N(0) / 20.0);
                        if (peak < .002) peak = 0;
                        double release = dt * 1000 / f.N(2);
                        bool onset = peak > .04 && peak > mean * 1.25 + .015 &&
                            peak - previousPeak > Math.Max(.022, mean * .2) && now - lastBeat >= .145;
                        if (onset)
                        {
                            lastBeat = now;
                            accent = f.N(1) * .01;
                        }
                        else accent = Math.Max(0, accent - release * 1.6);
                        Beat = now - lastBeat < .11 && accent > 0;
                        mean += (peak - mean) * (1 - Math.Exp(-dt / .23));
                        previousPeak = peak;
                        Level = Math.Max(Math.Sqrt(Clamp(peak)), Level - release);
                        Meter = Level;
                        double position = Level * (1 - .25 * f.N(1) * .01);
                        raw = f.Ramp(Clamp(position + accent * (1 - position)));
                        Label = r.Unavailable ? "No playback device" : Level <= 0 ? "Waiting for playback" :
                            (Beat ? "Beat" : "Output") + "   ·   " +
                            (r.Peak <= .0001 ? "−∞" : Math.Round(20 * Math.Log10(r.Peak)).ToString("0")) + " dBFS";
                        break;
                }
                last = raw; initialized = true; return raw;
            }
        }
    }
}
