using System;
using System.Collections.Generic;
using System.Linq;

namespace FNF
{
    public class NoteSplash : Sprite
    {
        private static readonly string[] Names = { "purple", "blue", "green", "red" };

        public NoteSplash(Note note)
        {
            int kind = Util.Int(1, 2);
            SetAtlas(Assets.Sparrow("noteSplashes"));
            AddByPrefix("splash", "note impact " + kind + (kind == 1 && note.Dir == 1 ? "  " : " ") + Names[note.Dir], 24 + Util.Int(-2, 2), false);
            Play("splash");
            ScrollX = ScrollY = 0;
            Alpha = 0.6f;
            X = note.X;
            Y = note.UpsideDown ? Game.Height - note.Y - note.Height : note.Y;
            UpdateHitbox();
            SetOffset(Width * 0.3f, Height * 0.3f);
        }

        public override void Update(float dt)
        {
            base.Update(dt);
            if (AnimFinished) Dead = true;
        }
    }

    public class Runner : Sprite
    {
        private readonly double time;
        private readonly bool goingRight;
        private readonly float speed = Util.Float(0.6f, 1), ending = Util.Float(50, 200);

        public Runner(float y, double time, bool goingRight) : base(500, y)
        {
            this.time = time;
            this.goingRight = goingRight;
            SetAtlas(Assets.Sparrow("tankmanKilled1"));
            AddByPrefix("run", "tankman running", 24);
            AddByPrefix("shot", "John Shot " + Util.Int(1, 2), 24, false);
            Play("run");
            SetFrame(Util.Int(0, FrameCount - 1));
            UpdateHitbox();
            Resize(0.8f);
            FlipX = goingRight;
            Visible = false;
        }

        public override void Update(float dt)
        {
            base.Update(dt);
            double now = Conductor.SongPosition;
            if (AnimName == "run")
            {
                float gone = (float)(now - time) * speed;
                X = goingRight ? Game.Width * 0.02f - ending + gone : Game.Width * 0.74f + ending - gone;
            }
            Visible = X < Game.Width * 1.2f && X > Game.Width * -0.5f;
            if (now > time)
            {
                Play("shot");
                if (goingRight) SetOffset(300, 200);
            }
            if (AnimName == "shot" && CurFrame >= FrameCount - 1) Dead = true;
        }
    }

    public partial class PlayState
    {
        private readonly List<NoteSplash> splashes = new List<NoteSplash>();
        private Sprite rollingTank;
        private Film film;
        private float tankAngle = Util.Int(-90, 45);
        private readonly float tankSpeed = Util.Float(5, 7);

        private bool HasFilm { get { return (stage == Tank || song.Key == "darnell") && HasCutscenes && song.Mix == "" && song.Difficulty < 3; } }

        private void Tankmanstage()
        {
            rollingTank = props["tankRolling"];
            var clouds = props["clouds"];
            clouds.X = Util.Int(-700, -100);
            clouds.Y = Util.Int(-20, 20);
            clouds.VelX = Util.Float(5, 15);
            TankMovement(0);
            if (song.Key != "stress") return;
            foreach (var n in Song.PicoNotes())
                if (Util.Chance(6)) Layer(30, new Runner(200 + Util.Int(50, 100), n.Time, n.Dir % 4 != 3));
        }

        private void TankMovement(float dt)
        {
            tankAngle += dt * tankSpeed;
            double a = (tankAngle + 180) * Math.PI / 180;
            rollingTank.Angle = tankAngle - 75;
            rollingTank.X = 400 + (float)Math.Cos(a) * 1500;
            rollingTank.Y = 1300 + (float)Math.Sin(a) * 1100;
        }

        private void TankIntro()
        {
            if (film == null) { AfterFilm(); return; }
            Cam.Zoom = defaultZoom * 1.2f;
            Cam.TargetX += 100;
            Cam.TargetY += 100;
            film.Start();
        }

        private void AfterFilm()
        {
            if (song.Key == "darnell") CanCutscene(); else StartCountdown();
        }

        private void UpdateFilm(float dt)
        {
            if (!film.Update(dt)) return;
            film.Dispose();
            film = null;
            if (ending) { LeaveSong(); return; }
            if (song.Key == "darnell") { CanCutscene(); return; }
            zoom = Cam.Zoom;
            ZoomTo(defaultZoom, (float)(Conductor.Crochet / 1000 * 5), Ease.QuadInOut);
            Cam.TargetX = dad.FocusX;
            Cam.TargetY = dad.FocusY;
            StartCountdown();
        }
    }
}
