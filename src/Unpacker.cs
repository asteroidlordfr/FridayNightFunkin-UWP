using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;

namespace FNF
{
    public static class Unpacker
    {
        private static readonly string[][] Moves =
        {
            new[] { @"^preload/(data/.+\.(json|txt))$", "$1" },
            new[] { @"^exclude/(data/credits\.json)$", "$1" },
            new[] { @"^(preload|shared|week\d|weekend1)/(images/.+\.(png|xml|txt|json))$", "$2" },
            new[] { @"^(preload|shared|week\d|weekend1)/music/(gameplay/gameover/)?([^/]+\.ogg)$", "music/$3" },
            new[] { @"^(preload|shared|week\d|weekend1)/music/([^/]+)/\2\.ogg$", "music/$2.ogg" },
            new[] { @"^week7/sounds/(jeffGameover/.+)$", "sounds/week7/$1" },
            new[] { @"^(preload|shared|week\d|weekend1)/sounds/(gameplay/gameover/|cutscene/)?([^/]+\.ogg)$", "sounds/$3" },
            new[] { @"^(?:preload/)?(fonts/.+\.(ttf|otf))$", "$1" },
            new[] { @"^(songs/[^/]+/[^/]+\.ogg)$", "$1" },
            new[] { @"^(?:videos|preload)/(videos/.+\.mp4)$", "$1" },
            new[] { @"^(?:preload|shared|week\d|weekend1)/((?:sounds|music)/.+\.ogg)$", "$1" }
        };

        private static string Target(string path)
        {
            if (Regex.IsMatch(path, @"\.\.|(\.mp3|\.fla|\.json\.bak|/)$", RegexOptions.IgnoreCase)) return null;
            foreach (var m in Moves)
                if (Regex.IsMatch(path, m[0], RegexOptions.IgnoreCase)) return Regex.Replace(path, m[0], m[1], RegexOptions.IgnoreCase);
            return null;
        }

        private static readonly Dictionary<string, Func<Stream>> assets = new Dictionary<string, Func<Stream>>(StringComparer.OrdinalIgnoreCase);
        private static volatile Dictionary<string, Func<Stream>> files = assets;
        private static readonly object gate = new object();

        private static readonly Regex GameScripts = new Regex(@"^preload/scripts/(stages/\w+Erect|stages/props/(DadShoots|SantaDies|PicoDoppleganger|PicoBlood)\w+|songs/eggnog)\.hxc$");

        public static bool Mount(ZipArchive zip)
        {
            const string marker = "preload/data/players/bf.json";
            string found = zip.Entries.Select(e => e.FullName.Replace('\\', '/')).FirstOrDefault(n => ("/" + n).EndsWith("/" + marker, StringComparison.OrdinalIgnoreCase));
            if (found == null) return false;
            string root = found.Substring(0, found.Length - marker.Length);
            foreach (var entry in zip.Entries)
            {
                string path = entry.FullName.Replace('\\', '/');
                if (!path.StartsWith(root, StringComparison.OrdinalIgnoreCase)) continue;
                path = path.Substring(root.Length);
                string target = Target(path);
                if (GameScripts.IsMatch(path)) target = path.Substring(8);
                if (target != null) assets["assets/" + target] = () => Read(entry);
            }
            return true;
        }

        public static bool Has(string path) { return files.ContainsKey(path); }

        public static IEnumerable<string> Names(string folder, string end)
        {
            return files.Keys.Where(f => f.StartsWith(folder, StringComparison.OrdinalIgnoreCase) && f.EndsWith(end, StringComparison.OrdinalIgnoreCase))
                .Select(f => f.Substring(folder.Length, f.Length - folder.Length - end.Length)).ToList();
        }

        private static Stream Read(ZipArchiveEntry entry)
        {
            lock (gate)
                using (var from = entry.Open())
                {
                    var m = new MemoryStream((int)entry.Length);
                    from.CopyTo(m);
                    m.Position = 0;
                    return m;
                }
        }

        public static Stream Open(string path)
        {
            Func<Stream> file;
            return files.TryGetValue(path, out file) ? file() : null;
        }

        public class Mod
        {
            public string Id, Title, Author = "", About = "";
            public bool On = true;
            public readonly List<Part> Parts = new List<Part>();
        }
        public class Part { public string Path; public Func<Stream> Open; public bool Append; }

        public static readonly List<Mod> Mods = new List<Mod>();
        public static int ModCount { get { return Mods.Count(m => m.On); } }

        public static void Apply()
        {
            var now = new Dictionary<string, Func<Stream>>(assets, StringComparer.OrdinalIgnoreCase);
            foreach (var p in Mods.Where(m => m.On).SelectMany(m => m.Parts))
            {
                Func<Stream> old, open = p.Open;
                if (p.Append && now.TryGetValue(p.Path, out old)) now[p.Path] = () => Join(old(), open());
                else now[p.Path] = open;
            }
            files = now;
        }

        private static Mod About(string name, Func<Stream> open)
        {
            var mod = new Mod { Id = name, Title = name };
            try
            {
                using (var r = new StreamReader(open()))
                {
                    var j = Newtonsoft.Json.Linq.JObject.Parse(r.ReadToEnd());
                    mod.Title = (string)j["title"] ?? name;
                    mod.About = (string)j["description"] ?? "";
                    var people = j["contributors"] as Newtonsoft.Json.Linq.JArray;
                    mod.Author = people == null ? (string)j["author"] ?? "" : string.Join(", ", people.Select(p => (string)p["name"]).Take(6));
                }
            }
            catch (Exception) { }
            Mods.Add(mod);
            return mod;
        }

        public static bool MountMod(ZipArchive zip, string name)
        {
            var about = zip.Entries.Where(e => e.Name == "_polymod_meta.json").ToList();
            foreach (var a in about)
            {
                string root = a.FullName.Substring(0, a.FullName.Length - a.Name.Length);
                var mod = About(about.Count == 1 ? name : name + "/" + root, () => Read(a));
                foreach (var entry in zip.Entries)
                    if (entry.FullName.StartsWith(root)) AddMod(mod, entry.FullName.Substring(root.Length), () => Read(entry));
            }
            return about.Count > 0;
        }

        public static void MountModFolder(string folder, bool inside = false)
        {
            string meta = Path.Combine(folder, "_polymod_meta.json");
            if (!File.Exists(meta))
            {
                if (!inside) foreach (var f in Directory.GetDirectories(folder)) MountModFolder(f, true);
                return;
            }
            var mod = About(Path.GetFileName(folder), () => File.OpenRead(meta));
            foreach (var file in Directory.GetFiles(folder, "*", SearchOption.AllDirectories))
                AddMod(mod, file.Substring(folder.Length).Replace('\\', '/').TrimStart('/'), () => File.OpenRead(file));
        }

        private static readonly Regex Scripts = new Regex(@"^preload/scripts/.+\.(hxc|hxs|hscript)$");
        private static readonly Regex Backgrounds = new Regex(@"^images/(menu(BG|Desat|BGBlue|BGMagenta)|freeplay/(freeplayBGdad|pinkBack))\.png$", RegexOptions.IgnoreCase);

        private static void AddMod(Mod mod, string path, Func<Stream> open)
        {
            path = path.Replace('\\', '/');
            bool append = path.StartsWith("_append/");
            if (append) path = path.Substring(8);
            if (!Regex.IsMatch(path, @"^(preload|shared|songs|videos|fonts|tutorial|week\d|weekend1)/")) path = "preload/" + path;
            string target = Scripts.IsMatch(path) ? path.Substring(8) : Target(path);
            if (target != null && !Backgrounds.IsMatch(target)) mod.Parts.Add(new Part { Path = "assets/" + target, Open = open, Append = append });
        }

        private static Stream Join(Stream first, Stream second)
        {
            var m = new MemoryStream();
            using (first) first.CopyTo(m);
            m.WriteByte((byte)'\n');
            using (second) second.CopyTo(m);
            m.Position = 0;
            return m;
        }
    }
}
