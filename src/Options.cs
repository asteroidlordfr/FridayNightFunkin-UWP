using System;
using System.Collections.Generic;

namespace FNF
{
    public static class Options
    {
        public static bool Downscroll, GhostTapping, Haptics = true;
    }

    public class OptionsState : State
    {
        private class Option
        {
            public Alphabet Label, On, Off;
            public string About;
            public Func<bool> Get;
            public Action Toggle;
        }

        private static int selected;
        private readonly List<Option> options = new List<Option>();
        private Sprite bg;
        private Text about;
        private bool leaving;

        public override IEnumerable<string> Images { get { return new[] { "menuDesat", "alphabet" }; } }

        public override void Create()
        {
            if (!Music.Active) Music.Menu();
            bg = new Sprite(0, 0, "menuDesat").Resize(1.1f);
            bg.ScreenCenter();
            bg.Tint(0xea71fd);
            about = new Text(0, Game.Height - 46, "", 24, true);

            Add("Downscroll", "Moves notes to the bottom and score to the top", () => Options.Downscroll, () => Options.Downscroll = !Options.Downscroll);
            Add("Ghost Tapping", "Pressing when there's no note will not take score", () => Options.GhostTapping, () => Options.GhostTapping = !Options.GhostTapping);
            Add("Controller Haptics", "Adds some vibrations for certain actions", () => Options.Haptics, () => Options.Haptics = !Options.Haptics);

            Select(0);
            foreach (var o in options)
            {
                o.Label.X = o.Label.TargetY * 20 + 90;
                o.Label.Y = o.Label.TargetY * 156 + Game.Height * 0.48f;
            }
        }

        private void Add(string name, string description, Func<bool> get, Action toggle)
        {
            options.Add(new Option
            {
                Label = new Alphabet(0, 0, name) { IsMenuItem = true },
                On = new Alphabet(0, 0, "On"),
                Off = new Alphabet(0, 0, "Off"),
                About = description,
                Get = get,
                Toggle = toggle
            });
        }

        private void Select(int by)
        {
            selected = (selected + by + options.Count) % options.Count;
            for (int i = 0; i < options.Count; i++)
            {
                options[i].Label.TargetY = i - selected;
                options[i].Label.Alpha = i == selected ? 1 : 0.6f;
            }
            about.Value = options[selected].About;
            about.ScreenCenterX();
        }

        public override void Update(float dt)
        {
            base.Update(dt);
            if (Music.Volume < 0.8f) Music.Volume += 0.5f * dt;
            foreach (var o in options)
            {
                o.Label.Update(dt);
                o.On.Update(dt);
                o.Off.Update(dt);
            }
            if (leaving) return;

            if (Keys.Pressed(Key.Up)) { Assets.Play("scrollMenu", 0.4f); Select(-1); }
            if (Keys.Pressed(Key.Down)) { Assets.Play("scrollMenu", 0.4f); Select(1); }
            if (Keys.Pressed(Key.Accept) || Keys.Pressed(Key.Start) || Keys.Pressed(Key.Left) || Keys.Pressed(Key.Right))
            {
                options[selected].Toggle();
                Util.MenuRumble();
                Assets.Play("scrollMenu");
                Save.Write();
            }
            if (Keys.Pressed(Key.Back))
            {
                leaving = true;
                Assets.Play("cancelMenu");
                Game.SwitchTo(new MainMenuState());
            }
        }

        public override void Draw()
        {
            bg.Draw(Hud);
            foreach (var o in options)
            {
                bool on = o.Get();
                var value = on ? o.On : o.Off;
                value.X = o.Label.X + o.Label.Width + 60;
                value.Y = o.Label.Y;
                value.Alpha = o.Label.Alpha * (on ? 1 : 0.5f);
                o.Label.Draw(Hud);
                value.Draw(Hud);
            }
            Util.Rect(0, Game.Height - 60, Game.Width, 60, 0, 0.85f);
            about.Draw(Hud);
        }
    }
}
