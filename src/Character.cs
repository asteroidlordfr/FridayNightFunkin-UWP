using System;
using System.Collections.Generic;
using System.Linq;

namespace FNF
{
    public class Character : Sprite
    {
        public readonly string Name;
        public readonly bool IsPlayer;
        public readonly CharacterData Data;
        public float HoldTimer, FocusX, FocusY, DanceEvery;
        public string IdleSuffix = "";
        public Func<string, bool, bool, bool> PlayHook;
        public bool Holding, Busy;
        private bool danced, locked;
        private float hitX, hitY;
        public Character Twin;
        private readonly Queue<ChartNote> shots;
        private readonly Dictionary<string, AnimData> offsets = new Dictionary<string, AnimData>();

        public Character(string name, bool isPlayer = false, string grade = "")
        {
            Name = name;
            Grade = grade;
            IsPlayer = isPlayer;
            Data = Library.Character(name);
            DanceEvery = Data.DanceEvery;
            if (Data.Puppet) SetPuppet(Puppet.Load(Data.Sheet));
            else SetAtlas(Data.Packer ? Assets.Packer(Data.Sheet) : Assets.Sparrow(Data.Sheet + grade));
            AddAnims(Data.Anims);
            foreach (var a in Data.Anims) offsets[a.Name] = a;
            Smooth = !Data.Pixel;
            FlipX = isPlayer != Data.FlipX;
            if (name == "pico-speaker")
            {
                shots = new Queue<ChartNote>(Song.PicoNotes());
                PlayAnim("idle");
            }
            else Dance();
        }

        public void Place(StageSpot spot, StageSpot camera)
        {
            ScaleX = ScaleY = Data.Scale * spot.Scale;
            UpdateHitbox();
            hitX = OffsetX; hitY = OffsetY;
            X = spot.Position[0] - Width / 2;
            Y = spot.Position[1] - Height;
            FocusX = MidX + Data.Camera[0] + camera.Camera[0];
            FocusY = MidY + Data.Camera[1] + camera.Camera[1];
            FixOffset();
        }

        public Character Loose()
        {
            ScaleX = ScaleY = Data.Scale;
            UpdateHitbox();
            hitX = OffsetX; hitY = OffsetY;
            FixOffset();
            return this;
        }

        public override void Draw(Camera cam)
        {
            if (Twin != null && Alpha < 1 && Visible) { Twin.X = X; Twin.Y = Y; Twin.Draw(cam); }
            base.Draw(cam);
        }

        public void CopyPlace(Character other)
        {
            ScaleX = other.ScaleX; ScaleY = other.ScaleY;
            hitX = other.hitX; hitY = other.hitY;
            FixOffset();
        }

        private void FixOffset()
        {
            AnimData a;
            offsets.TryGetValue(AnimName, out a);
            SetOffset(hitX + ((a == null ? 0 : a.X) - Data.Offsets[0]) * ScaleX, hitY + ((a == null ? 0 : a.Y) - Data.Offsets[1]) * ScaleY);
        }

        public bool Singing { get { return AnimName.StartsWith("sing"); } }

        public override void Update(float dt)
        {
            if (AnimFinished)
            {
                locked = false;
                if (!AnimName.EndsWith("-hold") && HasAnim(AnimName + "-hold")) PlayAnim(AnimName + "-hold");
            }
            if (Singing)
            {
                HoldTimer += dt;
                double limit = Data.SingTime * Conductor.StepCrochet / 1000 * (AnimName.EndsWith("miss") ? 2 : 1);
                if (HoldTimer > limit && !(IsPlayer && Holding)) { HoldTimer = 0; Dance(true); }
            }
            else HoldTimer = 0;
            if (shots != null) Shoot();
            base.Update(dt);
            if (Twin != null) Twin.Update(dt);
        }

        private void Shoot()
        {
            while (shots.Count > 0 && Conductor.SongPosition >= shots.Peek().Time)
            {
                int dir = shots.Dequeue().Dir % 4;
                PlayAnim("shoot" + (1 + dir + (dir == 3 ? -Util.Int(0, 1) : Util.Int(0, 1))), true);
            }
        }

        public void Beat(int beat)
        {
            if (!Busy && DanceEvery > 0 && beat % Math.Max(1, (int)DanceEvery) == 0) Dance();
        }

        public void Dance(bool force = false)
        {
            if (shots != null) return;
            if (!force)
            {
                if (Singing || AnimName == "hairBlow" || locked) return;
                if ((AnimName == "hey" || AnimName == "cheer" || AnimName == "hairFall") && !AnimFinished) return;
            }
            else locked = false;
            string end = HasAnim("danceLeft" + IdleSuffix) || HasAnim("idle" + IdleSuffix) ? IdleSuffix : "";
            if (HasAnim("danceLeft" + end))
            {
                PlayAnim((danced ? "danceRight" : "danceLeft") + end);
                danced = !danced;
            }
            else PlayAnim("idle" + end);
        }

        public void PlayAnim(string anim, bool force = false, bool keep = false)
        {
            if (PlayHook != null && PlayHook(anim, force, keep)) return;
            if (!HasAnim(anim) || (locked && !keep && !AnimFinished)) return;
            locked = keep;
            Play(anim, force);
            FixOffset();
            if (Twin != null) Twin.PlayAnim(anim, force, keep);
        }

        public void Sing(string dir, string suffix = "", bool miss = false)
        {
            string anim = "sing" + dir + (miss ? "miss" : "");
            PlayAnim(HasAnim(anim + suffix) ? anim + suffix : anim, true);
            HoldTimer = 0;
        }

        public void Keep(string dir, string suffix = "")
        {
            if (AnimName.StartsWith("sing" + dir) && !AnimName.Contains("miss")) HoldTimer = 0;
            else Sing(dir, suffix);
        }

        public void Combo(int count) { PlayAnim("combo" + count, true, true); }

        public void Drop(int count)
        {
            var best = Data.Anims.Where(a => a.Name.StartsWith("drop")).OrderByDescending(a => int.Parse(a.Name.Substring(4))).FirstOrDefault(a => count >= int.Parse(a.Name.Substring(4)));
            if (best != null) PlayAnim(best.Name, true, true);
        }
    }

    public class Boyfriend : Character
    {
        public bool Stunned;
        public Boyfriend(string name, string grade = "") : base(name, true, grade) { }

        public override void Update(float dt)
        {
            if (AnimName == "firstDeath" && (AnimFinished || (Name.StartsWith("pico") && Name != "pico-blazin" && CurFrame >= 35))) PlayAnim("deathLoop", true);
            base.Update(dt);
        }
    }
}
