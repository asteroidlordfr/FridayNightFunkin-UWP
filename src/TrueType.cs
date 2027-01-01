using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace FNF
{
    public class TrueType
    {
        private struct Dot { public float X, Y; public bool On; }
        public class Glyph { public int X, Y, W, H, OffX, OffY, Advance; }

        private const int Fine = 4;
        private readonly byte[] data;
        private readonly Dictionary<string, int> tables = new Dictionary<string, int>();
        private readonly int units, longLoca, wide, map;

        public readonly Dictionary<char, Glyph> Glyphs = new Dictionary<char, Glyph>();
        public readonly List<string> Names = new List<string>();
        public int Width, Height, Line;
        public byte[] Pixels;

        private int U8(int at) { return data[at]; }
        private int U16(int at) { return data[at] << 8 | data[at + 1]; }
        private int S16(int at) { return (short)U16(at); }
        private int U32(int at) { return U16(at) << 16 | U16(at + 2); }

        public TrueType(byte[] file)
        {
            data = file;
            int count = U16(4);
            for (int i = 0; i < count; i++) tables[Encoding.ASCII.GetString(data, 12 + i * 16, 4)] = U32(20 + i * 16);
            ReadNames();
            if (!tables.ContainsKey("glyf")) return;
            units = U16(tables["head"] + 18);
            longLoca = U16(tables["head"] + 50);
            wide = U16(tables["hhea"] + 34);
            map = FindMap();
        }

        public bool Usable { get { return map > 0; } }

        private void ReadNames()
        {
            int at;
            if (!tables.TryGetValue("name", out at)) return;
            int count = U16(at + 2), text = at + U16(at + 4);
            for (int i = 0; i < count; i++)
            {
                int r = at + 6 + i * 12, id = U16(r + 6);
                if (id != 1 && id != 4 && id != 16) continue;
                var s = (U16(r) == 1 ? Encoding.ASCII : Encoding.BigEndianUnicode).GetString(data, text + U16(r + 10), U16(r + 8));
                if (id == 4) Names.Insert(0, s); else Names.Add(s);
            }
        }

        private int FindMap()
        {
            int at = tables["cmap"];
            for (int i = 0; i < U16(at + 2); i++)
            {
                int sub = at + U32(at + 8 + i * 8);
                if (U16(sub) == 4) return sub;
            }
            return 0;
        }

        private int Index(char c)
        {
            int segments = U16(map + 6), ends = map + 14;
            for (int i = 0; i < segments; i += 2)
            {
                if (U16(ends + i) < c) continue;
                int starts = ends + segments + 2 + i, start = U16(starts), delta = U16(starts + segments), range = U16(starts + segments * 2);
                if (start > c) return 0;
                if (range == 0) return (c + delta) & 0xFFFF;
                int g = U16(starts + segments * 2 + range + (c - start) * 2);
                return g == 0 ? 0 : (g + delta) & 0xFFFF;
            }
            return 0;
        }

        private void Outline(int glyph, float a, float b, float c, float d, float x, float y, List<List<Dot>> into, int depth)
        {
            int loca = tables["loca"];
            int from = longLoca == 1 ? U32(loca + glyph * 4) : U16(loca + glyph * 2) * 2, to = longLoca == 1 ? U32(loca + glyph * 4 + 4) : U16(loca + glyph * 2 + 2) * 2;
            if (from == to || depth > 5) return;
            int at = tables["glyf"] + from, contours = S16(at);
            at += 10;
            if (contours < 0) { Composite(at, a, b, c, d, x, y, into, depth); return; }
            var ends = new int[contours];
            for (int i = 0; i < contours; i++) ends[i] = U16(at + i * 2);
            at += contours * 2;
            at += 2 + U16(at);
            int count = contours == 0 ? 0 : ends[contours - 1] + 1;
            var flags = new int[count];
            for (int i = 0; i < count; i++)
            {
                int f = flags[i] = U8(at++);
                if ((f & 8) == 0) continue;
                for (int n = U8(at++); n > 0 && i + 1 < count; n--) flags[++i] = f;
            }
            var px = Read(flags, ref at, 2, 16);
            var py = Read(flags, ref at, 4, 32);
            for (int i = 0, p = 0; i < contours; i++)
            {
                var line = new List<Dot>();
                for (; p <= ends[i]; p++) line.Add(new Dot { X = px[p] * a + py[p] * c + x, Y = px[p] * b + py[p] * d + y, On = (flags[p] & 1) != 0 });
                if (line.Count > 1) into.Add(line);
            }
        }

        private int[] Read(int[] flags, ref int at, int shortBit, int sameBit)
        {
            var v = new int[flags.Length];
            int now = 0;
            for (int i = 0; i < v.Length; i++)
            {
                if ((flags[i] & shortBit) != 0) { int n = U8(at++); now += (flags[i] & sameBit) != 0 ? n : -n; }
                else if ((flags[i] & sameBit) == 0) { now += S16(at); at += 2; }
                v[i] = now;
            }
            return v;
        }

        private void Composite(int at, float a, float b, float c, float d, float x, float y, List<List<Dot>> into, int depth)
        {
            int flags;
            do
            {
                flags = U16(at);
                int glyph = U16(at + 2);
                at += 4;
                float dx = 0, dy = 0, sa = 1, sb = 0, sc = 0, sd = 1;
                if ((flags & 1) != 0) { if ((flags & 2) != 0) { dx = S16(at); dy = S16(at + 2); } at += 4; }
                else { if ((flags & 2) != 0) { dx = (sbyte)U8(at); dy = (sbyte)U8(at + 1); } at += 2; }
                if ((flags & 8) != 0) { sa = sd = S16(at) / 16384f; at += 2; }
                else if ((flags & 64) != 0) { sa = S16(at) / 16384f; sd = S16(at + 2) / 16384f; at += 4; }
                else if ((flags & 128) != 0) { sa = S16(at) / 16384f; sb = S16(at + 2) / 16384f; sc = S16(at + 4) / 16384f; sd = S16(at + 6) / 16384f; at += 8; }
                Outline(glyph, a * sa + c * sb, b * sa + d * sb, a * sc + c * sd, b * sc + d * sd, a * dx + c * dy + x, b * dx + d * dy + y, into, depth + 1);
            } while ((flags & 32) != 0);
        }

        private static List<float[]> Edges(List<List<Dot>> lines)
        {
            var edges = new List<float[]>();
            foreach (var l in lines)
            {
                var full = new List<Dot>();
                for (int i = 0; i < l.Count; i++)
                {
                    var p = l[i];
                    var q = l[(i + 1) % l.Count];
                    full.Add(p);
                    if (!p.On && !q.On) full.Add(new Dot { X = (p.X + q.X) / 2, Y = (p.Y + q.Y) / 2, On = true });
                }
                int first = full.FindIndex(p => p.On);
                if (first < 0) continue;
                var at = full[first];
                for (int i = 1; i <= full.Count; i++)
                {
                    var p = full[(first + i) % full.Count];
                    if (p.On) { edges.Add(new[] { at.X, at.Y, p.X, p.Y }); at = p; continue; }
                    var end = full[(first + ++i) % full.Count];
                    float px = at.X, py = at.Y;
                    for (int s = 1; s <= 8; s++)
                    {
                        float t = s / 8f, u = 1 - t;
                        float nx = u * u * at.X + 2 * u * t * p.X + t * t * end.X, ny = u * u * at.Y + 2 * u * t * p.Y + t * t * end.Y;
                        edges.Add(new[] { px, py, nx, ny });
                        px = nx; py = ny;
                    }
                    at = end;
                }
            }
            return edges;
        }

        public void Render(int size, IEnumerable<char> letters)
        {
            float scale = size / (float)units;
            int hhea = tables["hhea"], top = (int)Math.Ceiling(S16(hhea + 4) * scale);
            Line = (int)Math.Ceiling((S16(hhea + 4) - S16(hhea + 6) + S16(hhea + 8)) * scale);
            Width = 1024;
            var drawn = new List<KeyValuePair<Glyph, float[]>>();
            int x = 1, y = 1, row = 0;
            foreach (char c in letters)
            {
                int index = Index(c);
                if (index == 0 && c != ' ') continue;
                var g = new Glyph { Advance = (int)Math.Round(U16(tables["hmtx"] + Math.Min(index, wide - 1) * 4) * scale) };
                Glyphs[c] = g;
                var lines = new List<List<Dot>>();
                Outline(index, scale, 0, 0, -scale, 0, 0, lines, 0);
                var edges = Edges(lines);
                if (edges.Count == 0) continue;
                int left = (int)Math.Floor(edges.Min(e => Math.Min(e[0], e[2]))), high = (int)Math.Floor(edges.Min(e => Math.Min(e[1], e[3])));
                g.W = (int)Math.Ceiling(edges.Max(e => Math.Max(e[0], e[2]))) - left + 1;
                g.H = (int)Math.Ceiling(edges.Max(e => Math.Max(e[1], e[3]))) - high + 1;
                g.OffX = left; g.OffY = top + high;
                if (x + g.W + 1 > Width) { x = 1; y += row + 1; row = 0; }
                g.X = x; g.Y = y;
                x += g.W + 1;
                row = Math.Max(row, g.H);
                drawn.Add(new KeyValuePair<Glyph, float[]>(g, Fill(edges, left, high, g.W, g.H)));
            }
            Height = y + row + 1;
            Pixels = new byte[Width * Height * 4];
            foreach (var d in drawn)
                for (int i = 0; i < d.Value.Length; i++)
                {
                    int o = ((d.Key.Y + i / d.Key.W) * Width + d.Key.X + i % d.Key.W) * 4;
                    Pixels[o] = Pixels[o + 1] = Pixels[o + 2] = Pixels[o + 3] = (byte)(255 * Math.Min(1, d.Value[i]));
                }
        }

        private static float[] Fill(List<float[]> edges, int left, int top, int w, int h)
        {
            var cover = new float[w * h];
            var hits = new List<KeyValuePair<float, int>>();
            for (int s = 0; s < h * Fine; s++)
            {
                float y = top + (s + 0.5f) / Fine;
                hits.Clear();
                foreach (var e in edges)
                {
                    if (e[1] <= y == e[3] <= y) continue;
                    hits.Add(new KeyValuePair<float, int>(e[0] + (y - e[1]) / (e[3] - e[1]) * (e[2] - e[0]) - left, e[3] > e[1] ? 1 : -1));
                }
                hits.Sort((p, q) => p.Key.CompareTo(q.Key));
                int turns = 0;
                for (int i = 0; i + 1 < hits.Count; i++)
                {
                    turns += hits[i].Value;
                    if (turns == 0) continue;
                    float from = Math.Max(0, hits[i].Key), to = Math.Min(w, hits[i + 1].Key);
                    for (int px = (int)from; px < to; px++) cover[s / Fine * w + px] += (Math.Min(to, px + 1) - Math.Max(from, px)) / Fine;
                }
            }
            return cover;
        }

        private static Dictionary<string, string> files;

        public static void Reset() { files = null; }
        public static TrueType Named(string name)
        {
            if (files == null)
            {
                files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var end in new[] { ".ttf", ".otf" })
                    foreach (var f in Platform.I.Names("assets/fonts/", end).OrderBy(f => f.Length))
                        try
                        {
                            string path = "assets/fonts/" + f + end;
                            foreach (var n in new TrueType(All(path)).Names.Concat(new[] { f, f + end, f.Substring(f.LastIndexOf('/') + 1) }))
                                if (!files.ContainsKey(n)) files[n] = path;
                        }
                        catch (Exception e) { Platform.I.Log("Font " + f + ": " + e.Message); }
            }
            string file;
            if (!files.TryGetValue(name, out file)) return null;
            var font = new TrueType(All(file));
            if (!font.Usable) return null;
            font.Render(64, Enumerable.Range(32, 95).Concat(Enumerable.Range(160, 96)).Concat(new[] { 0x2013, 0x2014, 0x2018, 0x2019, 0x201C, 0x201D, 0x2022, 0x2026 }).Select(i => (char)i));
            return font;
        }

        private static byte[] All(string path)
        {
            using (var from = Platform.I.Open(path))
            {
                var m = new MemoryStream();
                from.CopyTo(m);
                return m.ToArray();
            }
        }
    }
}
