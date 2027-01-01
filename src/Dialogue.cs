using System;
using System.Collections.Generic;
using System.Linq;

namespace FNF
{
    public class Cover : IThing
    {
        public uint Color; public float Alpha = 1;
        public Cover(uint color) { Color = color; }
        public void Update(float dt) { }
        public void Draw(Camera cam) { if (Alpha > 0) Util.Rect(0, 0, Game.Width, Game.Height, Color, Math.Min(1, Alpha)); }
    }

    public class Trail : IThing
    {
        private readonly Sprite who;
        private readonly List<Sprite.Snapshot> past = new List<Sprite.Snapshot>();
        private float wait;
        public Trail(Sprite who) { this.who = who; }
        public void Update(float dt)
        {
            if ((wait += dt) < 24 / 60f) return;
            wait -= 24 / 60f;
            past.Insert(0, who.Snap());
            if (past.Count > 4) past.RemoveAt(4);
        }
        public void Draw(Camera cam)
        {
            for (int i = past.Count - 1; i >= 0; i--) who.DrawSnapshot(cam, past[i], 0.3f - 0.069f * i);
        }
    }

    public class DialogueBox : IThing
    {
        public static IEnumerable<string> Images(string song)
        {
            yield return "weeb/senpaiPortrait"; yield return "weeb/bfPortrait"; yield return "weeb/pixelUI/hand_textbox";
            yield return "weeb/pixelUI/dialogueBox-" + BoxName(song);
            if (song == "thorns") { yield return "weeb/spiritFaceForward"; yield return "weeb/senpaiCrazy"; }
        }
        private static string BoxName(string song) { return song == "senpai" ? "pixel" : song == "roses" ? "senpaiMad" : "evil"; }

        private readonly string song;
        private readonly List<string> lines;
        private readonly Action finished;
        private readonly Cover back = new Cover(0xB3DFD8) { Alpha = 0 };
        private readonly Sprite left, right, box, face, hand;
        private readonly Text shadow, words;
        private string full = "";
        private float typing, backTimer, endTimer;
        private int shown, backSteps, endSteps;
        private bool open, ending;
        public bool Done { get; private set; }

        public DialogueBox(string song, List<string> lines, Action finished)
        {
            this.song = song; this.lines = lines; this.finished = finished;
            left = Portrait(-20, "weeb/senpaiPortrait", "portraitEnter");
            left.ScreenCenterX();
            right = Portrait(0, "weeb/bfPortrait", "Boyfriend portrait enter");
            string prefix = song == "senpai" ? "Text Box Appear" : song == "roses" ? "SENPAI ANGRY IMPACT SPEECH" : "Spirit Textbox spawn";
            if (song == "roses") Assets.Play("ANGRY_TEXT_BOX");
            if (song == "thorns") { face = new Sprite(320, 170).Scroll(0); face.SetAtlas(Assets.Sparrow("weeb/spiritFaceForward")); face.SetSize((int)(face.Width * 6)); face.Smooth = false; }
            box = new Sprite(-20, 45).Scroll(0);
            box.SetAtlas(Assets.Sparrow("weeb/pixelUI/dialogueBox-" + BoxName(song)));
            box.AddByPrefix("open", prefix, 24, false).AddByIndices("normal", prefix + " instance 1", new[] { song == "thorns" ? 11 : 4 }).Play("open");
            box.Smooth = false;
            box.Resize(6 * 0.9f);
            box.ScreenCenterX();
            hand = new Sprite(Game.Width * 0.9f, Game.Height * 0.9f, "weeb/pixelUI/hand_textbox").Scroll(0);
            hand.Smooth = false;
            shadow = new Text(242, 502, "", 32, "pixel") { Color = song == "thorns" ? 0u : 0xD89494 };
            words = new Text(240, 500, "", 32, "pixel") { Color = song == "thorns" ? 0xFFFFFFu : 0x3F2021 };
            if (song == "thorns") left.Tint(0);
        }

        private static Sprite Portrait(float x, string sheet, string prefix)
        {
            var s = new Sprite(x, 40).Scroll(0);
            s.SetAtlas(Assets.Sparrow(sheet));
            s.AddByPrefix("enter", prefix, 24, false);
            s.Smooth = false;
            s.Resize(6 * 0.9f);
            s.Visible = false;
            return s;
        }

        private void NextLine()
        {
            var p = lines[0].Split(new[] { ':' }, 3);
            string who = p.Length > 2 ? p[1] : "", text = p.Length > 2 ? p[2].Trim() : lines[0];
            full = words.Wrap(text, Game.Width * 0.6f);
            shown = 0; typing = 0;
            var talking = who == "bf" ? right : left;
            var quiet = who == "bf" ? left : right;
            quiet.Visible = false;
            if (!talking.Visible) { talking.Visible = true; talking.Play("enter", true); }
        }

        public void Update(float dt)
        {
            if (Done) return;
            if (!ending && backSteps < 5 && (backTimer += dt) >= 0.83f) { backTimer = 0; backSteps++; back.Alpha = Math.Min(0.7f, back.Alpha + 0.14f); }
            left.Update(dt); right.Update(dt); box.Update(dt);
            if (!open && box.AnimFinished) { open = true; box.Play("normal"); NextLine(); }

            if (open && shown < full.Length && (typing += dt) >= 0.04f)
            {
                while (typing >= 0.04f && shown < full.Length) { typing -= 0.04f; shown++; }
                Assets.Play("pixelText", 0.6f);
            }
            words.Value = shadow.Value = full.Substring(0, shown);

            if (open && !ending && Keys.Any)
            {
                Assets.Play("clickText", 0.8f);
                if (lines.Count > 1) { lines.RemoveAt(0); NextLine(); }
                else
                {
                    ending = true;
                    left.Visible = right.Visible = false;
                    if (song != "roses") Music.Fade(2.2f, Music.Volume, 0);
                }
            }
            if (!ending) return;
            endTimer += dt;
            if (endSteps < 5 && endTimer >= 0.2f * (endSteps + 1))
            {
                endSteps++;
                box.Alpha -= 0.2f; words.Alpha -= 0.2f; shadow.Alpha = words.Alpha; back.Alpha -= 0.14f;
            }
            if (endTimer >= 1.2f) { Done = true; finished(); }
        }

        public void Draw(Camera cam)
        {
            if (Done) return;
            back.Draw(cam);
            if (song != "roses") left.Draw(cam);
            right.Draw(cam);
            if (face != null && !ending) face.Draw(cam);
            box.Draw(cam);
            if (!ending) hand.Draw(cam);
            shadow.Draw(cam); words.Draw(cam);
        }
    }

    public partial class PlayState
    {
        private DialogueBox dialogue;
        private Cover white;
        private const float SenpaiDiesSeconds = 7.33f;
        private readonly bool skipIntro;

        protected bool HasCutscenes { get { return (StoryMode || Options.FreeplayCutscenes) && !skipIntro; } }
        private bool HasDialogue { get { return HasCutscenes && pixel && (song.Key == "senpai" || song.Key == "roses" || song.Key == "thorns"); } }

        protected virtual void Intro()
        {
            if (HasCutscenes && song.Key == "winter-horrorland") { HorrorlandIntro(); return; }
            if (HasFilm) { TankIntro(); return; }
            if (!HasDialogue) { BeginCountdown(); return; }

            string talkFile = song.Key == "roses" && !Options.Naughty ? "roses-censored" : song.Key;
            var lines = Library.Json("dialogue/conversations/" + talkFile)["dialogue"]
                .Select(l => (string)l["speaker"] == "bf-pixel" ? ":bf:" + string.Concat(l["text"]) : ":dad:" + string.Concat(l["text"])).ToList();
            if (song.Key == "senpai") Music.Play("assets/music/Lunchbox.ogg", 0);
            if (song.Key == "thorns") Music.Play("assets/music/LunchboxScary.ogg", 0);
            if (song.Key != "roses") Music.Fade(1, 0, 0.8f); else Assets.Play("ANGRY");

            Action talk = () => dialogue = new DialogueBox(song.Key, lines, () => { dialogue = null; Hud.Visible = true; StartCountdown(); });
            if (song.Key == "senpai")
            {
                var black = new Cover(0);
                World.Add(black);
                After(0.3f, () => black.Alpha -= 0.15f, 7);
                After(2.1f, () => { World.Remove(black); talk(); });
            }
            else if (song.Key == "roses") After(2.1f, talk);
            else ThornsIntro(talk);
        }

        private void ThornsIntro(Action talk)
        {
            Hud.Visible = false;
            var red = new Cover(0xff1b31);
            World.Add(red);
            After(2.1f, () =>
            {
                var senpai = new Sprite().Scroll(0);
                senpai.SetAtlas(Assets.Sparrow("weeb/senpaiCrazy"));
                senpai.AddByPrefix("idle", "Senpai Pre Explosion", 24, false);
                senpai.Smooth = false;
                senpai.Resize(6);
                senpai.ScreenCenter();
                senpai.Alpha = 0;
                World.Add(senpai);
                After(0.3f, () => senpai.Alpha = Math.Min(1, senpai.Alpha + 0.15f), 7);
                After(2.1f, () =>
                {
                    senpai.Play("idle");
                    Assets.Play("Senpai_Dies");
                    white = new Cover(0xFFFFFF) { Alpha = 0 };
                    Tween(1.6f, Ease.Linear, p => white.Alpha = p, 3.2f);
                    After(SenpaiDiesSeconds, () =>
                    {
                        World.Remove(senpai); World.Remove(red);
                        white = null;
                        talk();
                    });
                });
            });
        }

        private void HorrorlandIntro()
        {
            var black = new Cover(0);
            World.Add(black);
            Hud.Visible = false;
            After(0.1f, () =>
            {
                World.Remove(black);
                Assets.Play("Lights_Turn_On");
                Cam.TargetY = -2050;
                Cam.TargetX += 200;
                Cam.FocusOn(Cam.TargetX, Cam.TargetY);
                Cam.Zoom = 1.5f;
                After(0.8f, () =>
                {
                    Hud.Visible = true;
                    Cam.TargetX = dad.FocusX;
                    Cam.TargetY = dad.FocusY;
                    Tween(2.5f, Ease.QuadInOut, p => Cam.Zoom = 1.5f + (defaultZoom - 1.5f) * p, 0, StartCountdown);
                });
            });
        }
    }
}
