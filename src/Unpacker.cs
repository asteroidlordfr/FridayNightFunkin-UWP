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
            new[] { @"^preload/music/((ugh|guns|stress)Cutscene\.mp4)$", "videos/$1" },
            new[] { @"^songs/([^/]+)/(Inst|Voices)\.ogg$", "music/$1_$2.ogg" },
            new[] { @"^preload/(data/.+\.(json|txt))$", "$1" },
            new[] { @"^preload/(images/((icons|storymenu)/)?[^/]+\.(png|xml))$", "$1" },
            new[] { @"^shared/images/characters/((bfChristmas|gfChristmas|monsterChristmas|mom_dad_christmas_assets)\.(png|xml))$", "images/christmas/$1" },
            new[] { @"^shared/images/characters/((bfPixel|bfPixelsDEAD|gfPixel|senpai|spirit)\.(png|xml|txt))$", "images/weeb/$1" },
            new[] { @"^shared/images/(characters/)?([^/]+\.(png|xml))$", "images/$2" },
            new[] { @"^week7/images/(.+)$", "images/week7/$1" },
            new[] { @"^week7/sounds/(jeffGameover/.+)$", "sounds/week7/$1" },
            new[] { @"^week[1-6]/(images/.+)$", "$1" },
            new[] { @"^(preload|shared|week[1-6])/((music|sounds)/[^/]+\.ogg)$", "$2" }
        };

        private static string Target(string path)
        {
            path = path.Substring(path.IndexOf('/') + 1);
            if (Regex.IsMatch(path, @"\.\.|(\.mp3|\.fla|\.json\.bak|/)$", RegexOptions.IgnoreCase)) return null;
            foreach (var m in Moves)
                if (Regex.IsMatch(path, m[0], RegexOptions.IgnoreCase)) return Regex.Replace(path, m[0], m[1], RegexOptions.IgnoreCase);
            return null;
        }

        private static readonly Dictionary<string, ZipArchiveEntry> files = new Dictionary<string, ZipArchiveEntry>(StringComparer.OrdinalIgnoreCase);
        private static readonly object gate = new object();

        public static bool Mount(ZipArchive zip)
        {
            if (!zip.Entries.Any(e => e.FullName.EndsWith("/week7/images/tankSky.png", StringComparison.OrdinalIgnoreCase))) return false;
            foreach (var entry in zip.Entries)
            {
                string target = Target(entry.FullName);
                if (target != null) files["assets/" + target] = entry;
            }
            return true;
        }

        public static Stream Open(string path)
        {
            ZipArchiveEntry entry;
            if (!files.TryGetValue(path, out entry)) return null;
            lock (gate)
                using (var from = entry.Open())
                {
                    var m = new MemoryStream((int)entry.Length);
                    from.CopyTo(m);
                    m.Position = 0;
                    return m;
                }
        }
    }
}
