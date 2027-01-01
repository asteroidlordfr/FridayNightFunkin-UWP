using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace FNF
{
    public class ChartNote
    {
        public double Time, Length;
        public int Dir;
        public string Kind;
    }

    public class SongEvent
    {
        public double Time;
        public string Name;
        public JToken Value;
        public float Number(string key, float fallback) { var v = Value is JObject ? Value[key] : null; return v == null ? fallback : (float)v; }
        public string Text(string key) { return Value is JObject ? (string)Value[key] : null; }
    }

    public class Song
    {
        public string Key, Name, Stage, Player, Opponent, Girlfriend;
        public List<ChartNote> Notes = new List<ChartNote>();
        public List<SongEvent> Events = new List<SongEvent>();
        public List<double[]> Tempo = new List<double[]>();
        public double Speed;
        public bool Pixel;
        public int Difficulty;

        private static readonly string[] Difficulties = { "easy", "normal", "hard", "erect", "nightmare" };
        private static readonly Dictionary<string, JObject> about = new Dictionary<string, JObject>();

        public string Mix = "";
        public string Id { get { return Mix == "" ? Key : Key + "@" + Mix; } }
        public string End { get { return EndOf(Key, Difficulty, Mix); } }
        public string OtherInst;
        public string Inst { get { return OtherInst ?? InstOf(Id, Difficulty); } }
        public string PlayerVoices { get { return Voices(Player, "playerVocals"); } }
        public string OpponentVoices { get { return Voices(Opponent, "opponentVocals"); } }

        private string Voices(string who, string list)
        {
            var named = About(Id, Difficulty)["playData"]["characters"][list] as JArray;
            if (named != null)
                foreach (var n in named)
                {
                    string path = "assets/songs/" + Key + "/Voices-" + (string)n + End + ".ogg";
                    if (Platform.I.Has(path)) return path;
                }
            while (true)
            {
                string path = "assets/songs/" + Key + "/Voices-" + who + End + ".ogg";
                if (Platform.I.Has(path)) return path;
                int cut = who.LastIndexOf('-');
                if (cut < 0) return null;
                who = who.Substring(0, cut);
            }
        }

        public static string WithDifficulty(string song, int difficulty)
        {
            return song + (difficulty == 1 ? "" : "-" + Difficulties[difficulty]);
        }

        public static void Reset() { about.Clear(); filled.Clear(); pico = null; }
        public static string PlayerOf(string id) { return (string)About(id)["playData"]["characters"]["player"] ?? "bf"; }
        public static double BpmOf(string id, int difficulty) { return (double?)About(id, difficulty)["timeChanges"][0]["bpm"] ?? 100; }

        private static string MixOf(ref string id)
        {
            int at = id.IndexOf('@');
            if (at < 0) return "";
            string mix = id.Substring(at + 1);
            id = id.Substring(0, at);
            return mix;
        }

        private static JObject About(string id, int difficulty = 1)
        {
            JObject j;
            string key = id, mix = MixOf(ref key), end = EndOf(key, difficulty, mix);
            if (about.TryGetValue(key + end, out j)) return j;
            string path = "songs/" + key + "/" + key + "-metadata" + end;
            return about[key + end] = Platform.I.Has("assets/data/" + path + ".json") ? Library.Json(path) : OldSong.About(key);
        }

        private static readonly Dictionary<string, bool> filled = new Dictionary<string, bool>();

        private static string EndOf(string key, int difficulty, string mix)
        {
            if (mix != "") return "-" + mix;
            string path = "assets/data/songs/" + key + "/" + key;
            return difficulty > 2 && Platform.I.Has(path + "-metadata-erect.json") && Platform.I.Has(path + "-chart-erect.json") ? "-erect" : "";
        }

        private static bool Filled(string key, string end, int difficulty)
        {
            bool full;
            string path = "songs/" + key + "/" + key + "-chart" + end, name = path + ":" + difficulty;
            if (filled.TryGetValue(name, out full)) return full;
            var notes = Platform.I.Has("assets/data/" + path + ".json") ? Library.Json(path)["notes"][Difficulties[difficulty]] : null;
            return filled[name] = notes != null && notes.HasValues;
        }

        public static string InstOf(string id, int difficulty)
        {
            string key = id, mix = MixOf(ref key), start = "assets/songs/" + key + "/Inst", path = start + EndOf(key, difficulty, mix) + ".ogg";
            if (Platform.I.Has(path)) return path;
            string named = (string)About(id, difficulty)["playData"]["characters"]["instrumental"];
            return start + (string.IsNullOrEmpty(named) ? "" : "-" + named) + ".ogg";
        }

        public static bool HasDifficulty(string id, int difficulty)
        {
            string key = id, mix = MixOf(ref key), end = EndOf(key, difficulty, mix);
            var list = About(id, difficulty)["playData"]["difficulties"];
            if (list == null || !list.Any()) return difficulty < 3;
            if (!list.Any(d => (string)d == Difficulties[difficulty])) return false;
            return difficulty < 3 || Platform.I.Has(InstOf(id, difficulty)) && (end == "-erect" || Filled(key, end, difficulty));
        }

        public static IEnumerable<string> Mixes(string key)
        {
            var list = About(key)["playData"]["songVariations"];
            if (list == null) return new string[0];
            return list.Select(v => (string)v).Where(v => v != "erect" && v != "default" && Platform.I.Has("assets/data/songs/" + key + "/" + key + "-metadata-" + v + ".json")
                && Platform.I.Has("assets/data/songs/" + key + "/" + key + "-chart-" + v + ".json")).Select(v => key + "@" + v).Where(Playable);
        }

        public static bool Playable(string id)
        {
            try { return NameOf(id) != null && OpponentOf(id) != null && Platform.I.Has(InstOf(id, 1)); }
            catch (Exception e) { Platform.I.Log("Song " + id + ": " + e.Message); return false; }
        }

        public static string NameOf(string id) { return (string)About(id)["songName"]; }
        public static string ArtistOf(string id, int difficulty) { return (string)About(id, difficulty)["artist"] ?? "Unknown"; }
        public static List<string> Insts(string id, int difficulty)
        {
            var list = new List<string>();
            string key = id, mix = MixOf(ref key);
            if (mix != "" || difficulty > 2) return list;
            foreach (var m in Mixes(key)) if (Enumerable.Range(0, 3).Any(d => Highscore.Mark(m, d) > 0)) list.Add(m.Substring(key.Length + 1));
            var more = About(id, difficulty)["playData"]["characters"]["altInstrumentals"];
            if (more != null && more.Type == JTokenType.Array) list.AddRange(more.Select(x => (string)x).Where(x => !list.Contains(x)));
            return list.Where(x => Platform.I.Has("assets/songs/" + key + "/Inst-" + x + ".ogg")).ToList();
        }

        public static string CharterOf(string id, int difficulty) { return (string)About(id, difficulty)["charter"] ?? "Unknown"; }
        public static string AlbumOf(string id, int difficulty) { return (string)About(id, difficulty)["playData"]["album"] ?? "volume1"; }
        public static int RatingOf(string id, int difficulty)
        {
            var all = About(id, difficulty)["playData"]["ratings"];
            return all == null || all.Type == JTokenType.Null ? 0 : (int?)all[Difficulties[difficulty]] ?? 0;
        }
        public static string OpponentOf(string id) { return (string)About(id)["playData"]["characters"]["opponent"]; }

        public static Song Load(string id, int difficulty)
        {
            string key = id, mix = MixOf(ref key), end = EndOf(key, difficulty, mix);
            var data = About(id, difficulty);
            var play = data["playData"];
            var who = play["characters"];
            string path = "songs/" + key + "/" + key + "-chart" + end;
            var chart = Platform.I.Has("assets/data/" + path + ".json") ? Library.Json(path) : OldSong.Chart(key);
            string level = Difficulties[difficulty];
            var charts = (JObject)chart["notes"];
            if (charts[level] == null || !charts[level].HasValues)
            {
                var listed = play["difficulties"] == null ? new List<string>() : play["difficulties"].Select(d => (string)d).ToList();
                level = charts.Properties().OrderBy(p => p.Value.HasValues ? listed.Contains(p.Name) ? 0 : 1 : 2).First().Name;
            }
            var speed = chart["scrollSpeed"];
            var song = new Song
            {
                Key = key, Mix = mix, Name = (string)data["songName"], Stage = (string)play["stage"], Pixel = (string)play["noteStyle"] == "pixel", Difficulty = difficulty,
                Player = (string)who["player"] ?? "bf", Opponent = (string)who["opponent"] ?? "dad", Girlfriend = (string)who["girlfriend"],
                Speed = (double?)speed[level] ?? (double?)speed["default"] ?? 1, Notes = ReadNotes(charts[level])
            };
            foreach (var t in data["timeChanges"]) song.Tempo.Add(new[] { Math.Max(0, (double)t["t"]), (double)t["bpm"] });
            foreach (var e in chart["events"]) song.Events.Add(new SongEvent { Time = (double)e["t"], Name = (string)e["e"], Value = e["v"] });
            song.Events = song.Events.OrderBy(e => e.Time).ToList();
            return song;
        }

        private static List<ChartNote> ReadNotes(JToken list)
        {
            return list.Select(n => new ChartNote { Time = (double)n["t"], Dir = (int)n["d"], Length = (double?)n["l"] ?? 0, Kind = (string)n["k"] ?? "" }).OrderBy(n => n.Time).ToList();
        }

        private static List<ChartNote> pico;
        public static List<ChartNote> PicoNotes()
        {
            return pico ?? (pico = ReadNotes(Library.Json("songs/stress/stress-chart")["notes"]["picospeaker"]));
        }
    }

    public static class OldSong
    {
        public static bool Exists(string key) { return Platform.I.Has("assets/data/songs/" + key + "/" + key + ".json"); }
        private static JToken Read(string key) { return Library.Json("songs/" + key + "/" + key)["song"]; }

        private static JObject Levels(JToken song)
        {
            return song["notes"] as JObject ?? new JObject { ["normal"] = song["notes"] };
        }

        public static JObject About(string key)
        {
            var s = Read(key);
            string stage = (string)s["stage"] ?? (string)s["stageDefault"] ?? "stage";
            return new JObject
            {
                ["songName"] = s["song"], ["artist"] = "Kawai Sprite",
                ["timeChanges"] = new JArray(new JObject { ["t"] = 0, ["bpm"] = s["bpm"] }),
                ["playData"] = new JObject
                {
                    ["stage"] = stage == "stage" ? "mainStage" : stage, ["noteStyle"] = "funkin", ["difficulties"] = new JArray(Levels(s).Properties().Select(p => p.Name)),
                    ["characters"] = new JObject { ["player"] = s["player1"], ["opponent"] = s["player2"], ["girlfriend"] = s["gfVersion"] ?? "gf" }
                }
            };
        }

        public static JObject Chart(string key)
        {
            var s = Read(key);
            var notes = new JObject();
            JArray events = null;
            foreach (var level in Levels(s).Properties())
            {
                var list = new JArray();
                var looks = new JArray();
                double time = 0, bpm = (double)s["bpm"];
                bool? was = null;
                foreach (var part in level.Value)
                {
                    bool player = (bool?)part["mustHitSection"] ?? false;
                    if (was != player) looks.Add(new JObject { ["t"] = time, ["e"] = "FocusCamera", ["v"] = new JObject { ["char"] = player ? 0 : 1 } });
                    was = player;
                    foreach (var n in part["sectionNotes"])
                    {
                        int dir = (int)n[1];
                        if (dir >= 0) list.Add(new JObject { ["t"] = n[0], ["d"] = player ? dir % 8 : (dir + 4) % 8, ["l"] = n[2] });
                    }
                    time += ((double?)part["lengthInSteps"] ?? 16) * 15000 / bpm;
                }
                notes[level.Name] = list;
                events = events ?? looks;
            }
            return new JObject { ["notes"] = notes, ["events"] = events ?? new JArray(), ["scrollSpeed"] = s["speed"] is JObject ? s["speed"] : new JObject { ["default"] = s["speed"] ?? 1 } };
        }
    }

    public static class Conductor
    {
        public static double Bpm = 100, Crochet = 600, StepCrochet = 150, SongPosition;
        public static double InputDelay { get { return 35 + Options.InputOffset; } }
        public const double Early = 115, Late = 175, LateSlow = 240;
        public const double Sick = 45, Good = 105, Bad = 140;

        private static List<double[]> tempo;
        public static bool Mapped { get { return tempo != null; } }

        public static void Follow(List<double[]> changes) { ChangeBpm(changes[0][1]); tempo = changes; }

        public static double StepAt(double time)
        {
            double step = 0, from = 0, bpm = tempo[0][1];
            foreach (var t in tempo)
            {
                if (t[0] > time) break;
                step += (t[0] - from) * bpm / 15000;
                from = t[0];
                bpm = t[1];
            }
            if (bpm != Bpm) SetBpm(bpm);
            return step + (time - from) * bpm / 15000;
        }

        public static void ChangeBpm(double bpm) { tempo = null; SetBpm(bpm); }

        private static void SetBpm(double bpm)
        {
            Bpm = bpm;
            Crochet = 60.0 / bpm * 1000;
            StepCrochet = Crochet / 4;
        }
    }

    public static class Save
    {
        public static Dictionary<string, int> Scores = new Dictionary<string, int>();
        public static bool SeenSelect;
        public static HashSet<string> Favorites = new HashSet<string>(), ModsOff = new HashSet<string>(), SeenPlayers = new HashSet<string> { "bf" };

        public static void Load()
        {
            try
            {
                string text = Platform.I.LoadSave();
                if (string.IsNullOrEmpty(text)) return;
                var j = JObject.Parse(text);
                Scores = j["scores"].ToObject<Dictionary<string, int>>();
                if (j["favorites"] != null) Favorites = new HashSet<string>(j["favorites"].Select(f => (string)f));
                if (j["modsOff"] != null) ModsOff = new HashSet<string>(j["modsOff"].Select(f => (string)f));
                if (j["seenPlayers"] != null) SeenPlayers = new HashSet<string>(j["seenPlayers"].Select(f => (string)f));
                SeenSelect = (bool?)j["seenSelect"] ?? false;
                Player.Chosen = (string)j["character"] ?? "bf";
                var o = j["options"];
                if (o == null) return;
                Options.Downscroll = (bool?)o["downscroll"] ?? Options.Downscroll;
                Options.InputOffset = (int?)o["inputOffset"] ?? 0;
                Options.VisualOffset = (int?)o["visualOffset"] ?? 0;
                Options.Middlescroll = (bool?)o["middlescroll"] ?? false;
                Options.GhostTapping = (bool?)o["ghostTapping"] ?? Options.GhostTapping;
                Options.Haptics = (bool?)o["haptics"] ?? Options.Haptics;
                Options.Flashing = (bool?)o["flashing"] ?? Options.Flashing;
                Options.CameraZoom = (bool?)o["cameraZoom"] ?? Options.CameraZoom;
                Options.Fps = (bool?)o["fps"] ?? Options.Fps;
                Options.Splashes = (bool?)o["splashes"] ?? Options.Splashes;
                Options.Textures = Math.Max(0, Math.Min(2, (int?)o["textures"] ?? 0));
                if (o["noteColors"] != null) NoteColors.Load(o["noteColors"].ToObject<int[]>());
                Options.FreeplayCutscenes = (bool?)o["freeplayCutscenes"] ?? Options.FreeplayCutscenes;
                Options.AutoPause = (bool?)o["autoPause"] ?? Options.AutoPause;
                Options.Naughty = (bool?)o["naughty"] ?? Options.Naughty;
                if (o["gamepad"] != null) Binds.Load(o["gamepad"].ToObject<string[]>(), true);
                if (o["keyboard"] != null) Binds.Load(o["keyboard"].ToObject<string[]>(), false);
            }
            catch (System.Exception e) { Platform.I.Log("Save not read: " + e.Message); }
        }

        public static void Write()
        {
            Platform.I.WriteSave(new JObject
            {
                ["scores"] = JObject.FromObject(Scores),
                ["favorites"] = new JArray(Favorites),
                ["modsOff"] = new JArray(ModsOff),
                ["character"] = Player.Chosen,
                ["seenSelect"] = SeenSelect,
                ["seenPlayers"] = new JArray(SeenPlayers),
                ["options"] = new JObject
                {
                    ["downscroll"] = Options.Downscroll,
                    ["inputOffset"] = Options.InputOffset,
                    ["visualOffset"] = Options.VisualOffset,
                    ["middlescroll"] = Options.Middlescroll,
                    ["ghostTapping"] = Options.GhostTapping,
                    ["haptics"] = Options.Haptics,
                    ["flashing"] = Options.Flashing,
                    ["cameraZoom"] = Options.CameraZoom,
                    ["fps"] = Options.Fps,
                    ["splashes"] = Options.Splashes,
                    ["textures"] = Options.Textures,
                    ["noteColors"] = JArray.FromObject(NoteColors.Values),
                    ["freeplayCutscenes"] = Options.FreeplayCutscenes,
                    ["autoPause"] = Options.AutoPause,
                    ["naughty"] = Options.Naughty,
                    ["gamepad"] = JArray.FromObject(Binds.Pad),
                    ["keyboard"] = JArray.FromObject(Binds.Keyboard)
                }
            }.ToString());
        }
    }

    public static class Rank
    {
        public static readonly string[] Names = { "SHIT", "GOOD", "GREAT", "EXCELLENT", "PERFECT", "PERFECT_GOLD" };
        public static int Of(int mark) { return mark > 100 ? 5 : mark == 100 ? 4 : mark >= 90 ? 3 : mark >= 80 ? 2 : mark >= 60 ? 1 : 0; }
    }

    public class Tally
    {
        public int Sick, Good, Bad, Shit, Missed, MaxCombo, Notes;
        public int Hit { get { return Sick + Good + Bad + Shit; } }
        public int Clear { get { return Notes == 0 ? 0 : Math.Min(100, 100 * (Sick + Good) / Notes); } }
        public int Mark { get { return Notes > 0 && Sick >= Notes ? 101 : Clear; } }
        public void Add(Tally t)
        {
            Sick += t.Sick; Good += t.Good; Bad += t.Bad; Shit += t.Shit; Missed += t.Missed; Notes += t.Notes;
            MaxCombo = Math.Max(MaxCombo, t.MaxCombo);
        }
    }

    public static class Highscore
    {
        private static int Read(string key) { int v; return FNF.Save.Scores.TryGetValue(key, out v) ? v : 0; }
        private static string Name(string name, int difficulty) { return Song.WithDifficulty(name.ToLowerInvariant(), difficulty); }

        public static int Get(string name, int difficulty) { return Read(Name(name, difficulty)); }
        public static int Clear(string name, int difficulty) { return Math.Min(100, Mark(name, difficulty)); }
        public static int Mark(string name, int difficulty) { return Read(Name(name, difficulty) + "%"); }

        public static bool Save(string name, int score, int difficulty, int clear = 0)
        {
            string key = Name(name, difficulty);
            bool better = score > Read(key);
            if (better) FNF.Save.Scores[key] = score;
            if (clear > Read(key + "%")) FNF.Save.Scores[key + "%"] = clear;
            FNF.Save.Write();
            return better;
        }
    }
}
