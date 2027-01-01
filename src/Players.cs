using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace FNF
{
    public class Player
    {
        public string Id, Name, Look;
        public int Spot = -1;
        public JObject Data = new JObject();
        public List<string> Owned = new List<string>();

        private static List<Player> all;
        public static string Chosen = "bf";

        public static void Reset() { all = null; }
        public static Player Now { get { return All.FirstOrDefault(p => p.Id == Chosen) ?? All[0]; } }

        public static List<Player> All
        {
            get
            {
                if (all != null) return all;
                all = new List<Player>();
                foreach (var id in Platform.I.Names("assets/data/players/", ".json").OrderBy(n => n == "bf" ? 0 : n == "pico" ? 1 : 2))
                {
                    try
                    {
                        var j = Library.Json("players/" + id);
                        var owned = j["ownedChars"].Select(c => (string)c).ToList();
                        string look = owned.FirstOrDefault(c => c == id + "-playable") ?? owned.FirstOrDefault(c => Platform.I.Has("assets/data/characters/" + c + ".json"));
                        if (look == null) continue;
                        var p = new Player { Id = id, Name = (string)j["name"] ?? id, Look = look, Owned = owned, Data = j, Spot = j["charSelect"] == null ? 0 : (int?)j["charSelect"]["position"] ?? 0 };
                        while (all.Any(o => o.Spot == p.Spot)) p.Spot++;
                        all.Add(p);
                    }
                    catch (Exception e) { Platform.I.Log("Player " + id + ": " + e.Message); }
                }
                all.RemoveAll(p => p.Id != "bf" && p.Songs().Count == 0);
                return all;
            }
        }

        public static Player Of(string character) { return All.First(p => p.Id == OwnerOf(character)); }

        private static string OwnerOf(string character)
        {
            var p = all.FirstOrDefault(x => x.Owned.Contains(character));
            return p != null ? p.Id : "bf";
        }

        public string Style(string key, string other)
        {
            string path = "ui/freeplay/styles/" + ((string)Data["freeplayStyle"] ?? Id);
            return (Platform.I.Has("assets/data/" + path + ".json") ? (string)Library.Json(path)[key] : null) ?? other;
        }

        public List<string> Songs()
        {
            var list = new List<string>();
            foreach (var s in Library.LooseSongs.Where(s => s == "test").Concat(Library.Levels.SelectMany(l => l.Songs)).Concat(Library.LooseSongs.Where(s => s != "test")))
            {
                if (OwnerOf(Song.PlayerOf(s)) == Id) list.Add(s);
                foreach (var m in Song.Mixes(s))
                {
                    string mix = m.Substring(m.IndexOf('@') + 1);
                    if ((all.Any(p => p.Id == mix) ? mix : OwnerOf(Song.PlayerOf(m))) == Id) list.Add(m);
                }
            }
            return list;
        }
    }
}
