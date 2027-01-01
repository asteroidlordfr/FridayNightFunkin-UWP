using System;
using System.Collections.Generic;
using System.Linq;

namespace FNF
{
    public static class NoteColors
    {
        public static int[] Values = new int[12];

        public static void Load(int[] saved) { if (saved != null && saved.Length == 12) Values = saved; }

        private static bool Changed(int dir) { return Values[dir * 3] != 0 || Values[dir * 3 + 1] != 0 || Values[dir * 3 + 2] != 0; }

        private static int DirOf(string name)
        {
            if (name.Contains("purple") || name.Contains("pruple") || name.Contains("left")) return 0;
            if (name.Contains("blue") || name.Contains("down")) return 1;
            if (name.Contains("green") || name.Contains("up")) return 2;
            return name.Contains("red") || name.Contains("right") ? 3 : -1;
        }

        public static void PaintSheet(string sheet, byte[] pixels, int width, int height)
        {
            if (Values.All(v => v == 0)) return;
            if (sheet == "NOTE_assets" || sheet == "noteSplashes")
            {
                var done = new HashSet<string>();
                foreach (var f in Assets.ParseSparrow(Platform.I.ReadText("assets/images/" + sheet + ".xml")))
                    if (done.Add(f.X + "," + f.Y)) Paint(pixels, width, height, f.X, f.Y, f.W, f.H, DirOf(f.Name));
            }
            else if (sheet == "weeb/pixelUI/arrows-pixels")
                for (int i = 0; i < 4; i++) Paint(pixels, width, height, i * 17, 17, 17, height - 17, i);
            else if (sheet == "weeb/pixelUI/arrowEndsNew")
                for (int i = 0; i < 4; i++) Paint(pixels, width, height, i * 18, 0, 18, height, i);
        }

        public static void Paint(byte[] pixels, int width, int height, int x, int y, int w, int h, int dir)
        {
            if (dir < 0 || !Changed(dir)) return;
            float hue = Values[dir * 3] / 60f, sat = Values[dir * 3 + 1] / 100f, light = 1 + Values[dir * 3 + 2] / 100f;
            for (int row = y; row < Math.Min(height, y + h); row++)
                for (int i = (row * width + x) * 4, end = (row * width + Math.Min(width, x + w)) * 4; i < end; i += 4)
                    if (pixels[i + 3] != 0) Shift(pixels, i, hue, sat, light);
        }

        private static void Shift(byte[] p, int i, float hue, float sat, float light)
        {
            float a = p[i + 3], r = p[i] / a, g = p[i + 1] / a, b = p[i + 2] / a;
            float max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b)), d = max - min;
            float s = max <= 0 ? 0 : d / max, h = 0;
            if (d > 0) h = max == r ? (g - b) / d : max == g ? 2 + (b - r) / d : 4 + (r - g) / d;
            if (s > 0.03f) s = Math.Max(0, Math.Min(1, s + sat));
            float v = Math.Min(1, max * light);
            h = (h + hue + 12) % 6;
            p[i] = Channel(5, h, s, v, a);
            p[i + 1] = Channel(3, h, s, v, a);
            p[i + 2] = Channel(1, h, s, v, a);
        }

        private static byte Channel(int n, float h, float s, float v, float a)
        {
            float k = (n + h) % 6;
            return (byte)((v - v * s * Math.Max(0, Math.Min(1, Math.Min(k, 4 - k)))) * a + 0.5f);
        }
    }

    public class ColorsPage : OptionsPage
    {
        private const uint Yellow = 0xfafd6d;
        private static readonly string[] Frames = { "purple instance", "blue instance", "green instance", "red instance" }, Titles = { "HUE", "SATURATION", "BRIGHTNESS" };
        private static readonly int[] Limits = { 180, 100, 100 };

        private readonly byte[][] original = new byte[4][];
        private readonly Frame[] frames = new Frame[4];
        private readonly Sprite[] notes = new Sprite[4];
        private readonly Tex[] textures = new Tex[4];
        private readonly Text[] titles = new Text[3];
        private readonly Text[] numbers = new Text[12];
        private Alphabet reset;
        private Text help;
        private int column;
        private bool editing;
        private float held;

        public ColorsPage(OptionsState owner) : base(owner) { }

        public void Read()
        {
            int w, h;
            var sheet = Platform.I.DecodeImage("assets/images/NOTE_assets.png", out w, out h);
            var all = Assets.ParseSparrow(Platform.I.ReadText("assets/images/NOTE_assets.xml"));
            for (int i = 0; i < 4; i++)
            {
                var f = frames[i] = all.First(x => x.Name.StartsWith(Frames[i], StringComparison.Ordinal));
                original[i] = new byte[f.W * f.H * 4];
                for (int y = 0; y < f.H; y++) Array.Copy(sheet, ((f.Y + y) * w + f.X) * 4, original[i], y * f.W * 4, f.W * 4);
            }
        }

        private byte[] Painted(int i)
        {
            var p = (byte[])original[i].Clone();
            NoteColors.Paint(p, frames[i].W, frames[i].H, 0, 0, frames[i].W, frames[i].H, i);
            return p;
        }

        public override void Create()
        {
            for (int i = 0; i < 4; i++)
            {
                textures[i] = Assets.Add("notecolor" + i, Painted(i), frames[i].W, frames[i].H);
                notes[i] = new Sprite(170, 95 + 130 * i, "notecolor" + i).Scroll(0).Resize(0.7f);
            }
            for (int i = 0; i < 3; i++) titles[i] = new Text(420 + 270 * i, 30, Titles[i], 32, true);
            for (int i = 0; i < 12; i++) numbers[i] = new Text(420 + 270 * (i % 3), 125 + 130 * (i / 3), "", 40, true);
            reset = new Alphabet(0, 595, "Reset");
            reset.ScreenCenterX();
            help = new Text(0, Game.Height - 32, "", 20, true);
        }

        private void Change(int by)
        {
            int at = Selected * 3 + column, limit = Limits[column];
            NoteColors.Values[at] = Math.Max(-limit, Math.Min(limit, NoteColors.Values[at] + by));
            Platform.I.Refresh(textures[Selected].Handle, Painted(Selected));
        }

        private void Edit(float dt)
        {
            int by = (Keys.Held(Key.Right) ? 1 : 0) - (Keys.Held(Key.Left) ? 1 : 0);
            if (by == 0) held = 0;
            else
            {
                if (held == 0) Change(by);
                held += dt;
                if (held > 0.3f) Change(by * Math.Max(1, (int)Math.Round(dt * 90)));
            }
            if (!Chosen && !Keys.Pressed(Key.Back)) return;
            editing = false;
            Assets.Play("confirmMenu", 0.6f);
            Save.Write();
        }

        public override void Update(float dt, bool active)
        {
            reset.Update(dt);
            help.Value = editing ? "Left and right change the value, A saves it" : "Pick a value and press A to change it";
            help.ScreenCenterX();
            if (!active) return;
            if (editing) { Edit(dt); return; }
            if (Keys.Pressed(Key.Back)) { Owner.ShowMain(); return; }
            Selected = Step(Selected, 5);
            int side = (Keys.Pressed(Key.Right) ? 1 : 0) - (Keys.Pressed(Key.Left) ? 1 : 0);
            if (side != 0 && Selected < 4) { column = (column + side + 3) % 3; Assets.Play("scrollMenu", 0.4f); }
            if (!Chosen) return;
            Util.MenuRumble();
            if (Selected < 4) { editing = true; held = 0; Assets.Play("scrollMenu"); return; }
            NoteColors.Values = new int[12];
            for (int i = 0; i < 4; i++) Platform.I.Refresh(textures[i].Handle, Painted(i));
            Assets.Play("confirmMenu", 0.6f);
            Save.Write();
        }

        public override void Draw(Camera cam)
        {
            foreach (var t in titles) t.Draw(cam);
            for (int i = 0; i < 4; i++)
            {
                notes[i].Alpha = i == Selected ? 1 : 0.6f;
                notes[i].Draw(cam);
            }
            for (int i = 0; i < 12; i++)
            {
                bool on = i / 3 == Selected && i % 3 == column;
                numbers[i].Value = on && editing ? "< " + NoteColors.Values[i] + " >" : NoteColors.Values[i].ToString();
                numbers[i].Alpha = on ? 1 : 0.6f;
                numbers[i].Color = on ? Yellow : 0xFFFFFF;
                numbers[i].Draw(cam);
            }
            reset.Alpha = Selected == 4 ? 1 : 0.6f;
            reset.Draw(cam);
            help.Draw(cam);
        }
    }
}
