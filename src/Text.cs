using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace FNF
{
    public class Text : IThing
    {
        private class Glyph { public int X, Y, W, H, OffX, OffY, Advance; }
        private class Font { public int Size, Line; public Dictionary<char, Glyph> Glyphs = new Dictionary<char, Glyph>(); public Tex Tex; }
        private static readonly Dictionary<string, Font> fonts = new Dictionary<string, Font>();

        public float X, Y, Size, Alpha = 1;
        public uint Color = 0xFFFFFF;
        public string Value = "";
        public bool Center, Visible = true;
        private readonly Font font;

        public Text(float x, float y, string value, float size, bool outline = false) : this(x, y, value, size, outline ? "vcr-outline" : "vcr") { }

        public Text(float x, float y, string value, float size, string name)
        {
            X = x; Y = y; Value = value; Size = size;
            if (name.StartsWith("vcr") && name != "vcr-outline") name = "vcr";
            if (!fonts.TryGetValue(name, out font) && !name.StartsWith("vcr") && name != "pixel") font = Load(name);
            if (font == null && !fonts.TryGetValue(name, out font))
            {
                font = new Font { Tex = Assets.Image("gen/" + name) };
                foreach (var line in Assets.Lines("assets/images/gen/" + name + ".txt"))
                {
                    var n = line.Split(' ').Select(s => int.Parse(s, CultureInfo.InvariantCulture)).ToArray();
                    if (n.Length == 2) { font.Size = n[0]; font.Line = n[1]; }
                    else font.Glyphs[(char)n[0]] = new Glyph { X = n[1], Y = n[2], W = n[3], H = n[4], OffX = n[5], OffY = n[6], Advance = n[7] };
                }
                fonts[name] = font;
            }
        }

        public static void Reset()
        {
            TrueType.Reset();
            foreach (var n in fonts.Keys.Where(k => !k.StartsWith("vcr") && k != "pixel").ToList()) fonts.Remove(n);
        }

        private static Font Load(string name)
        {
            Font f = null;
            try
            {
                var t = TrueType.Named(name);
                if (t != null)
                {
                    f = new Font { Size = 64, Line = t.Line, Tex = new Tex { Handle = Platform.I.Upload(t.Pixels, t.Width, t.Height), Width = t.Width, Height = t.Height } };
                    foreach (var g in t.Glyphs) f.Glyphs[g.Key] = new Glyph { X = g.Value.X, Y = g.Value.Y, W = g.Value.W, H = g.Value.H, OffX = g.Value.OffX, OffY = g.Value.OffY, Advance = g.Value.Advance };
                }
            }
            catch (Exception e) { Platform.I.Log("Font " + name + ": " + e.Message); }
            if (f == null) new Text(0, 0, "", 1, "vcr").Lend(out f);
            return fonts[name] = f;
        }

        private void Lend(out Font f) { f = font; }

        public static string Family(string name)
        {
            if (string.IsNullOrEmpty(name) || name.StartsWith("VCR")) return "vcr";
            return name.StartsWith("Pixel Arial") ? "pixel" : name.Substring(name.LastIndexOf('/') + 1);
        }

        private float LineWidth(string s)
        {
            float w = 0;
            foreach (char c in s) { Glyph g; if (font.Glyphs.TryGetValue(c, out g)) w += g.Advance; }
            return w * Size / font.Size;
        }
        public float Width { get { return Value.Split('\n').Max(l => LineWidth(l)) + 4; } }
        public void ScreenCenterX() { X = (Game.Width - Width) / 2; }

        public string Wrap(string text, float width)
        {
            string done = "", line = "";
            foreach (var word in text.Split(' '))
            {
                string longer = line == "" ? word : line + " " + word;
                if (line != "" && LineWidth(longer) > width) { done += line + "\n"; line = word; }
                else line = longer;
            }
            return done + line;
        }

        public void Update(float dt) { }

        public void Draw(Camera cam)
        {
            if (!Visible || Alpha <= 0) return;
            float k = Size / font.Size, z = cam.Zoom, y = Y + 2, full = Width;
            float r = ((Color >> 16) & 255) / 255f * Alpha, g = ((Color >> 8) & 255) / 255f * Alpha, b = (Color & 255) / 255f * Alpha;
            foreach (var line in Value.Split('\n'))
            {
                float x = X + 2 + (Center ? (full - 4 - LineWidth(line)) / 2 : 0);
                foreach (char c in line)
                {
                    Glyph q;
                    if (!font.Glyphs.TryGetValue(c, out q)) continue;
                    if (q.W > 0)
                        Platform.I.Draw(font.Tex.Handle, (x + q.OffX * k - Game.Width / 2f) * z + Game.Width / 2f, (y + q.OffY * k - Game.Height / 2f) * z + Game.Height / 2f,
                                        k * z, k * z, q.X, q.Y, q.W, q.H, false, false, r, g, b, Alpha, true);
                    x += q.Advance * k;
                }
                y += font.Line * k;
            }
        }
    }

    public class Alphabet : IThing
    {
        private readonly List<Sprite> letters = new List<Sprite>();
        private readonly List<float> at = new List<float>();
        public float X, Y, Alpha = 1, TargetY, Indent;
        public bool IsMenuItem;
        public float Width { get; private set; }

        public Alphabet(float x, float y, string text)
        {
            X = x; Y = y;
            float pos = 0; bool space = false; Sprite last = null;
            foreach (char c in text)
            {
                if (c == ' ' || c == '-') space = true;
                char u = char.ToUpperInvariant(c);
                if (u < 'A' || u > 'Z') continue;
                if (last != null) pos += last.Width;
                if (space) { pos += 40; space = false; }
                var s = new Sprite { ScrollX = 0, ScrollY = 0 };
                s.SetAtlas(Assets.Sparrow("alphabet"));
                s.AddByPrefix("a", u + " bold", 24);
                s.Play("a");
                s.UpdateHitbox();
                letters.Add(s); at.Add(pos);
                last = s;
                Width = pos + s.Width;
            }
        }

        public void ScreenCenterX() { X = (Game.Width - Width) / 2; }

        public void Update(float dt)
        {
            if (IsMenuItem)
            {
                float k = Util.PerFrame(0.16f, dt);
                Y = Util.Lerp(Y, TargetY * 1.3f * 120 + Game.Height * 0.48f, k);
                X = Util.Lerp(X, TargetY * 20 + 90 + Indent, k);
            }
            foreach (var l in letters) l.Update(dt);
        }

        public void Draw(Camera cam)
        {
            for (int i = 0; i < letters.Count; i++) letters[i].DrawAt(cam, X + at[i], Y, Alpha);
        }
    }
}
