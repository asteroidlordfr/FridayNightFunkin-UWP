using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace FNF
{
    public class Portrait : SpriteObj
    {
        public readonly string Id;
        private readonly List<AnimData> anims;
        private float x, y;

        public Portrait(string id, JObject j) : base(new Sprite())
        {
            Id = id;
            string sheet = Library.Path((string)j["assetPath"]);
            anims = AnimData.Read(j["animations"]);
            Sparrow(sheet);
            if (Platform.I.Has("assets/images/" + sheet + ".xml")) S.AddAnims(anims);
            S.Scroll(0);
            S.Smooth = !((bool?)j["isPixel"] ?? false);
            S.FlipX = (bool?)j["flipX"] ?? false;
            S.FlipY = (bool?)j["flipY"] ?? false;
            S.ScaleX = S.ScaleY = (float?)j["scale"] ?? 1;
            S.UpdateHitbox();
            var at = Library.Pair(j["offsets"], 0, 0);
            S.X = x = at[0];
            S.Y = y = at[1];
        }

        public bool FarLeft { get { return x + S.Width / 2 < Game.Width / 6f; } }

        public void Center(float width, float height)
        {
            x += (Game.Width - width) / 2; y += (Game.Height - height) / 2;
            S.X = x; S.Y = y;
        }

        public void Pose(string name, bool again = false)
        {
            if (name == null) return;
            while (!S.HasAnim(name) && name.Contains("-")) name = name.Substring(0, name.LastIndexOf('-'));
            if (!S.HasAnim(name)) name = "idle";
            if (!S.HasAnim(name)) return;
            S.Play(name, again);
            var a = anims.First(p => p.Name == name);
            S.X = x + a.X;
            S.Y = y + a.Y;
        }

        public override object Get(string name) { return name == "id" ? Id : base.Get(name); }
        public override object Call(string name, object[] a)
        {
            if (name == "playAnimation") { Pose(a[0] as string, a.Length > 1 && Script.True(a[1])); return null; }
            return base.Call(name, a);
        }

        public static JObject Json(string folder, string id)
        {
            return id != null && Platform.I.Has("assets/data/dialogue/" + folder + "/" + id + ".json") ? Library.Json("dialogue/" + folder + "/" + id) : null;
        }
    }

    public class TalkBox : Portrait
    {
        private readonly Text words, shadow;
        private readonly float textX, textY, width, shadowBy;
        private string full = "";
        private int shown;
        private float typing;
        private bool going;
        public object Sounds = new List<object> { new SoundObj("assets/sounds/pixelText.ogg", 0.6f, false) };
        public Action Typed;

        public TalkBox(string id, JObject j) : base(id, j)
        {
            var t = j["text"];
            var at = Library.Pair(t["offsets"], 0, 0);
            textX = at[0]; textY = at[1];
            width = (float?)t["width"] ?? 300;
            shadowBy = (float?)t["shadowWidth"] ?? 2;
            string font = Text.Family((string)t["fontFamily"]);
            float size = (float?)t["size"] ?? 32;
            words = new Text(0, 0, "", size, font) { Color = Rgb((string)t["color"], 0xFFFFFF) };
            shadow = new Text(0, 0, "", size, font) { Color = Rgb((string)t["shadowColor"], 0), Visible = shadowBy > 0 && t["shadowColor"] != null };
        }

        public static uint Rgb(string s, uint other)
        {
            uint v;
            return s != null && uint.TryParse(s.Replace("#", "").Replace("0x", ""), NumberStyles.HexNumber, null, out v) ? v & 0xFFFFFF : other;
        }

        public void Say(string line, bool more)
        {
            string before = more ? full : "";
            full = words.Wrap(before.Replace("\n", " ") + line, width);
            shown = more ? before.Length : 0;
            typing = 0;
            going = true;
        }

        public void Skip()
        {
            if (!going) return;
            shown = full.Length;
            going = false;
            if (Typed != null) Typed();
        }

        public override object Get(string name)
        {
            if (name == "textDisplay") return new Typing(this);
            return base.Get(name);
        }

        private class Typing : Obj
        {
            private readonly TalkBox box;
            public Typing(TalkBox box) { this.box = box; }
            public override object Get(string name) { return name == "sounds" ? box.Sounds : name == "text" ? box.words.Value : null; }
            public override bool Set(string name, object v)
            {
                if (name == "sounds") box.Sounds = v;
                else if (name == "color") box.words.Color = (uint)((long)Script.Num(v) & 0xFFFFFF);
                return true;
            }
        }

        public override void Update(float dt)
        {
            base.Update(dt);
            if (!going) return;
            typing += dt;
            if (typing < 0.05f) return;
            while (typing >= 0.05f && shown < full.Length) { typing -= 0.05f; shown++; }
            var list = Sounds as List<object>;
            if (list != null && list.Count > 0)
            {
                var s = list[Util.Int(0, list.Count - 1)] as SoundObj;
                if (s != null) s.Play();
            }
            if (shown >= full.Length) Skip();
        }

        public override void Draw(Camera cam, float alpha = 1)
        {
            base.Draw(cam, alpha);
            words.Value = shadow.Value = full.Substring(0, Math.Min(shown, full.Length));
            words.X = S.X + textX; words.Y = S.Y + textY;
            shadow.X = words.X + shadowBy; shadow.Y = words.Y + shadowBy;
            words.Alpha = shadow.Alpha = S.Alpha * alpha;
            shadow.Draw(cam);
            words.Draw(cam);
        }
    }

    public class Talk : GroupObj
    {
        private enum Step { Start, Opening, Speaking, Idle, Ending }

        public readonly string Id;
        public Obj Self;
        public Action Ended;
        public Func<string, Bag, bool> Tell = (n, e) => false;
        private readonly JObject data;
        private readonly JArray entries;
        private Step step;
        private int entry, line;
        private Portrait speaker;
        private TalkBox box;
        private SoundObj music;
        private Sprite backdrop;
        private float backdropAlpha = 1, backdropTime, backdropLength, musicIn, outro = -1, outroLength, fade = 1;
        private object complete;
        private bool centered;
        public bool Over { get; private set; }

        public Talk(string id)
        {
            Id = id;
            Self = this;
            data = Portrait.Json("conversations", id);
            entries = (JArray)data["dialogue"];
        }

        public static IEnumerable<string> Images(string id)
        {
            var data = Portrait.Json("conversations", id);
            if (data == null) yield break;
            foreach (var pair in new[] { new[] { "speaker", "speakers" }, new[] { "box", "boxes" } })
                foreach (var who in data["dialogue"].Select(d => (string)d[pair[0]]).Distinct())
                {
                    var j = Portrait.Json(pair[1], who);
                    string sheet = j == null ? null : Library.Path((string)j["assetPath"]);
                    if (sheet != null && Platform.I.Has("assets/images/" + sheet + ".png")) yield return sheet;
                }
        }

        private JToken Entry { get { return entry < entries.Count ? entries[entry] : null; } }
        private List<string> Lines { get { var t = Entry["text"]; return t.Type == JTokenType.Array ? t.Select(x => (string)x).ToList() : new List<string> { (string)t }; } }

        public override object Get(string name)
        {
            switch (name)
            {
                case "id": return Id;
                case "currentDialogueEntry": return (double)entry;
                case "currentDialogueLine": return (double)line;
                case "currentDialogueEntryCount": return (double)entries.Count;
                case "currentDialogueLineString": return Entry == null ? null : Lines[line];
                case "currentSpeaker": return speaker;
                case "currentDialogueBox": return box;
                case "music": return music;
                case "completeCallback": return complete;
                case "backdrop": return SpriteObj.For(backdrop);
            }
            return base.Get(name);
        }

        public override bool Set(string name, object v)
        {
            switch (name)
            {
                case "music": music = v as SoundObj; if (music != null && !Script.True(music.Get("isPlaying"))) music.Play(); return true;
                case "completeCallback": complete = v; return true;
                case "currentDialogueEntry": entry = (int)Script.Num(v); return true;
            }
            return base.Set(name, v);
        }

        public override object Call(string name, object[] a)
        {
            switch (name)
            {
                case "onCreate": entry = line = 0; step = Step.Start; Send("onDialogueStart", false); return null;
                case "startConversation": Send("onDialogueStart", true); return null;
                case "onDialogueStart": Open(); return null;
                case "onDialogueLine": if (!Stopped(a)) Next(); return null;
                case "onDialogueCompleteLine": if (!Stopped(a) && box != null) box.Skip(); return null;
                case "onDialogueSkip": if (!Stopped(a)) Send("onDialogueEnd", false); return null;
                case "onDialogueEnd": step = Step.Ending; return null;
                case "advanceConversation": Advance(); return null;
                case "skipConversation": Send("onDialogueSkip", true); return null;
                case "playSpeakerAnimation": if (speaker != null) speaker.Pose((string)Entry["speakerAnimation"]); return null;
                case "playDialogueBoxAnimation": if (box != null) box.Pose((string)Entry["boxAnimation"]); return null;
                case "pauseMusic": if (music != null) music.Hold(true); return null;
                case "resumeMusic": if (music != null) music.Hold(false); return null;
                case "onUpdate": case "onDestroy": case "onScriptEvent": case "startOutro": return null;
                case "scriptCall": case "scriptGet": return null;
            }
            return base.Call(name, a);
        }

        private static bool Stopped(object[] a) { return a.Length > 0 && a[0] is Bag && Script.True(((Bag)a[0])["eventCanceled"]); }

        private void Send(string name, bool cancelable)
        {
            var e = PlayState.Event();
            e["conversation"] = Self;
            bool stop = Tell(name, e);
            if (Over || (stop && cancelable)) return;
            Self.Call(name, new object[] { e });
        }

        public void Advance()
        {
            switch (step)
            {
                case Step.Start: Send("onDialogueStart", true); break;
                case Step.Opening: case Step.Speaking: Send("onDialogueCompleteLine", true); break;
                case Step.Idle: Send("onDialogueLine", true); break;
                case Step.Ending: Finish(); break;
            }
        }

        private void Open()
        {
            var m = data["music"];
            string song = m == null ? null : (string)m["asset"];
            if (!string.IsNullOrEmpty(song))
            {
                musicIn = (float?)m["fadeTime"] ?? 0;
                music = new SoundObj("assets/music/" + Library.Path(song) + ".ogg", musicIn > 0 ? 0 : 1, true);
                music.Play();
            }
            var b = data["backdrop"];
            if (b != null && (string)b["type"] == "solid")
            {
                string color = ((string)b["color"] ?? "#FF000000").TrimStart('#');
                backdrop = new Sprite(0, 0, "gen/white") { Smooth = false }.Scroll(0);
                backdrop.ScaleX = Game.Width / (float)backdrop.FrameW; backdrop.ScaleY = Game.Height / (float)backdrop.FrameH;
                backdrop.UpdateHitbox();
                backdrop.Tint(TalkBox.Rgb(color, 0));
                backdropAlpha = color.Length == 8 ? int.Parse(color.Substring(0, 2), NumberStyles.HexNumber) / 255f : 1;
                backdropLength = (float?)b["fadeTime"] ?? 0;
                backdrop.Alpha = backdropLength > 0 ? 0 : backdropAlpha;
                Members.Add(new SpriteObj(backdrop) { Z = 10 });
                Call("refresh", null);
            }
            step = Step.Opening;
            ShowBox();
        }

        private void ShowBox()
        {
            string id = (string)Entry["box"];
            if (box == null || box.Id != id)
            {
                if (box != null) Members.Remove(box);
                var j = Portrait.Json("boxes", id);
                if (j != null)
                {
                    box = new TalkBox(id, j) { Z = 300 };
                    centered = box.FarLeft;
                    if (centered) box.Center(0, 0);
                    box.Typed = () => { if (step == Step.Speaking) step = Step.Idle; };
                    Members.Add(box);
                    Call("refresh", null);
                }
            }
            Self.Call("playDialogueBoxAnimation", new object[0]);
        }

        private void ShowSpeaker()
        {
            string id = (string)Entry["speaker"];
            if (speaker != null && speaker.Id == id) return;
            if (speaker != null) Members.Remove(speaker);
            var j = Portrait.Json("speakers", id);
            speaker = j == null ? null : new Portrait(id, j) { Z = 200 };
            if (speaker == null) return;
            if (centered) speaker.Center(speaker.S.Width, speaker.S.Height);
            Members.Add(speaker);
            Call("refresh", null);
        }

        private void Next()
        {
            if (Entry == null) return;
            if (++line < Lines.Count)
            {
                step = Step.Speaking;
                box.Say(" " + Lines[line], true);
                return;
            }
            line = 0;
            if (++entry >= entries.Count) { Send("onDialogueEnd", false); return; }
            if (step != Step.Idle) return;
            ShowBox();
            step = Step.Opening;
        }

        public override void Update(float dt)
        {
            if (Over) return;
            base.Update(dt);
            if (music != null)
            {
                if (musicIn > 0 && outro < 0)
                {
                    float v = (float)Script.Num(music.Get("volume")) + dt / musicIn;
                    if (v >= 1) { v = 1; musicIn = 0; }
                    music.Set("volume", (double)v);
                }
                music.Update();
            }
            if (backdrop != null && backdropTime < backdropLength)
            {
                backdropTime += dt;
                backdrop.Alpha = backdropAlpha * Math.Min(1, (float)Math.Floor(backdropTime / backdropLength * 10) / 10);
            }
            if (step == Step.Opening && (box == null || box.S.AnimName == "" || box.S.AnimFinished || box.S.AnimName != (string)Entry["boxAnimation"] || box.S.FrameCount == 1))
            {
                step = Step.Speaking;
                ShowSpeaker();
                Self.Call("playSpeakerAnimation", new object[0]);
                if (box != null) box.Say(Lines[line], false); else step = Step.Idle;
            }
            if (step != Step.Ending) return;
            if (outro < 0)
            {
                var o = data["outro"];
                outroLength = o != null && (string)o["type"] == "fade" ? (float?)o["fadeTime"] ?? 1 : 0;
                outro = 0;
            }
            outro += dt;
            fade = outroLength <= 0 ? 0 : 1 - Math.Min(1, (float)Math.Floor(outro / outroLength * 8) / 8);
            if (music != null && outroLength > 0) music.Set("volume", (double)Math.Max(0, 1 - outro / outroLength));
            if (outro >= outroLength) Finish();
        }

        private void Finish()
        {
            if (Over) return;
            Close();
            if (complete != null) Script.Call(complete); else if (Ended != null) Ended();
        }

        public void Hold(bool on) { if (music != null) music.Hold(on); }

        public void Close()
        {
            Over = true;
            if (music != null) music.Stop();
            Self.Call("onDestroy", new object[] { PlayState.Event() });
        }

        public override void Draw(Camera cam, float alpha = 1) { if (!Over) base.Draw(cam, fade * alpha); }
    }
}
