using System;
using System.Collections.Generic;
using System.Linq;

namespace FNF
{
    public static class Stickers
    {
        private class Sticker { public Sprite Sprite; public float Time; public bool Shown; }

        private const string Folder = "transitionSwag/stickers-set-1/";
        private static readonly List<Sticker> all = new List<Sticker>();
        private static List<string> clicks = new List<string>();
        private static float clock;
        private static bool covering, waiting;
        private static Action covered;

        public static bool Active { get { return all.Count > 0; } }
        public static bool Covering { get { return Active && (covering || waiting); } }

        public static bool Begin(Action then)
        {
            var names = Platform.I.Names("assets/images/" + Folder, ".png").ToList();
            if (names.Count == 0) return false;
            all.Clear();
            clicks = Platform.I.Names("assets/sounds/stickersounds/keys/", ".ogg").ToList();
            float x = -100, y = -100;
            while (x <= Game.Width)
            {
                var s = new Sprite(x, y, Folder + names[Util.Int(0, names.Count - 1)]) { Angle = Util.Int(-60, 70) }.Scroll(0);
                all.Add(new Sticker { Sprite = s });
                x += s.Width * 0.5f;
                if (x < Game.Width || y > Game.Height) continue;
                x = -100;
                y += Util.Float(70, 120);
            }
            var mixed = all.OrderBy(s => Util.Rng.Next()).ToList();
            all.Clear();
            all.AddRange(mixed);
            for (int i = 0; i < all.Count; i++) all[i].Time = 0.9f * i / all.Count;
            var last = all[all.Count - 1].Sprite;
            last.Angle = 0;
            last.ScreenCenter();
            clock = 0;
            covering = true;
            waiting = false;
            covered = then;
            return true;
        }

        public static void Reveal()
        {
            if (!Active) return;
            waiting = covering = false;
            clock = 0;
        }

        private static void Click()
        {
            if (clicks.Count > 0) Assets.Play("stickersounds/keys/" + clicks[Util.Int(0, clicks.Count - 1)], 0.7f);
        }

        public static void Update(float dt)
        {
            if (!Active || waiting) return;
            clock += dt;
            bool clicked = false;
            foreach (var s in all)
            {
                if (s.Shown == covering || clock < s.Time) continue;
                s.Shown = covering;
                s.Sprite.ScaleX = s.Sprite.ScaleY = Util.Float(0.97f, 1.02f);
                if (!clicked) Click();
                clicked = true;
            }
            if (clock < 1) return;
            if (!covering) { all.Clear(); return; }
            waiting = true;
            covered();
        }

        public static void Draw()
        {
            if (!Active) return;
            var cam = new Camera();
            foreach (var s in all) if (s.Shown) s.Sprite.Draw(cam);
        }
    }
}
