using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace FNF
{
    public partial class PlayState
    {
        private readonly List<Instance> modules = new List<Instance>();
        private readonly Dictionary<string, Instance> eventScripts = new Dictionary<string, Instance>();
        private readonly List<object> extras = new List<object>();
        private readonly List<SoundObj> sounds = new List<SoundObj>();
        private Instance songScript, stageScript;
        private StageObj stageObj;
        private PlayObj playObj;
        private CameraObj gameCam, hudCam, cutCam;
        private Talk talk;
        private int jobsLeft;
        private float waited, veil;
        private uint veilColor;
        private bool waiting;

        public static Bag Event(string name = null, object value = null)
        {
            var e = new Bag();
            e["eventCanceled"] = false;
            e["cancel"] = (Fn)(a => { e["eventCanceled"] = true; return null; });
            e["cancelEvent"] = e["cancel"];
            e["stopPropagation"] = (Fn)(a => null);
            if (name != null) e[name] = value;
            return e;
        }

        private IEnumerable<string> ScriptImages()
        {
            Script.Load();
            if (Script.Classes.Count == 0) return new string[0];
            string folder = "assets/data/dialogue/conversations/";
            return Platform.I.Names(folder, ".json").Where(n => n.StartsWith(song.Key) || ScriptText(song.Key).Contains("'" + n + "'") || ScriptText(song.Key).Contains("\"" + n + "\"")).SelectMany(Talk.Images).Distinct().ToList();
        }

        private static string ScriptText(string key)
        {
            string path = "assets/scripts/songs/" + key + ".hxc";
            return Platform.I.Has(path) ? Platform.I.ReadText(path) : "";
        }

        private void StartScripts()
        {
            Script.Load();
            gameCam = new CameraObj(this, Cam, true);
            hudCam = new CameraObj(this, Hud, false);
            cutCam = new CameraObj(this, new Camera(), false);
            stageObj = new StageObj(this);
            foreach (var c in new[] { hudCam, cutCam }) c.Owner = this;
            playObj = new PlayObj(this);
            Script.Lookup = Known;
            Script.MakeNative = Native;
            new CharacterObj(gf) { Kind = "gf", Z = layout.Girlfriend.Z };
            new CharacterObj(dad) { Kind = "dad", Z = layout.Opponent.Z };
            new CharacterObj(bf) { Kind = "bf", Z = layout.Player.Z };
            if (Script.Classes.Count == 0) return;
            stageScript = Attach("Stage", stage, stageObj);
            songScript = Attach("Song", song.Key, null);
            foreach (var c in Script.Classes.Values.Where(c => c.Root == "Module")) Safely(() => modules.Add(Script.Make(c.Name)));
            foreach (var c in Script.Classes.Values.Where(c => c.Root == "SongEvent" || c.Root == "ScriptedSongEvent"))
                Safely(() => { var i = Script.Make(c.Name); eventScripts[Script.Str(i.Get("id"))] = i; });
            Ask(stageScript, "buildStage");
            foreach (var p in props) Ask(stageScript, "addProp", p.Value.Script, p.Key);
            Fire(stageScript, "onCreate", Event());
            foreach (var c in new[] { gf, dad, bf })
            {
                Hook(c);
                Ask(stageScript, "addCharacter", c.Script, ((CharacterObj)Thing.Of(c.Script)).Kind);
                Fire(c.Script as Instance, "onCreate", Event());
            }
            foreach (var m in modules) Fire(m, "onCreate", Event());
            Fire(songScript, "onCreate", Event());
            if (skipIntro) Tell("onSongRetry", Event());
        }

        private Instance Attach(string kind, string id, Obj native)
        {
            foreach (var c in Script.Classes.Values.Where(c => kind == "Character" ? c.Root != null && c.Root.EndsWith("Character") : c.Root == kind))
            {
                string made = null;
                Script.MakeNative = (n, a) =>
                {
                    if (n != c.Root || made != null) return Native(n, a);
                    made = a.Length > 0 ? a[0] as string ?? "" : "";
                    return native ?? new Bag().With("id", made);
                };
                Instance i = null;
                Safely(() => i = Script.Make(c.Name));
                Script.MakeNative = Native;
                if (i != null && made == id) return i;
            }
            return null;
        }

        private void Hook(Character c)
        {
            var native = (CharacterObj)Thing.Of(c.Script);
            var i = Attach("Character", c.Name, native);
            if (i == null) return;
            c.Script = i;
            if (!i.Overrides("playAnimation")) return;
            c.PlayHook = (name, force, keep) =>
            {
                var hook = c.PlayHook;
                c.PlayHook = null;
                Ask(i, "playAnimation", name, force, keep);
                c.PlayHook = hook;
                return true;
            };
        }

        private void Safely(Action action)
        {
            try { action(); }
            catch (Exception e) { Script.Complain(e.Message); }
        }

        private object Ask(Instance who, string method, params object[] args)
        {
            object result = null;
            if (who != null && who.Overrides(method)) Safely(() => result = who.Call(method, args));
            return result;
        }

        private void Fire(Instance who, string method, Bag e) { Ask(who, method, e); }

        private bool Tell(string name, Bag e)
        {
            foreach (var m in modules) Fire(m, name, e);
            Fire(stageScript, name, e);
            if (!name.StartsWith("onDialogue"))
                foreach (var c in new[] { gf, dad, bf }) Fire(c.Script as Instance, name, e);
            Fire(songScript, name, e);
            return Script.True(e["eventCanceled"]);
        }

        private bool Scripted { get { return songScript != null || stageScript != null || modules.Count > 0 || new[] { gf, dad, bf }.Any(c => c.Script is Instance); } }

        private void BeginCountdown()
        {
            if (started) return;
            if (Scripted && Tell("onCountdownStart", Event("step", -1.0))) { waiting = true; waited = 0; return; }
            waiting = false;
            StartCountdown();
        }

        private void TellNote(string name, Note n)
        {
            if (!Scripted) return;
            double dir = n.Dir, side = n.MustPress ? 0 : 1;
            var data = new Bag().With("getMustHitNote", (Fn)(a => n.MustPress)).With("getDirection", (Fn)(a => dir)).With("getStrumlineIndex", (Fn)(a => side)).With("data", dir + side * 4).With("kind", n.Kind).With("time", n.Time);
            Tell(name, Event("note", new Bag().With("noteData", data).With("direction", dir).With("noteDirection", dir).With("kind", n.Kind).With("strumTime", n.Time).With("isSustainNote", n.IsHold)).With("comboCount", (double)combo));
        }

        private static object Plain(JToken t)
        {
            if (t == null) return null;
            switch (t.Type)
            {
                case JTokenType.Object:
                    var b = new Bag();
                    foreach (var p in ((JObject)t).Properties()) b[p.Name] = Plain(p.Value);
                    return b;
                case JTokenType.Array: return t.Select(Plain).ToList();
                case JTokenType.Integer: case JTokenType.Float: return (double)t;
                case JTokenType.Boolean: return (bool)t;
                case JTokenType.Null: return null;
            }
            return t.ToString();
        }

        private static Bag Told(SongEvent e)
        {
            object value = Plain(e.Value);
            Func<object[], object> field = a => value is Bag ? ((Bag)value)[Script.Str(a[0])] : null;
            return Keep("time", e.Time, "eventKind", e.Name, "value", value,
                        "getDynamic", (Fn)(a => field(a)), "getArray", (Fn)(a => field(a) as List<object>), "getBool", (Fn)(a => field(a) is bool ? field(a) : field(a) is string ? (string)field(a) == "true" : (object)null),
                        "getInt", (Fn)(a => Parse(field(a), true)), "getFloat", (Fn)(a => Parse(field(a), false)), "getString", (Fn)(a => field(a) == null ? null : Script.Str(field(a))));
        }

        private bool RunScripted(SongEvent e)
        {
            if (Scripted && Tell("onSongEvent", Event("eventData", Told(e)))) return true;
            Instance own;
            if (!eventScripts.TryGetValue(e.Name, out own) || !own.Overrides("handleEvent")) return false;
            Ask(own, "handleEvent", Told(e));
            return true;
        }

        protected override void StepHit(int step)
        {
            if (Scripted && songPlaying) Tell("onStepHit", Event("step", (double)step).With("beat", (double)(step / 4)));
        }

        private void UpdateScripts(float dt)
        {
            foreach (var s in sounds.ToArray()) s.Update();
            if (Scripted) Tell("onUpdate", Event("elapsed", (double)dt));
            foreach (var x in extras.ToArray())
            {
                var t = Thing.Of(x);
                t.Update(dt);
                if (t.Gone) extras.Remove(x);
            }
            if (talk != null)
            {
                Ask(talk.Self as Instance, "onUpdate", Event("elapsed", (double)dt));
                Safely(() => talk.Update(dt));
                if (talk != null && Keys.Pressed(Key.Accept)) Safely(() => talk.Advance());
                if (talk != null && talk.Over) talk = null;
            }
            bool idle = (waiting && !started || ending) && talk == null && jobsLeft == 0 && film == null;
            if (!waiting || !idle) { waited = 0; return; }
            if ((waited += dt) < 3) return;
            waiting = false;
            Script.Complain("cutscene went nowhere, moving on");
            if (ending) LeaveSong(); else { Hud.Visible = true; StartCountdown(); }
        }

        private void DrawExtras(object where, Camera cam)
        {
            foreach (var x in extras.Concat(layers.Select(l => l.Value).OfType<StageThing>().Select(s => (object)s.Of).Where(s => ((Thing)s).Where != null && ((Thing)s).Where != gameCam)).Where(x => (Thing.Of(x).Where ?? gameCam) == where).OrderBy(x => Thing.Of(x).Z).ToList()) Thing.Of(x).Draw(cam);
        }

        private void DrawVeil()
        {
            if (gameCam == null) return;
            if (gameCam.Alpha < 1) Util.Rect(0, 0, Game.Width, Game.Height, 0, 1 - gameCam.Alpha);
            if (veil > 0) Util.Rect(0, 0, Game.Width, Game.Height, veilColor, veil);
        }

        private void HoldScripts(bool on)
        {
            foreach (var s in sounds) s.Hold(on);
            if (talk != null) talk.Hold(on);
            if (Scripted) Tell(on ? "onPause" : "onResume", Event());
        }

        private void CloseScripts()
        {
            if (gameCam == null) return;
            if (talk != null) { talk.Ended = null; talk.Close(); }
            talk = null;
            foreach (var s in sounds) s.Stop();
            sounds.Clear();
            if (Scripted) Tell("onDestroy", Event());
            Script.Lookup = n => null;
            Script.MakeNative = (n, a) => null;
        }

        private void StartTalk(string id)
        {
            if (Portrait.Json("conversations", id) == null) { Script.Complain("no conversation " + id); return; }
            waiting = true;
            waited = 0;
            if (talk != null) talk.Close();
            var mine = talk = new Talk(id) { Where = cutCam, Z = 1000, Tell = Tell };
            mine.Ended = EndTalk;
            var i = Attach("Conversation", id, mine);
            if (i != null) mine.Self = i;
            Safely(() => mine.Self.Call("onCreate", new object[] { Event() }));
        }

        private void EndTalk()
        {
            if (talk != null && !talk.Over) { talk.Ended = null; talk.Close(); }
            talk = null;
            if (!started && !ending) BeginCountdown();
        }

        private Obj Native(string name, object[] a)
        {
            Func<int, object> arg = i => a.Length > i ? a[i] : null;
            switch (name)
            {
                case "FlxBackdrop":
                    var tiles = new TileObj(new Sprite(), 0);
                    tiles.Show(arg(0));
                    return tiles;
                case "FlxSprite": case "FunkinSprite": case "FlxSpriteOverlay": case "FlxSkewedSprite": case "FlxExtendedSprite":
                    var s = new SpriteObj(new Sprite((float)Script.Num(arg(0)), (float)Script.Num(arg(1))));
                    object image = arg(2);
                    if (image is string) s.Show(image);
                    return s;
                case "FlxSound": case "FunkinSound": return Keep("loadEmbedded", (Fn)(x => Sound(x, false)));
                case "FlxAtlasSprite": case "FunkinAtlasSprite": return new AtlasObj((float)Script.Num(arg(0)), (float)Script.Num(arg(1)), SpriteObj.Image(arg(2)));
                case "FlxTiledSprite":
                    var t = new TileObj(new Sprite(), (float)Script.Num(arg(1)));
                    t.Show(arg(0));
                    return t;
                case "FlxTimerManager": return new Managed(this);
                case "Conductor": return new Beats(this);
                case "AdjustColorShader": return Keep("hue", 0.0, "saturation", 0.0, "contrast", 0.0, "brightness", 0.0);
                case "RuntimeRainShader": case "OverlayBlend": case "DropShadowShader": return Keep("funnyShit", new Bag());
                case "FlxText": return new TextObj(a);
                case "FlxGroup": case "FlxTypedGroup": case "FlxSpriteGroup": case "FlxTypedSpriteGroup": return new GroupObj();
                case "FlxTimer": return new TimerObj(this) { In = arg(0) as Managed };
                case "FlxTweenManager": return new TweenTool(this);
                case "FlxPoint": return new Point((float)Script.Num(arg(0)), (float)Script.Num(arg(1)));
                case "FlxRuntimeShader": case "FlxShader": case "ShaderFilter": case "BlurFilter": case "Save": return new Bag();
                case "FlxCamera": return new CameraObj(this, new Camera(), false);
                case "SpriteCharacter": case "Module": case "SongEvent": case "ScriptedSongEvent": case "Song": case "Stage": case "Level": return new Bag().With("id", arg(0));
            }
            return null;
        }

        private readonly Dictionary<string, object> globals = new Dictionary<string, object>();

        private object Known(string name)
        {
            object v;
            if (globals.TryGetValue(name, out v)) return v;
            v = Build(name);
            if (v != null) globals[name] = v;
            return v;
        }

        private static Bag Keep(params object[] pairs)
        {
            var b = new Bag();
            for (int i = 0; i < pairs.Length; i += 2) b[(string)pairs[i]] = pairs[i + 1];
            return b;
        }

        private static Fn One(Func<double, double> f) { return a => f(Script.Num(a.Length > 0 ? a[0] : null)); }
        private static Fn Two(Func<double, double, double> f) { return a => f(Script.Num(a.Length > 0 ? a[0] : null), Script.Num(a.Length > 1 ? a[1] : null)); }
        private static Fn Place(string start, string end) { return a => start + SpriteObj.Image(a[0]) + end; }

        private object Build(string name)
        {
            switch (name)
            {
                case "trace": return (Fn)(a => null);
                case "PlayState": return new Live(n => n == "instance" ? playObj : null);
                case "PlayStatePlaylist": return new Live(n => n == "isStoryMode" ? StoryMode || (Options.FreeplayCutscenes && !started && !skipIntro) : n == "campaignId" ? (object)Library.Levels[Week].Id : null);
                case "Countdown": return Keep("performCountdown", (Fn)(a => { BeginCountdown(); return !waiting; }));
                case "FlxG": return new FlixelObj(this);
                case "FlxTween": return new TweenTool(this);
                case "FlxEase": return new EaseObj();
                case "FlxTimer": return Keep("globalManager", new Bag());
                case "FlxPoint": return Keep("get", (Fn)(a => new Point((float)Script.Num(a.Length > 0 ? a[0] : null), (float)Script.Num(a.Length > 1 ? a[1] : null))), "weak", (Fn)(a => new Point((float)Script.Num(a[0]), (float)Script.Num(a[1]))));
                case "FunkinSprite":
                    return Keep("create", (Fn)(a => Native("FunkinSprite", a)),
                                "createSparrow", (Fn)(a => new SpriteObj(new Sprite((float)Script.Num(a[0]), (float)Script.Num(a[1]))).Sparrow(a[2])));
                case "FunkinSound":
                    return Keep("load", (Fn)(a => Sound(a, a.Length > 4 && Script.True(a[4]))), "playOnce", (Fn)(a => Sound(a, true)), "playMusic", (Fn)(a => null), "stopAllAudio", (Fn)(a => null));
                case "Paths":
                    return Keep("image", Place("", ""), "getSparrowAtlas", Place("", ""), "animateAtlas", Place("", ""), "sound", Place("assets/sounds/", ".ogg"), "music", Place("assets/music/", ".ogg"),
                                "font", (Fn)(a => a[0]), "inst", Place("assets/songs/", "/Inst.ogg"), "soundRandom", (Fn)(a => "assets/sounds/" + SpriteObj.Image(a[0]) + Util.Int((int)Script.Num(a[1]), (int)Script.Num(a[2])) + ".ogg"));
                case "CharacterDataParser": return Keep("fetchCharacter", (Fn)(a => Fetch(Script.Str(a[0]))));
                case "CharacterType": return Keep("BF", "bf", "DAD", "dad", "GF", "gf", "OTHER", "other");
                case "Highscore": return new Live(n => n == "tallies" ? Tallies() : null);
                case "Math":
                    return Keep("PI", Math.PI, "floor", One(Math.Floor), "ceil", One(Math.Ceiling), "round", One(x => Math.Floor(x + 0.5)), "abs", One(Math.Abs), "sin", One(Math.Sin), "cos", One(Math.Cos), "tan", One(Math.Tan),
                                "sqrt", One(Math.Sqrt), "exp", One(Math.Exp), "log", One(Math.Log), "min", Two(Math.Min), "max", Two(Math.Max), "pow", Two(Math.Pow), "atan2", Two(Math.Atan2),
                                "random", (Fn)(a => Util.Rng.NextDouble()), "isNaN", (Fn)(a => !(a[0] is double) || double.IsNaN((double)a[0])));
                case "FlxMath":
                    return Keep("lerp", (Fn)(a => Script.Num(a[0]) + (Script.Num(a[1]) - Script.Num(a[0])) * Script.Num(a[2])), "bound", (Fn)(a => Math.Max(Script.Num(a[1], double.MinValue), Math.Min(Script.Num(a[2], double.MaxValue), Script.Num(a[0])))),
                                "roundDecimal", (Fn)(a => Math.Round(Script.Num(a[0]), (int)Script.Num(a[1]))),
                                "remapToRange", (Fn)(a => Script.Num(a[3]) + (Script.Num(a[0]) - Script.Num(a[1])) * (Script.Num(a[4]) - Script.Num(a[3])) / (Script.Num(a[2]) - Script.Num(a[1]))));
                case "Std":
                    return Keep("int", One(Math.Truncate), "string", (Fn)(a => Script.Str(a[0])), "random", (Fn)(a => (double)Util.Int(0, Math.Max(0, (int)Script.Num(a[0]) - 1))),
                                "isOfType", (Fn)(a => false), "parseInt", (Fn)(a => Parse(a[0], true)), "parseFloat", (Fn)(a => Parse(a[0], false)));
                case "StringTools": return new TextTool();
                case "Reflect":
                    return Keep("field", (Fn)(a => Script.Member(a[0], (string)a[1])), "getProperty", (Fn)(a => Script.Member(a[0], (string)a[1])), "hasField", (Fn)(a => a[0] is Obj && ((Obj)a[0]).Has((string)a[1])),
                                "setField", (Fn)(a => { if (a[0] is Obj) ((Obj)a[0]).Set((string)a[1], a[2]); return null; }), "setProperty", (Fn)(a => { if (a[0] is Obj) ((Obj)a[0]).Set((string)a[1], a[2]); return null; }));
                case "FlxColor":
                    return Keep("WHITE", 4294967295.0, "BLACK", 4278190080.0, "RED", 4294901760.0, "GREEN", 4278222848.0, "BLUE", 4278190335.0, "YELLOW", 4294967040.0, "CYAN", 4278255615.0, "PINK", 4294951115.0,
                                "PURPLE", 4286578816.0, "GRAY", 4286611584.0, "TRANSPARENT", 0.0, "fromString", (Fn)(a => (double)(0xFF000000 | TalkBox.Rgb(a[0] as string, 0))),
                                "fromRGB", (Fn)(a => (double)(0xFF000000 | ((uint)Script.Num(a[0]) << 16) | ((uint)Script.Num(a[1]) << 8) | (uint)Script.Num(a[2]))));
                case "Conductor": return new Live(n => n == "instance" ? Known("ConductorNow") : null);
                case "ConductorNow":
                    return new Live(n => n == "songPosition" ? position : n == "bpm" ? Conductor.Bpm : n == "beatLengthMs" ? Conductor.Crochet : n == "stepLengthMs" ? Conductor.StepCrochet
                                       : n == "currentBeat" ? CurBeat : n == "currentStep" ? (object)(double)CurStep : null);
                case "Preferences": return new Live(n => n == "naughtyness" ? Options.Naughty : n == "downscroll" ? Options.Downscroll : n == "flashingLights" ? Options.Flashing : n == "zoomCamera" ? (object)Options.CameraZoom : null);
                case "Constants": return Keep("PIXELS_PER_MS", 0.45, "DEFAULT_VARIATION", "default", "STEPS_PER_BEAT", 4.0);
                case "ScriptedFlxRuntimeShader": return Keep("init", (Fn)(a => a.Length > 0 && Equals(a[0], "BuildingEffectShader") ? new Fader { Speed = a.Length > 1 ? (float)Script.Num(a[1], 1) : 1 } : (object)Keep("scriptCall", (Fn)(x => null))));
                case "ScriptedFunkinSprite": case "ScriptedFlxSprite": case "ScriptedFlxSpriteGroup": case "ScriptedStageProp":
                    return Keep("init", (Fn)(a => Script.Make(Script.Str(a[0]), a.Skip(1).ToArray())));
                case "ScriptedFlxAtlasSprite": case "ScriptedFunkinAtlasSprite": return Keep("init", (Fn)(a => Script.Make(Script.Str(a[0]), a.Skip(1).ToArray())));
                case "SongRegistry": return Keep("instance", new Bag());
                case "FlxTweenUtil": return new Bag();
                case "FlxTextBorderStyle": return Keep("OUTLINE", "outline", "SHADOW", "shadow");
                case "FlxAxes": return Keep("X", "x", "Y", "y", "XY", null);
                case "Assets": return Keep("getText", (Fn)(a => a[0] is string && Platform.I.Has((string)a[0]) ? Platform.I.ReadText((string)a[0]) : ""), "exists", (Fn)(a => a[0] is string && Platform.I.Has((string)a[0])));
                case "HapticUtil": return Keep("hapticsAvailable", false);
                case "Save": return Keep("instance", new Bag());
                case "GameOverSubState": return new Bag();
            }
            return null;
        }

        private static object Parse(object v, bool whole)
        {
            double d;
            if (v is double) return whole ? Math.Truncate((double)v) : v;
            if (!double.TryParse(v as string, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out d)) return null;
            return whole ? Math.Truncate(d) : d;
        }

        private object Fetch(string id)
        {
            if (!Platform.I.Has("assets/data/characters/" + id + ".json")) { Script.Complain("no character " + id); return null; }
            var c = new Character(id).Loose();
            return new CharacterObj(c);
        }

        private Bag Tallies()
        {
            return Keep("sick", (double)tally.Sick, "good", (double)tally.Good, "bad", (double)tally.Bad, "shit", (double)tally.Shit, "missed", (double)misses, "combo", (double)combo, "maxCombo", (double)tally.MaxCombo,
                        "totalNotesHit", (double)tally.Hit, "totalNotes", (double)song.Notes.Count(n => n.Dir < 4), "score", (double)points);
        }

        private object Sound(object[] a, bool play)
        {
            var s = new SoundObj(a[0] as string ?? "", a.Length > 1 ? (float)Script.Num(a[1], 1) : 1, a.Length > 2 && Script.True(a[2]));
            sounds.Add(s);
            if (play) s.Play();
            return s;
        }

        private class Live : Obj
        {
            private readonly Func<string, object> get;
            public Live(Func<string, object> get) { this.get = get; }
            public override object Get(string name) { var v = get(name); return v is int ? (double)(int)v : v; }
        }

        private class TextTool : Obj
        {
            public override object Call(string name, object[] a) { return Script.OfString(a[0] as string ?? "", name, a.Skip(1).ToArray()); }
        }

        private class EaseObj : Obj
        {
            public override object Get(string name) { var f = Ease.Named(name); return (Fn)(a => (double)f((float)Script.Num(a[0]))); }
        }

        private class TimerObj : Obj
        {
            private readonly PlayState play;
            private int run;
            private double loops = 1, done;
            public Managed In;
            public TimerObj(PlayState play) { this.play = play; }

            public override object Get(string name) { return name == "elapsedLoops" ? done : name == "loops" ? loops : name == "active" ? run > 0 : name == "finished" ? (object)(run == 0) : null; }
            public override object Call(string name, object[] a)
            {
                if (name == "cancel" || name == "destroy") { Stop(); return null; }
                if (name != "start") return null;
                Stop();
                loops = a.Length > 2 ? Script.Num(a[2], 1) : 1;
                done = 0;
                run = ++play.runs;
                if (In != null) In.Timers.Add(this);
                play.jobsLeft++;
                Wait((float)Script.Num(a[0], 1), a.Length > 1 ? a[1] : null, run);
                return this;
            }

            public void Stop() { if (run > 0) play.jobsLeft--; run = 0; }

            private void Wait(float seconds, object then, int mine)
            {
                play.After(seconds, () =>
                {
                    if (run != mine) return;
                    done++;
                    bool last = loops > 0 && done >= loops;
                    play.Safely(() => { if (then != null) Script.Call(then, this); });
                    if (run != mine) return;
                    if (last) Stop(); else Wait(seconds, then, mine);
                });
            }
        }

        private class Managed : Obj
        {
            public readonly List<TimerObj> Timers = new List<TimerObj>();
            public Managed(PlayState play) { }
            public override object Call(string name, object[] a)
            {
                if (name == "clear" || name == "destroy") { foreach (var t in Timers) t.Stop(); Timers.Clear(); }
                return null;
            }
        }

        private class Beats : Obj
        {
            private readonly PlayState play;
            private readonly List<object> heard = new List<object>();
            private int beat = -1;
            public Beats(PlayState play) { this.play = play; }
            public override object Get(string name) { return name == "onBeatHit" ? new Signal(f => heard.Add(f)) : null; }
            public override object Call(string name, object[] a)
            {
                if (name != "update") return null;
                int now = (int)(Script.Num(a[0]) / 400);
                if (now == beat) return null;
                beat = now;
                foreach (var f in heard) play.Safely(() => Script.Call(f));
                return null;
            }
        }

        private int runs;
        private string Mix { get { return song.Mix != "" ? song.Mix : song.End == "-erect" ? "erect" : "default"; } }

        private class TweenObj : Obj
        {
            public PlayState Play;
            public Obj Of;
            public object Target, Done;
            public bool Over;
            public readonly Dictionary<string, double[]> Parts = new Dictionary<string, double[]>();

            public void Move(float p)
            {
                if (Over) return;
                foreach (var part in Parts)
                {
                    object value = part.Value[0] + (part.Value[1] - part.Value[0]) * p;
                    int dot = part.Key.IndexOf('.');
                    if (dot < 0) Of.Set(part.Key, value);
                    else { var inner = Of.Get(part.Key.Substring(0, dot)) as Obj; if (inner != null) inner.Set(part.Key.Substring(dot + 1), value); }
                }
            }

            public void End(bool tell)
            {
                if (Over) return;
                Over = true;
                Play.jobsLeft--;
                Play.scriptTweens.Remove(this);
                if (tell && Done != null) Play.Safely(() => Script.Call(Done, this));
            }

            public override object Get(string name) { return name == "active" ? !Over : name == "finished" ? (object)Over : null; }
            public override object Call(string name, object[] a) { if (name == "cancel" || name == "destroy") End(false); return null; }
        }

        private readonly List<TweenObj> scriptTweens = new List<TweenObj>();

        private class TweenTool : Obj
        {
            private readonly PlayState play;
            private readonly List<TweenObj> mine = new List<TweenObj>();
            private bool active = true;
            public TweenTool(PlayState play) { this.play = play; }

            public override object Get(string name) { return name == "active" ? (object)active : name == "globalManager" ? this : null; }
            public override bool Set(string name, object v) { if (name == "active") active = Script.True(v); return true; }

            public override object Call(string name, object[] a)
            {
                switch (name)
                {
                    case "tween": return Start(a);
                    case "angle":
                        return Start(new[] { new Number((Fn)(v => { ((Obj)a[0]).Set("angle", v[0]); return null; })) { Owner = a[0], Value = Script.Num(a[1]) }, new Bag().With("value", a[2]), a[3], a.Length > 4 ? a[4] : null });
                    case "quadPath":
                        var pts = ((List<object>)a[1]).Cast<Point>().ToList();
                        return Start(new[] { new Number((Fn)(v =>
                        {
                            float t = (float)Script.Num(v[0]), u = 1 - t;
                            ((Obj)a[0]).Set("x", (double)(u * u * pts[0].X + 2 * u * t * pts[1].X + t * t * pts[2].X));
                            ((Obj)a[0]).Set("y", (double)(u * u * pts[0].Y + 2 * u * t * pts[1].Y + t * t * pts[2].Y));
                            return null;
                        })) { Owner = a[0] }, new Bag().With("value", 1.0), a[2], a.Length > 4 ? a[4] : null });
                    case "num":
                        var fn = a.Length > 4 ? a[4] : null;
                        var box = new Number(fn) { Value = Script.Num(a[0]) };
                        return Start(new[] { box, new Bag().With("value", a[1]), a.Length > 2 ? a[2] : 1.0, a.Length > 3 ? a[3] : null });
                    case "color":
                        return a[0] is Obj ? Start(new[] { new Blend((Obj)a[0], (long)Script.Num(a[2]), (long)Script.Num(a[3])), new Bag().With("value", 1.0), a[1], a.Length > 4 ? a[4] : null }) : null;
                    case "cancelTweensOf": foreach (var t in play.scriptTweens.Where(t => t.Target == a[0]).ToList()) t.End(false); return null;
                    case "completeTweensOf": foreach (var t in play.scriptTweens.Where(t => t.Target == a[0]).ToList()) { t.Move(1); t.End(true); } return null;
                    case "forEach": mine.RemoveAll(t => t.Over); foreach (var t in mine.ToList()) Script.Call(a[0], t); return null;
                    case "clear": case "destroy": foreach (var t in mine) t.End(false); mine.Clear(); return null;
                }
                return null;
            }

            private class Number : Obj
            {
                private readonly object then;
                public double Value;
                public object Owner;
                public Number(object then) { this.then = then; }
                public override object Get(string name) { return Value; }
                public override bool Set(string name, object v) { Value = Script.Num(v); if (then != null) Script.Call(then, v); return true; }
            }

            private class Blend : Obj
            {
                private readonly Obj of;
                private readonly long from, to;
                private double at;
                public Blend(Obj of, long from, long to) { this.of = of; this.from = from; this.to = to; }
                public override object Get(string name) { return at; }
                public override bool Set(string name, object v)
                {
                    at = Script.Num(v);
                    long c = 0;
                    for (int shift = 16; shift >= 0; shift -= 8) c |= (long)(((from >> shift) & 255) + (((to >> shift) & 255) - ((from >> shift) & 255)) * at) << shift;
                    return of.Set("color", (double)c);
                }
            }

            private object Start(object[] a)
            {
                var of = a[0] as Obj;
                var to = a.Length > 1 ? a[1] as Bag : null;
                if (of == null || to == null) return null;
                var with = (a.Length > 3 ? a[3] as Bag : null) ?? new Bag();
                var t = new TweenObj { Play = play, Of = of, Target = of is Number ? ((Number)of).Owner ?? of : of, Done = with["onComplete"] };
                float seconds = Math.Max(0.001f, (float)Script.Num(a.Length > 2 ? a[2] : null, 1));
                var fn = with["ease"];
                Func<float, float> ease = p => fn == null ? p : (float)Script.Num(Script.Call(fn, (double)p), p);
                foreach (var f in to.Fields)
                {
                    int dot = f.Key.IndexOf('.');
                    var from = dot < 0 ? of.Get(f.Key) : Script.Member(of.Get(f.Key.Substring(0, dot)), f.Key.Substring(dot + 1));
                    if (f.Value is Bag)
                    {
                        foreach (var g in ((Bag)f.Value).Fields) t.Parts[f.Key + "." + g.Key] = new[] { Script.Num(Script.Member(of.Get(f.Key), g.Key)), Script.Num(g.Value) };
                        continue;
                    }
                    t.Parts[f.Key] = new[] { Script.Num(from), Script.Num(f.Value) };
                }
                play.jobsLeft++;
                play.scriptTweens.Add(t);
                mine.Add(t);
                play.Tween(seconds, ease, p => play.Safely(() => { t.Move(p); if (with["onUpdate"] != null && !t.Over) Script.Call(with["onUpdate"], t); }), (float)Script.Num(with["startDelay"]), () => t.End(true));
                return t;
            }
        }

        private class FlixelObj : Obj
        {
            private readonly PlayState play;
            private readonly Bag random, sound;
            public FlixelObj(PlayState play)
            {
                this.play = play;
                random = Keep("bool", (Fn)(a => Util.Rng.NextDouble() * 100 < Script.Num(a.Length > 0 ? a[0] : null, 50)),
                              "int", (Fn)(a => (double)Util.Int((int)Script.Num(a[0]), (int)Script.Num(a[1]))), "float", (Fn)(a => (double)Util.Float((float)Script.Num(a.Length > 0 ? a[0] : null), (float)Script.Num(a.Length > 1 ? a[1] : null, 1))),
                              "getObject", (Fn)(a => { var l = (List<object>)a[0]; return l[Util.Int(0, l.Count - 1)]; }));
                sound = Keep("play", (Fn)(a => play.Sound(a, true)), "load", (Fn)(a => play.Sound(a, false)), "music", null, "list", new List<object>());
            }

            public override object Get(string name)
            {
                switch (name)
                {
                    case "width": return (double)Game.Width;
                    case "height": return (double)Game.Height;
                    case "camera": return play.gameCam;
                    case "state": return play.playObj;
                    case "random": return random;
                    case "sound": return sound;
                    case "console": return Keep("registerObject", (Fn)(a => null));
                    case "elapsed": return 1 / 60.0;
                    case "onMobile": return false;
                }
                return null;
            }
        }

        private class CameraObj : Obj
        {
            private readonly PlayState play;
            private readonly Camera cam;
            private readonly bool world;
            private int fades;
            public float Alpha = 1;
            public CameraObj(PlayState play, Camera cam, bool world) { this.play = play; this.cam = cam; this.world = world; }
            public Camera Cam { get { return cam; } }
            public bool World { get { return world; } }
            public PlayState Owner;
            private float veil;
            private uint color;
            private float Veil { set { if (world) play.veil = value; else veil = value; } }
            public void DrawVeil() { if (veil > 0) Util.Rect(0, 0, Game.Width, Game.Height, color, veil); }

            public override object Get(string name)
            {
                switch (name)
                {
                    case "zoom": return (double)cam.Zoom;
                    case "visible": return cam.Visible;
                    case "alpha": return (double)Alpha;
                    case "width": return (double)Game.Width;
                    case "height": return (double)Game.Height;
                    case "scroll": return new Point(() => cam.ScrollX, () => cam.ScrollY, (x, y) => { cam.ScrollX = x; cam.ScrollY = y; });
                }
                return null;
            }

            public override bool Set(string name, object v)
            {
                switch (name)
                {
                    case "zoom":
                        cam.Zoom = (float)Script.Num(v, 1);
                        if (world) { play.zoom = cam.Zoom; play.bop = 1; play.zoomTween++; }
                        break;
                    case "visible": cam.Visible = Script.True(v); break;
                    case "alpha": Alpha = (float)Script.Num(v); if (!world) cam.Visible = Alpha > 0.01f; break;
                }
                return true;
            }

            public override object Call(string name, object[] a)
            {
                Func<int, double, double> arg = (i, other) => a.Length > i ? Script.Num(a[i], other) : other;
                switch (name)
                {
                    case "shake": play.Shake((float)arg(0, 0.05), (float)arg(1, 0.5)); return null;
                    case "flash": case "fade":
                        bool away = name == "flash" || (a.Length > 2 && Script.True(a[2]));
                        object then = name == "flash" ? (a.Length > 2 ? a[2] : null) : a.Length > 3 ? a[3] : null;
                        int mine = ++fades;
                        color = (uint)((long)arg(0, name == "flash" ? 0xFFFFFF : 0) & 0xFFFFFF);
                        if (world) play.veilColor = color;
                        Veil = away ? 1 : 0.001f;
                        play.Tween(Math.Max(0.001f, (float)arg(1, 1)), Ease.Linear, p => { if (mine == fades) Veil = away ? 1 - p : Math.Max(0.001f, p); }, 0, () => { if (then != null) play.Safely(() => Script.Call(then)); });
                        return null;
                    case "stopFX": fades++; Veil = 0; play.shakeTime = 0; return null;
                    case "stopFade": case "stopFlash": fades++; Veil = 0; return null;
                    case "stopShake": play.shakeTime = 0; return null;
                    case "focusOn":
                        var p2 = a[0] as Point;
                        if (p2 != null) cam.FocusOn(p2.X, p2.Y);
                        return null;
                    case "snapToTarget": cam.FocusOn(cam.TargetX, cam.TargetY); return null;
                }
                return null;
            }
        }

        private class StageObj : Obj
        {
            private readonly PlayState play;
            public StageObj(PlayState play) { this.play = play; }

            public override object Get(string name)
            {
                switch (name)
                {
                    case "id": case "stageId": return play.stage;
                    case "camZoom": return (double)play.defaultZoom;
                }
                return null;
            }

            public override bool Set(string name, object v)
            {
                if (name != "camZoom") return false;
                play.zoom = play.defaultZoom = (float)Script.Num(v, 1);
                return true;
            }

            public override object Call(string name, object[] a)
            {
                Sprite s;
                switch (name)
                {
                    case "getNamedProp": return play.props.TryGetValue(Script.Str(a[0]), out s) ? SpriteObj.For(s) : null;
                    case "getDad": case "getOpponent": return play.dad.Script;
                    case "getBoyfriend": case "getPlayer": return play.bf.Script;
                    case "getGirlfriend": return play.gf.Script;
                    case "getCharacter": return a[0] as string == "dad" ? play.dad.Script : a[0] as string == "gf" ? play.gf.Script : play.bf.Script;
                    case "add": play.AddToStage(a[0]); return a[0];
                    case "remove": play.TakeOut(a[0]); return a[0];
                    case "refresh": play.SortStage(); return null;
                }
                return null;
            }
        }

        private class StageThing : IThing
        {
            public readonly Thing Of;
            public StageThing(Thing of) { Of = of; }
            public void Update(float dt) { Of.Update(dt); }
            public void Draw(Camera cam) { if (Of.Where == null || ((CameraObj)Of.Where).World) Of.Draw(cam); }
        }

        private void AddToStage(object o)
        {
            var t = Thing.Of(o);
            if (t == null) return;
            Layer((int)t.Z, new StageThing(t));
            if (World.Count > 0) SortStage();
        }

        private void TakeOut(object o)
        {
            var t = Thing.Of(o);
            if (t == null) return;
            extras.RemoveAll(x => Thing.Of(x) == t);
            layers.RemoveAll(l => Under(l.Value) == t);
            World.RemoveAll(x => Under(x) == t);
        }

        private static Thing Under(IThing x) { return x is StageThing ? ((StageThing)x).Of : x is Sprite ? Thing.Of(((Sprite)x).Script) : null; }

        private int Depth(KeyValuePair<int, IThing> l)
        {
            var t = Under(l.Value);
            return t == null || t.Z == 0 ? l.Key : (int)t.Z;
        }

        private void SortStage()
        {
            var mine = new HashSet<IThing>(layers.Select(l => l.Value));
            var rest = World.Where(x => !mine.Contains(x)).ToList();
            World.Clear();
            World.AddRange(layers.OrderBy(Depth).Select(l => l.Value).Where(x => !(x is Sprite && ((Sprite)x).Dead)));
            World.AddRange(rest);
        }

        private class PlayObj : Obj
        {
            private readonly PlayState play;
            private readonly Bag own = new Bag();
            public PlayObj(PlayState play) { this.play = play; }

            public override object Get(string name)
            {
                switch (name)
                {
                    case "currentSong": return Keep("id", play.song.Key, "songName", play.song.Name);
                    case "currentChart": return Keep("variation", play.Mix, "scrollSpeed", play.song.Speed, "stage", play.stage, "songName", play.song.Name);
                    case "currentVariation": return play.Mix;
                    case "currentDifficulty": return new[] { "easy", "normal", "hard", "erect", "nightmare" }[play.song.Difficulty];
                    case "currentStage": return (object)play.stageScript ?? play.stageObj;
                    case "currentStageId": return play.stage;
                    case "currentConversation": return play.talk == null ? null : play.talk.Self;
                    case "camGame": return play.gameCam;
                    case "camHUD": return play.hudCam;
                    case "camCutscene": case "camCutouts": case "camPause": return play.cutCam;
                    case "stageZoom": case "defaultCameraZoom": case "currentCameraZoom": return (double)play.defaultZoom;
                    case "health": return (double)play.health;
                    case "songScore": return (double)play.points;
                    case "isBotPlayMode": return Botplay;
                    case "isGamePaused": return play.paused;
                    case "startingSong": return !play.songPlaying;
                    case "cameraFollowPoint": return new Point(() => play.Cam.TargetX, () => play.Cam.TargetY, (x, y) => { play.Cam.TargetX = x; play.Cam.TargetY = y; });
                    case "iconP1": return SpriteObj.For(play.iconP1);
                    case "iconP2": return SpriteObj.For(play.iconP2);
                    case "healthBarBG": return SpriteObj.For(play.barBack);
                    case "vocals": return new Voice(play);
                    case "controls": return new Pad();
                }
                return own.Get(name);
            }

            private class Pad : Obj
            {
                public override object Get(string name)
                {
                    switch (name)
                    {
                        case "CUTSCENE_ADVANCE": case "ACCEPT": return Keys.Pressed(Key.Accept);
                        case "BACK": return Keys.Pressed(Key.Back);
                    }
                    return false;
                }
                public override object Call(string name, object[] a) { return name == "getDialogueNameFromToken" ? "A" : null; }
            }

            private class Voice : Obj
            {
                private readonly PlayState play;
                public Voice(PlayState play) { this.play = play; }
                public override object Get(string name) { return play.audio == null ? 1.0 : (double)play.audio.VoiceVolume; }
                public override bool Set(string name, object v) { if (play.audio != null) { if (name == "opponentVolume") play.audio.OtherVolume = (float)Script.Num(v, 1); else play.audio.VoiceVolume = (float)Script.Num(v, 1); } return true; }
            }

            public override bool Set(string name, object v)
            {
                switch (name)
                {
                    case "health": play.health = (float)Script.Num(v, 1); return true;
                    case "songScore": play.points = (int)Script.Num(v); return true;
                    case "defaultCameraZoom": case "stageZoom": play.zoom = play.defaultZoom = (float)Script.Num(v, 1); return true;
                    case "cameraZoomRate": play.bopEvery = Math.Max(1, (int)Script.Num(v, 4)); return true;
                }
                return own.Set(name, v);
            }

            public override object Call(string name, object[] a)
            {
                switch (name)
                {
                    case "add": if (Thing.Of(a[0]) != null && !play.extras.Contains(a[0])) play.extras.Add(a[0]); return a[0];
                    case "remove": play.TakeOut(a[0]); return a[0];
                    case "refresh": return null;
                    case "startConversation": play.StartTalk(Script.Str(a[0])); return null;
                    case "startCountdown": play.BeginCountdown(); return null;
                    case "onConversationComplete": play.EndTalk(); return null;
                    case "endSong": play.EndSong(); return null;
                    case "resetCamera": play.Cam.FocusOn(play.Cam.TargetX, play.Cam.TargetY); return null;
                    case "tweenCameraZoom": play.ZoomTo((float)Script.Num(a[0], 1) * (a.Length > 2 && Script.True(a[2]) ? 1 : play.defaultZoom), a.Length > 1 ? (float)Script.Num(a[1]) : 0, Linearly(a)); return null;
                    case "tweenCameraToPosition": play.Pan((float)Script.Num(a[0]), (float)Script.Num(a[1]), a.Length > 2 ? (float)Script.Num(a[2]) : 0, Linearly(a)); return null;
                }
                return own.Call(name, a);
            }

            private static Func<float, float> Linearly(object[] a)
            {
                var f = a.Length > 3 ? a[3] as Fn : null;
                return p => f == null ? p : (float)Script.Num(f(new object[] { (double)p }), p);
            }
        }
    }
}
