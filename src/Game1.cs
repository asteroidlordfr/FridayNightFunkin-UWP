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
        private readonly bool[] keys = new bool[(int)Key.Count];
        private State logged;
        private bool hadController;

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
                Game.Start(new TitleState());
                CrashLog.Write("Game started");
            });
        }

        protected override void Update(GameTime time)
        {
            Guard("Update", () =>
            {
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

        private void ReadKeys()
        {
            var g = GamePad.GetState(PlayerIndex.One, GamePadDeadZone.Circular);
            var k = Keyboard.GetState();
            hadController |= g.IsConnected;
            Keys.ControllerLost = hadController && !g.IsConnected;
            var s = g.ThumbSticks.Left;
            bool left = s.X < -0.5f || g.IsButtonDown(Buttons.DPadLeft) || k.IsKeyDown(K.Left);
            bool down = s.Y < -0.5f || g.IsButtonDown(Buttons.DPadDown) || k.IsKeyDown(K.Down);
            bool up = s.Y > 0.5f || g.IsButtonDown(Buttons.DPadUp) || k.IsKeyDown(K.Up);
            bool right = s.X > 0.5f || g.IsButtonDown(Buttons.DPadRight) || k.IsKeyDown(K.Right);

            keys[(int)Key.NoteLeft] = left || g.IsButtonDown(Buttons.X);
            keys[(int)Key.NoteDown] = down || g.IsButtonDown(Buttons.A);
            keys[(int)Key.NoteUp] = up || g.IsButtonDown(Buttons.Y);
            keys[(int)Key.NoteRight] = right || g.IsButtonDown(Buttons.B);
            keys[(int)Key.Left] = left; keys[(int)Key.Down] = down; keys[(int)Key.Up] = up; keys[(int)Key.Right] = right;
            keys[(int)Key.Accept] = g.IsButtonDown(Buttons.A);
            keys[(int)Key.Back] = g.IsButtonDown(Buttons.B) || k.IsKeyDown(K.Escape);
            keys[(int)Key.Start] = g.IsButtonDown(Buttons.Start) || k.IsKeyDown(K.Enter);
            Keys.Set(keys);
        }
    }
}
