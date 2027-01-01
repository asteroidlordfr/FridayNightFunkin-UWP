using System;
using System.Collections.Generic;
using System.Linq;

namespace FNF
{
    public class CharacterState : State
    {
        private const string Folder = "charSelect/";
        private static readonly int[] LockTurns = { 36, 51, 64, 51, 64, 82, 82, 97, 111 };
        private static readonly string[] Plain = { "charSelectBG", "charSelectStage", "curtains", "charLight", "foregroundBlur", "dipshitBlur", "dipshitBacking", "chooseDipshit", "charSelector", "charSelectorConfirm", "charSelectorDenied", "lockedNametag" };
        private static readonly string[] Dolls = { "crowd", "barThing", "charSelectSpeakers", "gfChill", "neneChill", "lockedChill", "lock" };
        private readonly Player[] spots = new Player[9];
        private readonly Sprite[] icons = new Sprite[9];
        private readonly Dictionary<string, Sprite> people = new Dictionary<string, Sprite>(), tags = new Dictionary<string, Sprite>();
        private Sprite bg, crowd, floor, curtains, bar, light, speakers, blur, choose, chooseBack, chooseBlur, cursor, confirmed, denied, gradient, girl, man, tag;
        private readonly float[] trailX = new float[3], trailY = new float[3];
        private int column, line, beats;
        private float drop = 1, gradientY, dark = 1, lag, cursorAlpha = 1, blink, tagIn, swapIn;
        private string current, coming;
        private bool ready, chosen, leaving;
        private float wait;
        private SoundObj hiss;
        private Film film;
        private Sprite ghost;
        private List<int> fresh;
        private bool opening, firstTime;

        public CharacterState()
        {
            foreach (var p in Player.All)
            {
                int at = p.Spot;
                while (at < 9 && at >= 0 && spots[at] != null) at++;
                if (at >= 0 && at < 9) spots[at] = p;
            }
            int now = Math.Max(0, Array.IndexOf(spots, Player.Now));
            column = now % 3 - 1;
            line = now / 3 - 1;
        }

        private static string LockSkin(int i) { return Folder + "lock/spritemap1~" + LockTurns[i] + ",0,0,0"; }
        private static bool Exists(string image) { return Platform.I.Has("assets/images/" + image + ".png"); }
        private static string ManOf(string id) { return Exists(Puppet.Image(Folder + id + "Chill")) ? id + "Chill" : "lockedChill"; }
        private static string TagOf(string id) { return Folder + (id == "bf" ? "boyfriend" : id) + "Nametag"; }
        private IEnumerable<string> Puppets { get { return Dolls.Concat(spots.Where(p => p != null).Select(p => ManOf(p.Id))).Distinct().Select(n => Folder + n); } }

        public override IEnumerable<string> Images
        {
            get
            {
                return Plain.Select(n => Folder + n).Concat(Puppets.Select(Puppet.Image)).Concat(new[] { "freeplay/transitionGradient" }).Concat(Enumerable.Range(0, 9).Where(i => spots[i] == null || !Save.SeenPlayers.Contains(spots[i].Id)).Select(LockSkin).Distinct())
                    .Concat(spots.Where(p => p != null).SelectMany(p => new[] { TagOf(p.Id), FreeplayState.IconFor(p.Id) }).Where(i => i != null && Exists(i)));
            }
        }

        public override void LoadInBackground() { foreach (var p in Puppets) Puppet.Load(p); }

        private static Sprite Sheet(float x, float y, string name, string anim, bool loop = true)
        {
            var s = new Sprite(x, y);
            s.SetAtlas(Assets.Sparrow(Folder + name));
            s.AddByPrefix("idle", anim, 24, loop).Play("idle");
            return s;
        }

        private static Sprite Doll(string name, params string[] labels)
        {
            var s = new Sprite();
            s.SetPuppet(Puppet.Load(Folder + name));
            if (labels.Length == 0) { s.AddLabel("all", "", 24, true); s.Play("all"); }
            foreach (var l in labels) s.AddLabel(l, l, 24, l == "deselect loop start");
            return s;
        }

        private Sprite Person(string name, params string[] labels)
        {
            Sprite s;
            if (!people.TryGetValue(name, out s)) people[name] = s = Doll(name, labels);
            return s;
        }

        private Sprite Man(string id) { return Person(ManOf(id), "idle", "slidein", "slidein idle point", "slideout", "select", "deselect", "deselect loop start", "cannot select Label", "unlock", "death"); }
        private Sprite Girl(string id) { return Person(id == "pico" ? "neneChill" : "gfChill", "idle", "confirm", "deselect"); }

        public override void Create()
        {
            bg = new Sprite(-153, -140, Folder + "charSelectBG").Scroll(0.1f);
            crowd = Doll("crowd").Scroll(0.3f);
            floor = Sheet(-40, 391, "charSelectStage", "stage full instance 1");
            curtains = new Sprite(-47, -49, Folder + "curtains").Scroll(1.4f);
            bar = Doll("barThing").Scroll(0);
            bar.Darkens = true;
            light = new Sprite(0, 0, Folder + "charLight");
            speakers = Doll("charSelectSpeakers").Scroll(1.8f);
            blur = new Sprite(-125, 170, Folder + "foregroundBlur") { Darkens = true };
            chooseBlur = Sheet(419, -65, "dipshitBlur", "CHOOSE vertical offset instance 1").Scroll(0);
            chooseBack = Sheet(423, -17, "dipshitBacking", "CHOOSE horizontal offset instance 1").Scroll(0);
            chooseBlur.Glow = chooseBack.Glow = true;
            choose = new Sprite(426, -13, Folder + "chooseDipshit").Scroll(0);
            cursor = new Sprite(0, 0, Folder + "charSelector").Scroll(0);
            confirmed = Sheet(0, 0, "charSelectorConfirm", "cursor ACCEPTED instance 1").Scroll(0);
            denied = Sheet(0, 0, "charSelectorDenied", "cursor DENIED instance 1", false).Scroll(0);
            confirmed.Visible = denied.Visible = false;
            gradient = new Sprite(0, 0, "freeplay/transitionGradient") { FlipY = true, OriginX = 0, ScaleX = Game.Width };
            hiss = new SoundObj("assets/sounds/static loop.ogg", 0.6f, true);
            for (int i = 0; i < 9; i++)
            {
                icons[i] = Locked(i) ? MakeLock(i) : IconOf(i);
            }
            current = spots[Spot] == null ? "locked" : spots[Spot].Id;
            man = Man(current);
            man.Play("slidein");
            girl = Girl(current);
            girl.Play("idle");
            tag = Tag(current);
            for (int i = 0; i < 3; i++) { trailX[i] = AimX; trailY[i] = AimY; }
            Cam.ScrollY = -150;
            firstTime = !Save.SeenSelect;
            Save.SeenSelect = true;
            if (firstTime) film = Film.Named("introSelect");
            Music.Stop();
            if (film == null) Enter(); else film.Start();
        }

        private void Enter()
        {
            fresh = Enumerable.Range(0, 9).Where(i => spots[i] != null && !Save.SeenPlayers.Contains(spots[i].Id)).ToList();
            if (fresh.Count == 0) Tune(); else After(2, Unlock);
            Tween(1.5f, Ease.ExpoOut, p => Cam.ScrollY = -150 * (1 - p), 0, () => ready = true);
            Tween(1.1f, Ease.ExpoOut, p => drop = 1 - p);
            Tween(1, Ease.ExpoOut, p => gradientY = -720 * p);
            Tween(0.8f, Ease.QuadOut, p => dark = 1 - p);
            if (!firstTime) return;
            Flash(0xFFFFFF, 1);
            Assets.Play("CS_Lights");
        }

        private static void Tune()
        {
            Music.Play("assets/music/stayFunky.ogg");
            Conductor.ChangeBpm(90);
        }

        private void Unlock()
        {
            int at = fresh[0];
            fresh.RemoveAt(0);
            opening = true;
            column = at % 3 - 1;
            line = at / 3 - 1;
            Assets.Play("CS_select", 0.7f);
            current = "locked";
            coming = null;
            man = Man("locked");
            man.Play("idle", true);
            tag = Tag("locked");
            After(0.5f, () =>
            {
                icons[at].Play("unlock", true);
                Assets.Play("CS_unlock", 0.7f);
                After(36 / 24f, () => man.Play("death", true));
                After(75 / 24f, () => Freed(at));
            });
        }

        private void Freed(int at)
        {
            string id = spots[at].Id;
            Save.SeenPlayers.Add(id);
            Save.Write();
            Flash(0xFFFFFF, 0.1f);
            icons[at] = IconOf(at);
            ghost = man;
            current = id;
            man = Man(id);
            man.Play(man.HasAnim("unlock") ? "unlock" : "slidein", true);
            girl = Girl(id);
            girl.Play("idle", true);
            tag = Tag(id);
            if (fresh.Count > 0) { After(1.3f, Unlock); return; }
            opening = false;
            Tune();
        }

        private static Sprite MakeLock(int i)
        {
            var s = Doll("lock", "idle", "selected", "clicked", "unlock").Scroll(0);
            s.Skin = Assets.Image(LockSkin(i));
            s.Play("idle");
            return s;
        }

        private Sprite IconOf(int i)
        {
            string image = FreeplayState.IconFor(spots[i].Id);
            return image == null ? null : FreeplayState.Face(image);
        }

        public override void Closed() { hiss.Stop(); if (film != null) film.Dispose(); film = null; }

        private bool Locked(int i) { return spots[i] == null || (fresh == null ? !Save.SeenPlayers.Contains(spots[i].Id) : icons[i] != null && icons[i].HasAnim("unlock")); }
        private int Spot { get { return column + 1 + (line + 1) * 3; } }
        private float AimX { get { return 110 * column + Game.Width / 2f - cursor.Width / 2 - 16; } }
        private float AimY { get { return 110 * line + Game.Height / 2f - cursor.Height / 2 - 48; } }

        private Sprite Tag(string id)
        {
            Sprite s;
            if (tags.TryGetValue(id, out s)) return s;
            string image = TagOf(id);
            s = new Sprite(0, 0, Exists(image) ? image : Folder + "lockedNametag").Scroll(0);
            s.ScaleX = s.ScaleY = 0.77f;
            s.X = 1008 - s.Width / 2;
            s.Y = 100 - s.Height / 2;
            return tags[id] = s;
        }

        private void Move(int dx, int dy)
        {
            column = (column + dx + 4) % 3 - 1;
            line = (line + dy + 4) % 3 - 1;
            denied.Visible = false;
            Assets.Play("CS_select", 0.7f);
        }

        private void Turn(string id)
        {
            if (id == (coming ?? current)) return;
            coming = id;
            swapIn = 2 / 24f;
            tagIn = 4 / 30f;
            man.Play("slideout", true);
            if (id == "locked") hiss.Play(); else hiss.Stop();
        }

        private void Arrive()
        {
            current = coming;
            coming = null;
            man = Man(current);
            man.Play("slidein", true);
            if (current == "locked") return;
            girl = Girl(current);
            girl.Play("idle", true);
        }

        protected override void BeatHit()
        {
            beats++;
            if (man.AnimName == "idle") man.Play("idle", true);
            if (girl.AnimName == "idle" && beats % 2 == 0) girl.Play("idle", true);
        }

        private void NextAnim()
        {
            if (!man.AnimFinished) return;
            switch (man.AnimName)
            {
                case "slidein": man.Play(ManOf(current) == "lockedChill" ? "idle" : "slidein idle point", true); break;
                case "slidein idle point": case "cannot select Label": case "unlock": man.Play("idle", true); break;
                case "deselect": man.Play("deselect loop start", true); break;
            }
        }

        public override void Update(float dt)
        {
            if (film != null)
            {
                if (!film.Update(dt) && !Keys.Pressed(Key.Accept) && !Keys.Pressed(Key.Start)) return;
                film.Dispose();
                film = null;
                Enter();
            }
            base.Update(dt);
            hiss.Update();
            if (ghost != null) { ghost.Update(dt); if (ghost.AnimFinished) ghost = null; }
            foreach (var s in new[] { crowd, floor, bar, speakers, chooseBlur, chooseBack, confirmed, denied, man, girl }.Concat(icons)) if (s != null) s.Update(dt);
            NextAnim();
            if (denied.Visible && denied.AnimFinished) denied.Visible = false;
            if (swapIn > 0 && (swapIn -= dt) <= 0) Arrive();
            if (tagIn > 0 && (tagIn -= dt) <= 0) { tag = Tag(coming ?? current); lag = 4 / 30f; }
            lag -= dt;
            blink += dt;
            if (ready && !leaving)
            {
                Cam.ScrollX = Util.Lerp(Cam.ScrollX, column * 10, Util.PerFrame(0.02f, dt));
                Cam.ScrollY = Util.Lerp(Cam.ScrollY, line * 10, Util.PerFrame(0.02f, dt));
            }
            trailX[0] = Util.Lerp(trailX[0], AimX, Util.PerFrame(0.3f, dt)); trailY[0] = Util.Lerp(trailY[0], AimY, Util.PerFrame(0.3f, dt));
            trailX[1] = Util.Lerp(trailX[1], trailX[0], Util.PerFrame(0.14f, dt)); trailY[1] = Util.Lerp(trailY[1], trailY[0], Util.PerFrame(0.14f, dt));
            trailX[2] = Util.Lerp(trailX[2], AimX, Util.PerFrame(0.08f, dt)); trailY[2] = Util.Lerp(trailY[2], AimY, Util.PerFrame(0.08f, dt));
            if (chosen && !leaving && (wait -= dt) <= 0) Leave();
            if (!leaving && !opening && (fresh == null || fresh.Count == 0)) ReadKeys();
            MarkIcons();
        }

        private void ReadKeys()
        {
            if (chosen)
            {
                if (!Keys.Pressed(Key.Back)) return;
                chosen = confirmed.Visible = false;
                Music.Fade(1, Music.Volume, 1);
                man.Play("deselect", true);
                girl.Play("deselect", true);
                After(1, () =>
                {
                    if (chosen) return;
                    if (man.AnimName.StartsWith("deselect")) man.Play("idle", true);
                    if (girl.AnimName == "deselect") girl.Play("idle", true);
                });
                return;
            }
            if (Keys.Pressed(Key.Up)) Move(0, -1);
            if (Keys.Pressed(Key.Down)) Move(0, 1);
            if (Keys.Pressed(Key.Left)) Move(-1, 0);
            if (Keys.Pressed(Key.Right)) Move(1, 0);
            if (!ready) return;
            var here = spots[Spot];
            Turn(here == null ? "locked" : here.Id);
            if (Keys.Pressed(Key.Back)) { Assets.Play("cancelMenu"); Leave(); return; }
            if (!Keys.Pressed(Key.Accept) && !Keys.Pressed(Key.Start)) return;
            var mark = here == null ? denied : confirmed;
            mark.X = trailX[0] - 2;
            mark.Y = trailY[0] - 4;
            mark.Visible = true;
            mark.Play("idle", true);
            if (here == null)
            {
                Assets.Play("CS_locked");
                if (coming == null) man.Play("cannot select Label", true);
                icons[Spot].Play("clicked", true);
                return;
            }
            if (coming != null) { swapIn = 0; Arrive(); }
            chosen = true;
            wait = 1.5f;
            Player.Chosen = here.Id;
            Save.Write();
            Assets.Play("CS_confirm");
            Util.MenuRumble();
            Music.Fade(1.5f, Music.Volume, 0);
            man.Play("select", true);
            girl.Play("confirm", true);
        }

        private void Leave()
        {
            leaving = true;
            hiss.Stop();
            Func<float, float> back = Ease.Named("backIn");
            float from = Cam.ScrollY;
            Tween(0.8f, back, p => { drop = p; Cam.ScrollY = from - 150 * p; gradientY = -720 + 570 * p; });
            Tween(0.8f, Ease.Named("quadIn"), p => { dark = p; cursorAlpha = 1 - p; }, 0, () => { Music.Stop(); Game.SwitchTo(new FreeplayState(true)); });
        }

        private void MarkIcons()
        {
            for (int i = 0; i < 9; i++)
            {
                var s = icons[i];
                if (s == null) continue;
                bool here = i == Spot;
                if (Locked(i))
                {
                    if (s.AnimName == "unlock") continue;
                    if (!here) s.Play("idle"); else if (s.AnimName == "idle") s.Play("selected");
                    continue;
                }
                s.ScaleX = s.ScaleY = here ? 2.6f : 2;
                if (!s.HasAnim("confirm")) continue;
                if (here && chosen && s.AnimName == "idle") s.Play("confirm");
                else if (s.AnimName == "confirm" && s.AnimFinished) s.Play("hold");
                if (!chosen && s.AnimName != "idle") s.Play("idle");
            }
        }

        private void DrawCursor(int i, uint color, float alpha, bool glow)
        {
            cursor.Glow = glow;
            cursor.Tint(color);
            cursor.X = trailX[i];
            cursor.Y = trailY[i];
            cursor.DrawAt(Cam, 0, 0, alpha * cursorAlpha);
        }

        public override void Draw()
        {
            if (film != null) { film.Draw(); return; }
            foreach (var s in new[] { bg, crowd, floor, curtains }) s.Draw(Cam);
            bar.DrawAt(Cam, 0, 80 * drop, 1);
            light.DrawAt(Cam, 800, 250, 1);
            light.DrawAt(Cam, 180, 240, 1);
            if (current != "locked") girl.Draw(Cam);
            if (ghost != null) ghost.Draw(Cam);
            man.Draw(Cam);
            speakers.Draw(Cam);
            blur.Draw(Cam);
            chooseBlur.DrawAt(Cam, 0, 220 * drop, 1);
            chooseBack.DrawAt(Cam, 0, 210 * drop, 1);
            choose.DrawAt(Cam, 0, 200 * drop, 1);
            if (lag <= 0 || (int)(lag * 30) % 2 == 0) tag.Draw(Cam);
            if (chosen) confirmed.DrawAt(Cam, 0, 0, cursorAlpha);
            else
            {
                DrawCursor(2, 0x3C74F7, 1, true);
                DrawCursor(1, 0x3EBBFF, 1, true);
                DrawCursor(0, (int)(blink / 0.2f) % 2 == 0 ? 0xFFFF00u : 0xFFCC00u, 1, false);
                denied.Draw(Cam);
            }
            for (int i = 0; i < 9; i++)
            {
                if (icons[i] == null) continue;
                float x = 450 + i % 3 * 107, y = 120 + i / 3 * 127 + 300 * drop;
                if (Locked(i)) { icons[i].DrawAt(Cam, x, y, 1); continue; }
                icons[i].OriginX = icons[i].FrameW / 2f;
                icons[i].DrawAt(Cam, x + 64 - icons[i].FrameW / 2f, y + 64 - icons[i].FrameH / 2f, 1);
            }
            DrawFlash();
            gradient.DrawAt(Hud, 0, gradientY, 1);
            if (dark > 0) Util.Rect(0, 0, Game.Width, Game.Height, 0x02040C, Math.Min(1, dark));
        }
    }
}
