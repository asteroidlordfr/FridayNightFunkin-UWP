using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Windows.UI.Core;
using Windows.UI.ViewManagement;
using K = Microsoft.Xna.Framework.Input.Keys;

namespace FNF
{
    public class Game1 : Microsoft.Xna.Framework.Game
    {
        private XboxPlatform platform;
        private Selection selection;
        private readonly bool[] keys = new bool[(int)Key.Count];
        private State logged;
        private bool hadController, wasAway;
        private readonly Buttons[] padBinds = new Buttons[Binds.Actions * Binds.Slots];
        private readonly K[] keyBinds = new K[Binds.Actions * Binds.Slots];
        private int bindsRead = -1;
        private static readonly Buttons[] Bindable =
        {
            Buttons.A, Buttons.B, Buttons.X, Buttons.Y, Buttons.DPadLeft, Buttons.DPadDown, Buttons.DPadUp, Buttons.DPadRight,
            Buttons.LeftShoulder, Buttons.RightShoulder, Buttons.LeftTrigger, Buttons.RightTrigger, Buttons.LeftStick, Buttons.RightStick,
            Buttons.RightThumbstickLeft, Buttons.RightThumbstickDown, Buttons.RightThumbstickUp, Buttons.RightThumbstickRight
        };

        public Game1()
        {
            new GraphicsDeviceManager(this)
            {
                GraphicsProfile = GraphicsProfile.HiDef,
                PreferredBackBufferWidth = 1920,
                PreferredBackBufferHeight = 1080,
                IsFullScreen = true
            };
            IsFixedTimeStep = false;
        }

        protected override void Initialize()
        {
            Guard("Initialize", () =>
            {
                ApplicationView.GetForCurrentView().SetDesiredBoundsMode(ApplicationViewBoundsMode.UseCoreWindow);
                SystemNavigationManager.GetForCurrentView().BackRequested += (s, e) => e.Handled = true;
                base.Initialize();
            });
        }

        protected override void LoadContent()
        {
            Guard("LoadContent", () =>
            {
                platform = new XboxPlatform(GraphicsDevice);
                Platform.I = platform;
                selection = new Selection(GraphicsDevice);
            });
        }

        private static void Play()
        {
            Game.Start(new TitleState());
            CrashLog.Write("Game started");
        }

        protected override void Update(GameTime time)
        {
            Guard("Update", () =>
            {
                if (selection != null)
                {
                    selection.Update();
                    base.Update(time);
                    if (!selection.Done) return;
                    selection.Dispose();
                    selection = null;
                    Play();
                    return;
                }
                ReadKeys();
                platform.Update((float)time.ElapsedGameTime.TotalSeconds);
                Game.Update((float)time.ElapsedGameTime.TotalSeconds);
                if (Game.Current != null && Game.Current != logged) { logged = Game.Current; CrashLog.Write("Opened " + logged.GetType().Name); }
                base.Update(time);
            });
        }

        protected override void Draw(GameTime time)
        {
            Guard("Draw", () =>
            {
                if (selection != null)
                {
                    selection.Draw();
                    base.Draw(time);
                    return;
                }
                platform.BeginFrame();
                Game.Draw();
                platform.EndFrame();
                base.Draw(time);
            });
        }

        private static void Guard(string where, Action action)
        {
            try { action(); } catch (Exception e) { CrashLog.Error(where, e); throw; }
        }

        private void ReadBinds()
        {
            bindsRead = Binds.Version;
            for (int i = 0; i < padBinds.Length; i++)
            {
                Enum.TryParse(Binds.Pad[i], out padBinds[i]);
                Enum.TryParse(Binds.Keyboard[i], out keyBinds[i]);
            }
        }

        private static string Heard(GamePadState g, KeyboardState k)
        {
            if (g.IsButtonDown(Buttons.Back) || k.IsKeyDown(K.Escape)) return "";
            if (Binds.ForPad)
            {
                foreach (var b in Bindable) if (g.IsButtonDown(b)) return b.ToString();
                return null;
            }
            foreach (var key in k.GetPressedKeys())
                if (key != K.None && key != K.Enter && ((int)key < 195 || (int)key > 218) && Enum.IsDefined(typeof(K), key)) return key.ToString();
            return null;
        }

        private void ReadKeys()
        {
            var g = GamePad.GetState(PlayerIndex.One, GamePadDeadZone.Circular);
            var k = Keyboard.GetState();
            hadController |= g.IsConnected;
            bool away = !IsActive || (hadController && !g.IsConnected);
            if (away != wasAway) Keys.Interrupted = away;
            wasAway = away;
            if (Binds.Listening) Binds.Heard(Heard(g, k));
            if (bindsRead != Binds.Version) ReadBinds();

            for (int i = 0; i < Binds.Actions; i++)
            {
                keys[i] = false;
                for (int slot = i * 2; slot < i * 2 + 2; slot++)
                    keys[i] |= (padBinds[slot] != 0 && g.IsButtonDown(padBinds[slot])) || (keyBinds[slot] != K.None && k.IsKeyDown(keyBinds[slot]));
            }
            var s = g.ThumbSticks.Left;
            foreach (int first in new[] { (int)Key.NoteLeft, (int)Key.Left })
            {
                keys[first] |= s.X < -0.5f;
                keys[first + 1] |= s.Y < -0.5f;
                keys[first + 2] |= s.Y > 0.5f;
                keys[first + 3] |= s.X > 0.5f;
            }
            keys[(int)Key.Back] |= k.IsKeyDown(K.Escape);
            keys[(int)Key.Start] = g.IsButtonDown(Buttons.Start) || k.IsKeyDown(K.Enter);
            keys[(int)Key.PageLeft] = g.IsButtonDown(Buttons.LeftShoulder) || k.IsKeyDown(K.Q);
            keys[(int)Key.PageRight] = g.IsButtonDown(Buttons.RightShoulder) || k.IsKeyDown(K.E);
            keys[(int)Key.Favorite] = g.IsButtonDown(Buttons.Y) || k.IsKeyDown(K.F);
            keys[(int)Key.Switch] = g.IsButtonDown(Buttons.X) || k.IsKeyDown(K.Tab);
            Keys.Set(keys);
        }
    }
}
