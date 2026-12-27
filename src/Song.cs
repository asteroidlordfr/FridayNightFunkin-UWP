using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace FNF
{
    public class Section
    {
        public List<double[]> Notes = new List<double[]>();
        public bool MustHit = true, ChangeBpm, AltAnim;
        public double Bpm;
    }

    public class Song
    {
        public string Name, Player1, Player2;
        public List<Section> Sections = new List<Section>();
        public double Bpm, Speed;
        public bool NeedsVoices;
        public int Difficulty;
        public Mod Mod;

        public string Audio { get { return "assets/music/" + (Mod == null ? "" : Mod.Folder) + Name; } }

        public string Key { get { return Name.ToLowerInvariant(); } }

        public static string WithDifficulty(string song, int difficulty)
        {
            return song + (difficulty == 0 ? "-easy" : difficulty == 2 ? "-hard" : "");
        }

        public static Song Load(string name, int difficulty, Mod mod = null)
        {
            string key = name.ToLowerInvariant();
            var song = Read((mod == null ? key : mod.Folder + key.Replace("-", "")) + "/" + (key == "test" ? key : WithDifficulty(key, difficulty)), difficulty);
            song.Mod = mod;
            return song;
        }

        private static List<double[]> pico;
        public static List<double[]> PicoNotes()
        {
            return pico ?? (pico = Read("stress/picospeaker", 1).Sections.SelectMany(s => s.Notes).OrderBy(n => n[0]).ToList());
        }

        private static Song Read(string file, int difficulty)
        {
            string raw = Platform.I.ReadText("assets/data/" + file + ".json");
            raw = raw.Substring(0, raw.LastIndexOf('}') + 1);
            var j = (JObject)JObject.Parse(raw)["song"];
            var song = new Song
            {
                Name = (string)j["song"], Bpm = (double)j["bpm"], Speed = (double?)j["speed"] ?? 1,
                NeedsVoices = (bool?)j["needsVoices"] ?? true, Difficulty = difficulty,
                Player1 = (string)j["player1"] ?? "bf", Player2 = (string)j["player2"] ?? "dad"
            };
            foreach (var s in j["notes"])
            {
                var section = new Section
                {
                    MustHit = (bool?)s["mustHitSection"] ?? true, Bpm = (double?)s["bpm"] ?? 0,
                    ChangeBpm = (bool?)s["changeBPM"] ?? false, AltAnim = (bool?)s["altAnim"] ?? false
                };
                foreach (var n in s["sectionNotes"])
                    section.Notes.Add(new[] { (double)n[0], (double)n[1], (double?)n[2] ?? 0, IsAlt(n) ? 1 : 0 });
                song.Sections.Add(section);
            }
            return song;
        }

        private static bool IsAlt(JToken note)
        {
            var n = (JArray)note;
            return n.Count > 3 && n[3].Type == JTokenType.Boolean && (bool)n[3];
        }
    }

    public static class Conductor
    {
        public static double Bpm = 100, Crochet = 600, StepCrochet = 150, SongPosition;
        public const double InputDelay = 35;
        public const double Early = 115, Late = 175, LateSlow = 240;
        public const double Sick = 45, Good = 105, Bad = 140;

        public static void ChangeBpm(double bpm)
        {
            Bpm = bpm;
            Crochet = 60.0 / bpm * 1000;
            StepCrochet = Crochet / 4;
        }
    }

    public static class Save
    {
        public static Dictionary<string, int> Scores = new Dictionary<string, int>();

        public static void Load()
        {
            try
            {
                string text = Platform.I.LoadSave();
                if (string.IsNullOrEmpty(text)) return;
                var j = JObject.Parse(text);
                Scores = j["scores"].ToObject<Dictionary<string, int>>();
                var o = j["options"];
                if (o == null) return;
                Options.Downscroll = (bool?)o["downscroll"] ?? Options.Downscroll;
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
                ["options"] = new JObject
                {
                    ["downscroll"] = Options.Downscroll,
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

    public static class Highscore
    {
        public static int Get(string name, int difficulty)
        {
            int v;
            return FNF.Save.Scores.TryGetValue(Song.WithDifficulty(name.ToLowerInvariant(), difficulty), out v) ? v : 0;
        }

        public static void Save(string name, int score, int difficulty)
        {
            if (score <= Get(name, difficulty)) return;
            FNF.Save.Scores[Song.WithDifficulty(name.ToLowerInvariant(), difficulty)] = score;
            FNF.Save.Write();
        }
    }
}
