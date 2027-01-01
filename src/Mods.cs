using System;
using System.Collections.Generic;
using System.Linq;

namespace FNF
{
    public class ModsState : State
    {
        private const int Row = 92;
        private readonly List<Sprite> boxes = new List<Sprite>();
        private readonly List<Text> names = new List<Text>(), authors = new List<Text>();
        private Sprite bg;
        private Text top, about, empty;
        private int selected;
        private float scroll;
        private bool changed, leaving;

        public override IEnumerable<string> Images { get { return new[] { "menuDesat", "alphabet", "checkboxThingie" }; } }

        public override void Create()
        {
            if (!Music.Active) Music.Menu();
            bg = new Sprite(0, 0, "menuDesat").Scroll(0).Resize(1.1f);
            bg.ScreenCenter();
            bg.Tint(0xFF9A3C);
            top = new Text(0, 24, "MODS", 48, true);
            top.ScreenCenterX();
            about = new Text(0, Game.Height - 74, "", 22, true) { Center = true };
            empty = new Text(0, 320, "No mods found.\nUpload mod zips next to your assets zip, then reopen the game.", 28, true) { Center = true };
            empty.ScreenCenterX();
            foreach (var m in Unpacker.Mods)
            {
                var box = new Sprite().Scroll(0);
                box.SetAtlas(Assets.Sparrow("checkboxThingie"));
                box.AddByPrefix("off", "Check Box unselected", 24, false).AddByPrefix("on", "Check Box selecting animation", 24, false);
                box.Resize(0.6f);
                boxes.Add(box);
                names.Add(new Text(0, 0, m.Title, 40, true));
                authors.Add(new Text(0, 0, m.Author, 20, true));
                Tick(boxes.Count - 1);
            }
            Move(0);
        }

        private void Tick(int i)
        {
            bool on = Unpacker.Mods[i].On;
            boxes[i].Play(on ? "on" : "off", true);
            if (on) boxes[i].SetOffset(15, 60); else boxes[i].SetOffset(0, 0);
        }

        private void Move(int by)
        {
            if (Unpacker.Mods.Count == 0) return;
            selected = (selected + by + Unpacker.Mods.Count) % Unpacker.Mods.Count;
            about.Value = about.Wrap(Unpacker.Mods[selected].About.Replace("\n", " "), 1150);
            about.ScreenCenterX();
        }

        public override void Update(float dt)
        {
            base.Update(dt);
            if (Music.Volume < 0.8f) Music.Volume += 0.5f * dt;
            foreach (var b in boxes) b.Update(dt);
            scroll = Util.Lerp(scroll, Math.Max(0, Math.Min(selected - 2, names.Count - 5)) * Row, Util.PerFrame(0.2f, dt));
            if (leaving) return;
            int by = (Keys.Pressed(Key.Down) ? 1 : 0) - (Keys.Pressed(Key.Up) ? 1 : 0);
            if (by != 0 && names.Count > 0) { Assets.Play("scrollMenu", 0.4f); Move(by); }
            if (Keys.Pressed(Key.Back))
            {
                leaving = true;
                Assets.Play("cancelMenu");
                if (changed) Reload();
                Game.SwitchTo(new MainMenuState());
            }
            else if (names.Count > 0 && (Keys.Pressed(Key.Accept) || Keys.Pressed(Key.Start)))
            {
                Unpacker.Mods[selected].On = !Unpacker.Mods[selected].On;
                changed = true;
                Tick(selected);
                Assets.Play("confirmMenu", 0.5f);
                Util.MenuRumble();
            }
        }

        private static void Reload()
        {
            Save.ModsOff = new HashSet<string>(Unpacker.Mods.Where(m => !m.On).Select(m => m.Id));
            Save.Write();
            Unpacker.Apply();
            Library.Reset(); Song.Reset(); Puppet.Reset(); Script.Reset(); Text.Reset(); Player.Reset(); Assets.Reset();
        }

        public override void Draw()
        {
            bg.Draw(Hud);
            for (int i = 0; i < names.Count; i++)
            {
                float y = 110 + i * Row - scroll;
                if (y < 70 || y > 600) continue;
                float alpha = i == selected ? 1 : 0.6f;
                boxes[i].DrawAt(Hud, 110, y, alpha);
                names[i].X = authors[i].X = 240; names[i].Y = y + 12; authors[i].Y = y + 56;
                names[i].Alpha = authors[i].Alpha = alpha;
                names[i].Draw(Hud);
                authors[i].Draw(Hud);
            }
            if (names.Count == 0) empty.Draw(Hud);
            Util.Rect(0, Game.Height - 84, Game.Width, 84, 0, 0.5f);
            about.Draw(Hud);
            top.Draw(Hud);
        }
    }
}
