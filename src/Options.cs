using System;
using System.Collections.Generic;
using System.Linq;

namespace FNF
{
    public static class Options
    {
        public static bool Downscroll, GhostTapping, Haptics = true, Flashing = true, CameraZoom = true, AutoPause = true, Splashes = true, Fps, Naughty, FreeplayCutscenes;
        public static int Textures;
    }

    public class OptionsState : State
    {
        private readonly OptionsPage main, gameplay, visual, preferences, graphics, controls;
        private readonly ColorsPage colors;
        private OptionsPage page;
        private Sprite bg;
        private bool leaving;

        public OptionsState()
        {
            main = new MainPage(this);
            gameplay = new TogglePage(this, p =>
            {
                p.Add("Downscroll", "Moves notes to the bottom and score to the top", () => Options.Downscroll, () => Options.Downscroll = !Options.Downscroll);
                p.Add("Ghost Tapping", "Pressing when there's no note will not take score", () => Options.GhostTapping, () => Options.GhostTapping = !Options.GhostTapping);
                p.Add("Controller Haptics", "Adds some vibrations for certain actions", () => Options.Haptics, () => Options.Haptics = !Options.Haptics);
            });
            visual = new TogglePage(this, p =>
            {
                p.Add("Flashing Menu", "Flashes the background when you pick something in the main menu", () => Options.Flashing, () => Options.Flashing = !Options.Flashing);
                p.Add("Camera Zooming on Beat", "The camera zooms in time with the song", () => Options.CameraZoom, () => Options.CameraZoom = !Options.CameraZoom);
            });
            preferences = new TogglePage(this, p =>
            {
                p.Add("Naughtyness", "Allows every Week 7 game over line", () => Options.Naughty, () => Options.Naughty = !Options.Naughty);
                p.Add("Cutscenes in Freeplay", "Plays cutscenes and dialogue in Freeplay too", () => Options.FreeplayCutscenes, () => Options.FreeplayCutscenes = !Options.FreeplayCutscenes);
                p.Add("Auto Pause", "Pauses when you leave the game or the controller disconnects", () => Options.AutoPause, () => Options.AutoPause = !Options.AutoPause);
                p.Add("Note Splashes", "Shows a splash when you hit a Sick", () => Options.Splashes, () => Options.Splashes = !Options.Splashes);
            });
            graphics = new TogglePage(this, p =>
            {
                p.AddChoice("Texture Quality", "Lower uses less memory and loads smaller pictures", new[] { "High", "Medium", "Low" }, () => Options.Textures, v => Options.Textures = v);
                p.Add("FPS Counter", "Shows the frame rate in the top left", () => Options.Fps, () => Options.Fps = !Options.Fps);
            });
            controls = new ControlsPage(this);
            colors = new ColorsPage(this);
        }

        public override IEnumerable<string> Images { get { return new[] { "menuDesat", "alphabet", "checkboxThingie" }; } }

        public override void Create()
        {
            if (!Music.Active) Music.Menu();
            bg = new Sprite(0, 0, "menuDesat").Resize(1.1f);
            bg.ScreenCenter();
            bg.Tint(0xea71fd);
            foreach (var p in new[] { main, gameplay, visual, preferences, colors, graphics, controls }) p.Create();
            page = main;
        }

        public void ShowMain() { Assets.Play("cancelMenu"); page = main; }
        public void Show(string name)
        {
            switch (name)
            {
                case "Gameplay": page = gameplay; break;
                case "Visual": page = visual; break;
                case "Preferences": page = preferences; break;
                case "Note Colors": page = colors; break;
                case "Graphics": page = graphics; break;
                case "Controls": page = controls; break;
                default: Leave(); break;
            }
        }
        public override void LoadInBackground() { colors.Read(); }
        public void Leave()
        {
            leaving = true;
            Assets.Play("cancelMenu");
            Game.SwitchTo(new MainMenuState());
        }

        public override void Update(float dt)
        {
            base.Update(dt);
            if (Music.Volume < 0.8f) Music.Volume += 0.5f * dt;
            page.Update(dt, !leaving);
        }

        public override void Draw()
        {
            bg.Draw(Hud);
            page.Draw(Hud);
        }
    }

    public abstract class OptionsPage
    {
        protected readonly OptionsState Owner;
        protected int Selected;
        protected float Scroll;
        protected OptionsPage(OptionsState owner) { Owner = owner; }

        public abstract void Create();
        public abstract void Update(float dt, bool active);
        public abstract void Draw(Camera cam);

        protected static bool Chosen { get { return Keys.Pressed(Key.Accept) || Keys.Pressed(Key.Start); } }

        protected static int Step(int from, int count)
        {
            int by = (Keys.Pressed(Key.Down) ? 1 : 0) - (Keys.Pressed(Key.Up) ? 1 : 0);
            if (by != 0) Assets.Play("scrollMenu", 0.4f);
            return (from + by + count) % count;
        }

        protected void ScrollTo(float y, float top, float bottom, float dt)
        {
            float to = Math.Max(0, Scroll + Math.Max(0, y - Scroll - bottom) - Math.Max(0, top - y + Scroll));
            Scroll = Util.Lerp(Scroll, to, Util.PerFrame(0.12f, dt));
        }
    }

    public class MainPage : OptionsPage
    {
        private static readonly string[] Names = { "Gameplay", "Visual", "Preferences", "Note Colors", "Graphics", "Controls", "Exit" };
        private readonly List<Alphabet> items = new List<Alphabet>();
        public MainPage(OptionsState owner) : base(owner) { }

        public override void Create()
        {
            foreach (var name in Names)
            {
                var a = new Alphabet(0, 70 + 85 * items.Count, name);
                a.ScreenCenterX();
                items.Add(a);
            }
        }

        public override void Update(float dt, bool active)
        {
            foreach (var i in items) i.Update(dt);
            if (!active) return;
            Selected = Step(Selected, items.Count);
            if (Keys.Pressed(Key.Back)) Owner.Leave();
            else if (Chosen)
            {
                Util.MenuRumble();
                Owner.Show(Names[Selected]);
            }
        }

        public override void Draw(Camera cam)
        {
            for (int i = 0; i < items.Count; i++) { items[i].Alpha = i == Selected ? 1 : 0.6f; items[i].Draw(cam); }
        }
    }

    public class TogglePage : OptionsPage
    {
        private class Option
        {
            public Alphabet Label, Value;
            public Func<string> Choice;
            public Sprite Box;
            public string About;
            public Func<bool> Get;
            public Action Toggle;
        }

        private readonly List<Option> options = new List<Option>();
        private Text about;
        private readonly Action<TogglePage> fill;
        public TogglePage(OptionsState owner, Action<TogglePage> fill) : base(owner) { this.fill = fill; }

        public override void Create()
        {
            about = new Text(0, Game.Height - 46, "", 24, true);
            fill(this);
        }

        public void AddChoice(string name, string description, string[] choices, Func<int> get, Action<int> set)
        {
            var o = new Option { Label = new Alphabet(0, 0, name), About = description, Choice = () => choices[get()], Toggle = () => set((get() + 1) % choices.Length) };
            Show(o);
            options.Add(o);
        }

        public void Add(string name, string description, Func<bool> get, Action toggle)
        {
            var box = new Sprite().Scroll(0);
            box.SetAtlas(Assets.Sparrow("checkboxThingie"));
            box.AddByPrefix("off", "Check Box unselected", 24, false).AddByPrefix("on", "Check Box selecting animation", 24, false);
            box.Resize(0.7f);
            var o = new Option { Label = new Alphabet(0, 0, name), Box = box, About = description, Get = get, Toggle = toggle };
            Show(o);
            options.Add(o);
        }

        private static void Show(Option o)
        {
            if (o.Box == null) { o.Value = new Alphabet(0, 0, o.Choice()); return; }
            bool on = o.Get();
            o.Box.Play(on ? "on" : "off", true);
            if (on) o.Box.SetOffset(17, 70); else o.Box.SetOffset(0, 0);
        }

        public override void Update(float dt, bool active)
        {
            foreach (var o in options) { o.Label.Update(dt); if (o.Box != null) o.Box.Update(dt); else o.Value.Update(dt); }
            if (active)
            {
                Selected = Step(Selected, options.Count);
                if (Chosen)
                {
                    options[Selected].Toggle();
                    Show(options[Selected]);
                    Util.MenuRumble();
                    Assets.Play("scrollMenu");
                    Save.Write();
                }
                else if (Keys.Pressed(Key.Back)) Owner.ShowMain();
            }
            ScrollTo(120 * Selected + 30, 160, 400, dt);
            about.Value = options[Selected].About;
            about.ScreenCenterX();
        }

        public override void Draw(Camera cam)
        {
            for (int i = 0; i < options.Count; i++)
            {
                var o = options[i];
                o.Label.X = i == Selected ? 150 : 120;
                o.Label.Y = 120 * i + 30 - Scroll;
                o.Label.Alpha = i == Selected ? 1 : 0.6f;
                if (o.Box != null) { o.Box.Y = 120 * i - Scroll; o.Box.Draw(cam); }
                else
                {
                    o.Value.X = o.Label.X + o.Label.Width + 80;
                    o.Value.Y = o.Label.Y;
                    o.Value.Alpha = o.Label.Alpha;
                    o.Value.Draw(cam);
                }
                o.Label.Draw(cam);
            }
            Util.Rect(0, Game.Height - 60, Game.Width, 60, 0, 0.85f);
            about.Draw(cam);
        }
    }

    public class ControlsPage : OptionsPage
    {
        private const int ResetRow = Binds.Actions;
        private const uint Yellow = 0xfafd6d;
        private static readonly string[] Names = { "Left", "Down", "Up", "Right", "Left", "Down", "Up", "Right", "Accept", "Back", "Reset" };

        private readonly List<Alphabet> labels = new List<Alphabet>(), prompt = new List<Alphabet>();
        private readonly Text[] inputs = new Text[Binds.Actions * Binds.Slots];
        private Alphabet notes, menus, keyboard, gamepad;
        private int column;
        private bool pad = true, choosingDevice = true, asking;

        public ControlsPage(OptionsState owner) : base(owner) { }

        public override void Create()
        {
            foreach (var n in Names) labels.Add(new Alphabet(150, 0, n));
            for (int i = 0; i < inputs.Length; i++) inputs[i] = new Text(550 + 330 * (i % 2), 0, "", 40, true);
            notes = new Alphabet(0, 0, "Notes");
            menus = new Alphabet(0, 0, "UI");
            notes.ScreenCenterX();
            menus.ScreenCenterX();
            keyboard = new Alphabet(0, 18, "Keyboard");
            gamepad = new Alphabet(Game.Width / 2 + 30, 18, "Gamepad");
            keyboard.X = Game.Width / 2 - keyboard.Width - 30;
        }

        private static float RowY(int row) { return 120 + 70 * (row + (row < 4 ? 1 : 2)); }

        private void Ask()
        {
            asking = true;
            Binds.Listen(pad);
            prompt.Clear();
            foreach (var line in new[] { pad ? "Press any button" : "Press any key", "to rebind", "", pad ? "View to cancel" : "Escape to cancel" })
            {
                var a = new Alphabet(0, 180 + 90 * prompt.Count, line);
                a.ScreenCenterX();
                prompt.Add(a);
            }
        }

        private void Answer()
        {
            if (Binds.Listening) return;
            asking = false;
            string input = Binds.Take();
            if (string.IsNullOrEmpty(input) || !Binds.Set(pad, Selected * 2 + column, input)) { Assets.Play("cancelMenu"); return; }
            Assets.Play("confirmMenu", 0.6f);
            Save.Write();
        }

        public override void Update(float dt, bool active)
        {
            foreach (var l in labels.Concat(prompt).Concat(new[] { notes, menus, keyboard, gamepad })) l.Update(dt);
            if (!choosingDevice) ScrollTo(RowY(Selected), 260, 560, dt);
            else ScrollTo(0, 0, 0, dt);
            if (!active) return;
            if (asking) { Answer(); return; }

            bool side = Keys.Pressed(Key.Left) || Keys.Pressed(Key.Right);
            if (side) Assets.Play("scrollMenu", 0.4f);
            if (choosingDevice)
            {
                if (side) pad = !pad;
                if (Keys.Pressed(Key.Back)) Owner.ShowMain();
                else if (Chosen || Keys.Pressed(Key.Down)) { choosingDevice = false; Selected = 0; Assets.Play("scrollMenu", 0.4f); }
                return;
            }
            if (side) column = 1 - column;
            if (Keys.Pressed(Key.Back) || (Keys.Pressed(Key.Up) && Selected == 0)) { choosingDevice = true; Assets.Play("scrollMenu", 0.4f); return; }
            Selected = Step(Selected, Names.Length);
            if (!Chosen) return;
            Util.MenuRumble();
            if (Selected == ResetRow) { Binds.Reset(pad); Save.Write(); Assets.Play("confirmMenu", 0.6f); }
            else Ask();
        }

        public override void Draw(Camera cam)
        {
            notes.Y = 120 - Scroll;
            menus.Y = 120 + 70 * 5 - Scroll;
            notes.Draw(cam);
            menus.Draw(cam);
            var binds = Binds.Of(pad);
            for (int row = 0; row < labels.Count; row++)
            {
                bool on = !choosingDevice && row == Selected;
                labels[row].Y = RowY(row) - Scroll;
                labels[row].Alpha = on ? 1 : 0.6f;
                labels[row].Draw(cam);
                if (row == ResetRow) continue;
                for (int c = 0; c < 2; c++)
                {
                    var t = inputs[row * 2 + c];
                    t.Value = Binds.Label(binds[row * 2 + c]);
                    t.Y = RowY(row) + 12 - Scroll;
                    t.Alpha = on && c == column ? 1 : 0.6f;
                    t.Color = on && c == column ? Yellow : 0xFFFFFF;
                    t.Draw(cam);
                }
            }
            Util.Rect(0, 0, Game.Width, 100, Yellow, 1);
            keyboard.Alpha = pad ? 0.4f : 1;
            gamepad.Alpha = pad ? 1 : 0.4f;
            keyboard.Draw(cam);
            gamepad.Draw(cam);
            if (!asking) return;
            Util.Rect(100, 100, Game.Width - 200, Game.Height - 200, Yellow, 1);
            foreach (var p in prompt) p.Draw(cam);
        }
    }
}
