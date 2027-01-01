using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace FNF
{
    public class Puppet
    {
        private struct Mat
        {
            public float A, B, C, D, X, Y;
            public static readonly Mat One = new Mat { A = 1, D = 1 };
            public static Mat operator *(Mat m, Mat n)
            {
                return new Mat
                {
                    A = m.A * n.A + m.C * n.B, B = m.B * n.A + m.D * n.B, C = m.A * n.C + m.C * n.D, D = m.B * n.C + m.D * n.D,
                    X = m.A * n.X + m.C * n.Y + m.X, Y = m.B * n.X + m.D * n.Y + m.Y
                };
            }
        }

        private class Piece { public string Symbol, Bitmap, Loop; public int First; public Mat Mat; public float Alpha = 1; public bool Clip; }
        private class Key { public int Start, Length; public string Label; public List<Piece> Pieces = new List<Piece>(); }
        private class Timeline { public List<List<Key>> Layers = new List<List<Key>>(); public int Length; }
        private class Region { public int X, Y, W, H; public bool Turned; }
        private class Part { public Region Region; public Mat Mat; public float Alpha; }

        private static readonly Dictionary<string, Puppet> loaded = new Dictionary<string, Puppet>();
        private readonly string sheet, title;
        private readonly Dictionary<string, Timeline> symbols = new Dictionary<string, Timeline>();
        private readonly Dictionary<string, Region> regions = new Dictionary<string, Region>();
        private readonly Dictionary<int, List<Part>> frames = new Dictionary<int, List<Part>>();
        private readonly Timeline main;
        private const int Gap = 100000;
        private readonly List<string> order = new List<string>();
        private readonly Mat root = Mat.One;

        public static string Image(string sheet) { return sheet + "/spritemap1"; }
        public int Length { get { return main.Length; } }

        public static void Reset() { lock (loaded) loaded.Clear(); }
        public static Puppet Load(string sheet)
        {
            lock (loaded)
            {
                Puppet p;
                return loaded.TryGetValue(sheet, out p) ? p : loaded[sheet] = new Puppet(sheet);
            }
        }

        private static JToken Get(JToken j, string a, string b) { return j[a] ?? j[b]; }

        private Puppet(string sheet)
        {
            this.sheet = sheet;
            var map = JObject.Parse(Platform.I.ReadText("assets/images/" + sheet + "/spritemap1.json"));
            foreach (var s in map["ATLAS"]["SPRITES"])
            {
                var r = s["SPRITE"];
                regions[(string)r["name"]] = new Region { X = (int)r["x"], Y = (int)r["y"], W = (int)r["w"], H = (int)r["h"], Turned = (bool?)r["rotated"] ?? false };
            }
            var j = JObject.Parse(Platform.I.ReadText("assets/images/" + sheet + "/Animation.json"));
            var about = Get(j, "AN", "ANIMATION");
            main = ReadTimeline(Get(about, "TL", "TIMELINE"));
            title = (string)Get(about, "SN", "SYMBOL_name");
            var stage = Get(about, "STI", "StageInstance");
            if (stage != null) root = ReadPiece(stage).Mat;
            var library = Get(j, "SD", "SYMBOL_DICTIONARY");
            if (library == null) return;
            foreach (var s in Get(library, "S", "Symbols")) 
            {
                string name = (string)Get(s, "SN", "SYMBOL_name");
                symbols[name] = ReadTimeline(Get(s, "TL", "TIMELINE"));
                order.Add(name);
            }
        }

        private static Timeline ReadTimeline(JToken j)
        {
            var t = new Timeline();
            foreach (var l in Get(j, "L", "LAYERS"))
            {
                if (Get(l, "Clpb", "Clipped_by") != null) continue;
                var layer = new List<Key>();
                foreach (var f in Get(l, "FR", "Frames"))
                {
                    var key = new Key { Start = (int)Get(f, "I", "index"), Length = (int)Get(f, "DU", "duration"), Label = (string)Get(f, "N", "name") };
                    foreach (var e in Get(f, "E", "elements"))
                    {
                        var piece = ReadPiece(e);
                        if (piece != null) key.Pieces.Add(piece);
                    }
                    layer.Add(key);
                    t.Length = Math.Max(t.Length, key.Start + key.Length);
                }
                t.Layers.Add(layer);
            }
            return t;
        }

        private static Piece ReadPiece(JToken e)
        {
            var s = Get(e, "SI", "SYMBOL_Instance");
            var b = Get(e, "ASI", "ATLAS_SPRITE_instance");
            if (s == null && b == null) return null;
            var p = new Piece { Mat = ReadMat(Get(s ?? b, "M3D", "Matrix3D")) };
            if (s == null) { p.Bitmap = (string)Get(b, "N", "name"); return p; }
            p.Symbol = (string)Get(s, "SN", "SYMBOL_name");
            p.First = (int?)Get(s, "FF", "firstFrame") ?? 0;
            p.Loop = (string)Get(s, "LP", "loop") ?? "LP";
            p.Clip = ((string)Get(s, "ST", "symbolType") ?? "G").StartsWith("M", StringComparison.OrdinalIgnoreCase);
            var c = Get(s, "C", "color");
            if (c != null) p.Alpha = (float?)Get(c, "AM", "alphaMultiplier") ?? 1;
            return p;
        }

        private static Mat ReadMat(JToken m)
        {
            if (m == null) return Mat.One;
            if (m.Type == JTokenType.Array) return new Mat { A = (float)m[0], B = (float)m[1], C = (float)m[4], D = (float)m[5], X = (float)m[12], Y = (float)m[13] };
            return new Mat { A = (float)m["m00"], B = (float)m["m01"], C = (float)m["m10"], D = (float)m["m11"], X = (float)m["m30"], Y = (float)m["m31"] };
        }

        public bool Find(string label, out int start, out int length)
        {
            start = 0;
            length = main.Length;
            if (string.IsNullOrEmpty(label) || label == title) return true;
            var key = main.Layers.SelectMany(l => l).FirstOrDefault(k => k.Label == label);
            if (key == null)
            {
                int at = order.IndexOf(label);
                if (at < 0) return false;
                start = (at + 1) * Gap;
                length = symbols[label].Length;
                return true;
            }
            start = key.Start;
            length = key.Length;
            return true;
        }

        private void Flatten(Timeline t, int at, Mat mat, float alpha, List<Part> into)
        {
            for (int i = t.Layers.Count - 1; i >= 0; i--)
            {
                var key = t.Layers[i].FirstOrDefault(k => at >= k.Start && at < k.Start + k.Length);
                if (key == null) continue;
                foreach (var p in key.Pieces)
                {
                    var m = mat * p.Mat;
                    Region r;
                    Timeline child;
                    if (p.Bitmap != null)
                    {
                        if (!regions.TryGetValue(p.Bitmap, out r)) continue;
                        if (r.Turned) m = m * new Mat { B = -1, C = 1, Y = r.W };
                        into.Add(new Part { Region = r, Mat = m, Alpha = alpha * p.Alpha });
                    }
                    else if (symbols.TryGetValue(p.Symbol, out child) && child.Length > 0)
                    {
                        int f = p.First + (p.Clip || !p.Loop.StartsWith("S", StringComparison.OrdinalIgnoreCase) ? at - key.Start : 0);
                        f = p.Loop.StartsWith("P", StringComparison.OrdinalIgnoreCase) ? Math.Min(f, child.Length - 1) : f % child.Length;
                        Flatten(child, f, m, alpha * p.Alpha, into);
                    }
                }
            }
        }

        public void Draw(int pose, float x, float y, float scaleX, float scaleY, float r, float g, float b, float alpha, bool smooth, Tex skin = null)
        {
            List<Part> parts;
            if (!frames.TryGetValue(pose, out parts))
            {
                frames[pose] = parts = new List<Part>();
                if (pose < Gap) Flatten(main, pose, root, 1, parts);
                else Flatten(symbols[order[pose / Gap - 1]], pose % Gap, Mat.One, 1, parts);
            }
            var tex = skin ?? Assets.Image(Image(sheet));
            var world = new Mat { A = scaleX, D = scaleY, X = x, Y = y };
            foreach (var p in parts)
            {
                var m = world * p.Mat;
                float sx = (float)Math.Sqrt(m.A * m.A + m.B * m.B);
                if (sx == 0 || p.Alpha <= 0) continue;
                float sy = (m.A * m.D - m.B * m.C) / sx, turn = (float)Math.Atan2(m.B, m.A), px = m.X, py = m.Y;
                bool flip = sy < 0;
                if (flip)
                {
                    sy = -sy;
                    px += (float)Math.Sin(turn) * p.Region.H * sy;
                    py -= (float)Math.Cos(turn) * p.Region.H * sy;
                }
                int by = tex.Shrink;
                float a = alpha * p.Alpha;
                Platform.I.Draw(tex.Handle, px, py, sx * by, sy * by, p.Region.X / by, p.Region.Y / by, Math.Max(1, p.Region.W / by), Math.Max(1, p.Region.H / by),
                                false, flip, r * a, g * a, b * a, a, smooth, turn);
            }
        }
    }
}
