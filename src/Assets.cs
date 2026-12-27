using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace FNF
{
    public class Tex { public object Handle; public int Width, Height, Shrink = 1; }

    public class Frame
    {
        public string Name = "";
        public int X, Y, W, H;
        public int OffX, OffY;
        public int FullW, FullH;
    }

    public class Atlas
    {
        public Tex Tex;
        public List<Frame> Frames = new List<Frame>();
    }

    public static class Assets
    {
        private const string Images = "assets/images/";
        private static readonly Dictionary<string, Tex> textures = new Dictionary<string, Tex>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, List<Frame>> frameLists = new Dictionary<string, List<Frame>>(StringComparer.OrdinalIgnoreCase);
        private static readonly ConcurrentDictionary<string, object> sounds = new ConcurrentDictionary<string, object>(StringComparer.OrdinalIgnoreCase);

        public static Tex Image(string name)
        {
            Tex t;
            if (textures.TryGetValue(name, out t)) return t;
            int w, h, shrink;
            var px = Decode(name, out w, out h, out shrink);
            return Add(name, px, w, h, shrink);
        }

        public static byte[] Decode(string name, out int w, out int h, out int shrink)
        {
            var px = Platform.I.DecodeImage(Images + name + ".png", out w, out h);
            NoteColors.PaintSheet(name, px, w, h);
            shrink = 1;
            if (Options.Textures == 0 || w * h < 512 * 512 || name == "NOTE_assets" || name == "alphabet" || name.StartsWith("gen/") || name.StartsWith("weeb/")) return px;
            shrink = Options.Textures + 1;
            return Shrunk(px, w, h, shrink);
        }

        private static byte[] Shrunk(byte[] px, int w, int h, int by)
        {
            int sw = (w + by - 1) / by, sh = (h + by - 1) / by;
            var small = new byte[sw * sh * 4];
            Parallel.For(0, sh, y =>
            {
                int bottom = Math.Min(h, (y + 1) * by);
                for (int x = 0; x < sw; x++)
                {
                    int right = Math.Min(w, (x + 1) * by), r = 0, g = 0, b = 0, a = 0, n = 0;
                    for (int yy = y * by; yy < bottom; yy++)
                        for (int xx = x * by; xx < right; xx++, n++)
                        {
                            int i = (yy * w + xx) * 4;
                            r += px[i]; g += px[i + 1]; b += px[i + 2]; a += px[i + 3];
                        }
                    int o = (y * sw + x) * 4;
                    small[o] = (byte)(r / n); small[o + 1] = (byte)(g / n); small[o + 2] = (byte)(b / n); small[o + 3] = (byte)(a / n);
                }
            });
            return small;
        }

        public static Tex Add(string name, byte[] px, int w, int h, int shrink = 1)
        {
            var t = new Tex { Handle = Platform.I.Upload(px, (w + shrink - 1) / shrink, (h + shrink - 1) / shrink), Width = w, Height = h, Shrink = shrink };
            textures[name] = t;
            return t;
        }

        public static bool Has(string name) { return textures.ContainsKey(name); }

        public static void KeepOnly(ICollection<string> names)
        {
            var keep = new HashSet<string>(names, StringComparer.OrdinalIgnoreCase);
            foreach (var n in textures.Keys.Where(k => !keep.Contains(k) && !k.StartsWith("gen/") && k != "alphabet").ToList())
            {
                Platform.I.Free(textures[n].Handle);
                textures.Remove(n);
            }
        }

        public static Atlas Sparrow(string name)
        {
            List<Frame> f;
            if (!frameLists.TryGetValue(name, out f)) frameLists[name] = f = ParseSparrow(Platform.I.ReadText(Images + name + ".xml"));
            return new Atlas { Tex = Image(name), Frames = f };
        }

        private static readonly Regex Tag = new Regex("<SubTexture((?:\\s+\\w+\\s*=\\s*\"[^\"]*\")+)\\s*/?>");
        private static readonly Regex Attr = new Regex("(\\w+)\\s*=\\s*\"([^\"]*)\"");

        public static List<Frame> ParseSparrow(string xml)
        {
            var list = new List<Frame>();
            foreach (Match tag in Tag.Matches(xml))
            {
                var a = new Dictionary<string, string>();
                foreach (Match m in Attr.Matches(tag.Groups[1].Value)) a[m.Groups[1].Value] = m.Groups[2].Value;
                int w = Num(a, "width", 0), h = Num(a, "height", 0);
                list.Add(new Frame
                {
                    Name = a["name"].Replace("&lt;", "<").Replace("&gt;", ">").Replace("&quot;", "\"").Replace("&apos;", "'").Replace("&amp;", "&"),
                    X = Num(a, "x", 0), Y = Num(a, "y", 0), W = w, H = h,
                    OffX = -Num(a, "frameX", 0), OffY = -Num(a, "frameY", 0),
                    FullW = Num(a, "frameWidth", w), FullH = Num(a, "frameHeight", h)
                });
            }
            return list;
        }

        private static int Num(Dictionary<string, string> a, string key, int fallback)
        {
            string v;
            return a.TryGetValue(key, out v) ? (int)float.Parse(v, CultureInfo.InvariantCulture) : fallback;
        }

        public static List<Frame[]> Letters(string word)
        {
            var all = Sparrow("alphabet").Frames;
            return word.Select(c => new[] { "0000", "0002" }.Select(n => all.First(f => f.Name == c + " bold" + n)).ToArray()).ToList();
        }

        public static Atlas Packer(string name)
        {
            List<Frame> f;
            if (!frameLists.TryGetValue(name, out f))
            {
                f = new List<Frame>();
                foreach (var line in Lines(Images + name + ".txt"))
                {
                    var p = line.Split('=');
                    if (p.Length < 2) continue;
                    var n = p[1].Trim().Split(' ').Select(s => int.Parse(s, CultureInfo.InvariantCulture)).ToArray();
                    f.Add(new Frame { Name = p[0].Trim(), X = n[0], Y = n[1], W = n[2], H = n[3], FullW = n[2], FullH = n[3] });
                }
                frameLists[name] = f;
            }
            return new Atlas { Tex = Image(name), Frames = f };
        }

        public static Atlas Grid(string name, int w, int h)
        {
            var t = Image(name);
            var a = new Atlas { Tex = t };
            for (int y = 0; y + h <= t.Height; y += h)
                for (int x = 0; x + w <= t.Width; x += w)
                    a.Frames.Add(new Frame { X = x, Y = y, W = w, H = h, FullW = w, FullH = h });
            return a;
        }

        public static Atlas Single(string name)
        {
            var t = Image(name);
            var a = new Atlas { Tex = t };
            a.Frames.Add(new Frame { W = t.Width, H = t.Height, FullW = t.Width, FullH = t.Height });
            return a;
        }

        public static List<string> Lines(string path)
        {
            return Platform.I.ReadText(path).Trim().Split('\n').Select(s => s.Trim()).ToList();
        }

        private static readonly string[] SoundNames =
        {
            "cancelMenu", "confirmMenu", "scrollMenu", "intro1", "intro2", "intro3", "introGo", "intro1-pixel", "intro2-pixel",
            "intro3-pixel", "introGo-pixel", "missnote1", "missnote2", "missnote3", "fnf_loss_sfx", "fnf_loss_sfx-pixel",
            "thunder_1", "thunder_2", "train_passes", "carPass0", "carPass1", "Lights_Shut_off", "Lights_Turn_On",
            "ANGRY", "ANGRY_TEXT_BOX", "clickText", "pixelText", "Senpai_Dies"
        };

        public static void PreloadSounds()
        {
            Task.Run(() =>
            {
                foreach (var n in SoundNames.Select(s => "assets/sounds/" + s + ".ogg")
                                            .Concat(new[] { "assets/music/gameOverEnd.ogg", "assets/music/gameOverEnd-pixel.ogg" }))
                    try { SoundData(n); } catch (Exception e) { Platform.I.Log("Sound " + n + ": " + e.Message); }
            });
        }

        private static object SoundData(string path)
        {
            object s;
            if (!sounds.TryGetValue(path, out s)) sounds[path] = s = Platform.I.DecodeSound(path);
            return s;
        }

        public static void Load(string name) { SoundData("assets/sounds/" + name + ".ogg"); }

        public static void Play(string name, float volume = 1)
        {
            string path = name.StartsWith("assets/") ? name : "assets/sounds/" + name + ".ogg";
            Platform.I.PlaySound(SoundData(path), volume);
        }
    }
}
