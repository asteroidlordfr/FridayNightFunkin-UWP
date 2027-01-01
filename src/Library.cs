using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace FNF
{
    public class AnimData
    {
        public string Name, Prefix, Sheet;
        public int[] Frames;
        public float Fps = 24, X, Y;
        public bool Loop, FlipX;

        public static List<AnimData> Read(JToken list)
        {
            var all = new List<AnimData>();
            if (list == null) return all;
            foreach (var j in list)
            {
                var offsets = Library.Pair(j["offsets"], 0, 0);
                all.Add(new AnimData
                {
                    Name = (string)j["name"], Prefix = (string)j["prefix"], Sheet = Library.Path((string)j["assetPath"]),
                    Frames = j["frameIndices"] == null ? null : j["frameIndices"].Select(i => (int)i).ToArray(),
                    Fps = (float?)j["frameRate"] ?? 24, Loop = (bool?)j["looped"] ?? false, FlipX = (bool?)j["flipX"] ?? false,
                    X = offsets[0], Y = offsets[1]
                });
            }
            return all;
        }
    }

    public class CharacterData
    {
        public string Id, Sheet, Icon;
        public bool Packer, Puppet, Pixel, FlipX;
        public float Scale = 1, SingTime = 8, DanceEvery = 1;
        public float[] Offsets, Camera, DeathCamera;
        public List<AnimData> Anims;

        public bool Has(string anim) { return Anims.Any(a => a.Name == anim); }
        public IEnumerable<string> Sheets { get { return Anims.Where(a => a.Sheet != null).Select(a => a.Sheet).Concat(new[] { Puppet ? FNF.Puppet.Image(Sheet) : Sheet }).Distinct(); } }
    }

    public class PropData
    {
        public string Name, Sheet, Start;
        public int Z, DanceEvery;
        public bool Packer, Pixel;
        public float Alpha = 1;
        public float[] Position, Scale, Scroll;
        public List<AnimData> Anims;
    }

    public class StageSpot
    {
        public int Z;
        public float Scale = 1;
        public float[] Position, Camera;
    }

    public class StageData
    {
        public float Zoom = 1;
        public List<PropData> Props = new List<PropData>();
        public StageSpot Player, Girlfriend, Opponent;
    }

    public class LevelProp
    {
        public string Sheet;
        public float Scale, X, Y;
        public bool Pixel;
        public List<AnimData> Anims;
    }

    public class Level
    {
        public string Id, Name, Title;
        public bool Visible = true;
        public uint Background;
        public string[] Songs;
        public List<LevelProp> Props = new List<LevelProp>();
        private List<int> difficulties;

        public List<int> Difficulties
        {
            get
            {
                if (difficulties != null) return difficulties;
                difficulties = Enumerable.Range(0, 5).Where(d => Songs.All(s => Song.HasDifficulty(s, d))).ToList();
                if (difficulties.Count == 0) difficulties.Add(1);
                return difficulties;
            }
        }
    }

    public static class Library
    {
        private static readonly string[] LevelIds = { "tutorial", "week1", "week2", "week3", "week4", "week5", "week6", "week7", "weekend1" };
        private static readonly Dictionary<string, CharacterData> characters = new Dictionary<string, CharacterData>();
        private static readonly Dictionary<string, StageData> stages = new Dictionary<string, StageData>();
        private static List<Level> levels;

        public static JObject Json(string path) { return JObject.Parse(Platform.I.ReadText("assets/data/" + path + ".json")); }

        public static string Path(string asset)
        {
            if (string.IsNullOrEmpty(asset)) return null;
            return asset.Substring(asset.IndexOf(':') + 1);
        }

        public static float[] Pair(JToken t, float x, float y)
        {
            if (t == null || t.Type == JTokenType.Null) return new[] { x, y };
            return t.Type == JTokenType.Array ? new[] { (float)t[0], (float)t[1] } : new[] { (float)t, (float)t };
        }

        public static CharacterData Character(string id)
        {
            lock (characters)
            {
                CharacterData c;
                if (characters.TryGetValue(id, out c)) return c;
                if (!Platform.I.Has("assets/data/characters/" + id + ".json")) return characters[id] = Character("bf");
                var j = Json("characters/" + id);
                var death = j["death"];
                c = new CharacterData
                {
                    Id = id, Sheet = Path((string)j["assetPath"]), Packer = (string)j["renderType"] == "packer", Puppet = (string)j["renderType"] == "animateatlas", Pixel = (bool?)j["isPixel"] ?? false,
                    FlipX = (bool?)j["flipX"] ?? false, Scale = (float?)j["scale"] ?? 1, SingTime = (float?)j["singTime"] ?? 8,
                    DanceEvery = (float?)j["danceEvery"] ?? 1, Offsets = Pair(j["offsets"], 0, 0), Camera = Pair(j["cameraOffsets"], 0, 0),
                    DeathCamera = Pair(death == null ? null : death["cameraOffsets"], 0, 0), Anims = AnimData.Read(j["animations"])
                };
                c.Anims.RemoveAll(a => a.Sheet != null && !Platform.I.Has("assets/images/" + a.Sheet + ".png"));
                if (id.EndsWith("-blazin")) c.DanceEvery = 0;
                c.Icon = IconOf(j["healthIcon"] == null ? id : (string)j["healthIcon"]["id"] ?? id);
                return characters[id] = c;
            }
        }

        private static string IconOf(string id)
        {
            foreach (var name in new[] { id, id.Split('-')[0] })
                if (Platform.I.Has("assets/images/icons/icon-" + name + ".png")) return name;
            return "face";
        }

        private static StageSpot Spot(JToken j)
        {
            if (j == null) return new StageSpot { Position = new float[2], Camera = new float[2] };
            return new StageSpot { Z = (int?)j["zIndex"] ?? 0, Scale = (float?)j["scale"] ?? 1, Position = Pair(j["position"], 0, 0), Camera = Pair(j["cameraOffsets"], 0, 0) };
        }

        public static StageData Stage(string id)
        {
            lock (stages)
            {
                StageData s;
                if (stages.TryGetValue(id, out s)) return s;
                if (!Platform.I.Has("assets/data/stages/" + id + ".json")) return stages[id] = Stage("mainStage");
                var j = Json("stages/" + id);
                var who = j["characters"];
                s = new StageData { Zoom = (float?)j["cameraZoom"] ?? 1, Player = Spot(who["bf"]), Girlfriend = Spot(who["gf"]), Opponent = Spot(who["dad"]) };
                foreach (var p in j["props"])
                    s.Props.Add(new PropData
                    {
                        Name = (string)p["name"] ?? "", Sheet = Path((string)p["assetPath"]), Start = (string)p["startingAnimation"], Z = (int?)p["zIndex"] ?? 0,
                        DanceEvery = (int)((float?)p["danceEvery"] ?? 0), Packer = (string)p["animType"] == "packer", Pixel = (bool?)p["isPixel"] ?? false,
                        Alpha = (float?)p["alpha"] ?? 1, Position = Pair(p["position"], 0, 0), Scale = Pair(p["scale"], 1, 1), Scroll = Pair(p["scroll"], 1, 1),
                        Anims = AnimData.Read(p["animations"])
                    });
                return stages[id] = s;
            }
        }

        public static void Reset() { lock (characters) characters.Clear(); lock (stages) stages.Clear(); levels = null; }
        public static List<Level> Levels { get { return levels ?? (levels = ReadLevels()); } }

        private static List<Level> ReadLevels()
        {
            var all = new List<Level>();
            var extra = Platform.I.Names("assets/data/levels/", ".json").Where(n => !LevelIds.Contains(n)).OrderBy(n => n);
            foreach (var id in LevelIds.Concat(extra))
            {
                try
                {
                    var level = ReadLevel(id);
                    level.Songs = level.Songs.Where(Song.Playable).ToArray();
                    if (level.Songs.Length > 0 && Platform.I.Has("assets/images/" + level.Title + ".png")) all.Add(level);
                }
                catch (Exception e) { Platform.I.Log("Level " + id + ": " + e.Message); }
            }
            return all;
        }

        public static List<string> LooseSongs
        {
            get
            {
                var used = new HashSet<string>(Levels.SelectMany(l => l.Songs));
                return Platform.I.Names("assets/data/songs/", "-metadata.json").Select(n => n.Split('/')[0]).Distinct().Where(n => !used.Contains(n) && Song.Playable(n)).OrderBy(n => n)
                    .Concat(new[] { "test" }.Where(n => !Platform.I.Has("assets/data/songs/test/test-metadata.json") && OldSong.Exists(n) && Song.Playable(n))).ToList();
            }
        }

        private static Level ReadLevel(string id)
        {
            var j = Json("levels/" + id);
            var level = new Level
            {
                Id = id, Name = (string)j["name"], Title = Path((string)j["titleAsset"]), Visible = (bool?)j["visible"] ?? true, Songs = j["songs"].Select(s => (string)s).ToArray(),
                Background = uint.Parse(((string)j["background"] ?? "#F9CF51").TrimStart('#'), NumberStyles.HexNumber)
            };
            foreach (var p in j["props"])
            {
                var at = Pair(p["offsets"], 0, 0);
                level.Props.Add(new LevelProp
                {
                    Sheet = Path((string)p["assetPath"]), Scale = (float?)p["scale"] ?? 1, X = at[0], Y = at[1],
                    Pixel = (bool?)p["isPixel"] ?? false, Anims = AnimData.Read(p["animations"])
                });
            }
            return level;
        }
    }
}
