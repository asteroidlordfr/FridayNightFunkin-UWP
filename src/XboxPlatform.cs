using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Windows.Graphics.Imaging;
using Windows.Storage;

namespace FNF
{
    public sealed class XboxPlatform : Platform
    {
        private readonly GraphicsDevice device;
        private SpriteBatch batch;
        private bool open, smoothNow, multiplyNow;
        private static readonly BlendState Darken = new BlendState
        {
            ColorSourceBlend = Blend.DestinationColor, ColorDestinationBlend = Blend.InverseSourceAlpha,
            AlphaSourceBlend = Blend.Zero, AlphaDestinationBlend = Blend.One
        };
        private float scale, left, top, rumble, rumbleStrength;

        public XboxPlatform(GraphicsDevice device)
        {
            this.device = device;
            batch = new SpriteBatch(device);
        }

        public override IEnumerable<string> Names(string folder, string end) { return Unpacker.Names(folder, end); }
        public override bool Has(string path) { return Unpacker.Has(path); }

        public override Stream Open(string path)
        {
            return Unpacker.Open(path) ?? TitleContainer.OpenStream(path);
        }

        private byte[] ReadAll(string path)
        {
            using (var file = Open(path))
            {
                var m = new MemoryStream();
                file.CopyTo(m);
                return m.ToArray();
            }
        }

        public override byte[] DecodeImage(string path, out int width, out int height) { return DecodeImage(ReadAll(path), out width, out height); }
        public override void Refresh(object texture, byte[] pixels) { ((Texture2D)texture).SetData(pixels); }

        public override byte[] DecodeImage(byte[] file, out int width, out int height)
        {
            int w = 0, h = 0;
            var pixels = Task.Run(async () =>
            {
                using (var memory = new MemoryStream(file))
                {
                    var decoder = await BitmapDecoder.CreateAsync(memory.AsRandomAccessStream());
                    w = (int)decoder.PixelWidth; h = (int)decoder.PixelHeight;
                    var data = await decoder.GetPixelDataAsync(BitmapPixelFormat.Rgba8, BitmapAlphaMode.Premultiplied, new BitmapTransform(),
                                                               ExifOrientationMode.IgnoreExifOrientation, ColorManagementMode.DoNotColorManage);
                    return data.DetachPixelData();
                }
            }).Result;
            width = w; height = h;
            return pixels;
        }

        public override object Upload(byte[] pixels, int width, int height)
        {
            var t = new Texture2D(device, width, height, false, SurfaceFormat.Color);
            t.SetData(pixels);
            return t;
        }

        public override void Free(object texture) { ((Texture2D)texture).Dispose(); }

        public void BeginFrame()
        {
            device.Clear(Color.Black);
            int w = device.PresentationParameters.BackBufferWidth, h = device.PresentationParameters.BackBufferHeight;
            scale = Math.Min(w / (float)Game.Width, h / (float)Game.Height);
            left = (w - Game.Width * scale) / 2;
            top = (h - Game.Height * scale) / 2;
        }

        private Effect rain;
        private RenderTarget2D scene;
        private bool triedRain;

        public override bool Grab()
        {
            if (!triedRain)
            {
                triedRain = true;
                try
                {
                    using (var file = TitleContainer.OpenStream("assets/shaders/rain.mgfx"))
                    {
                        var m = new MemoryStream();
                        file.CopyTo(m);
                        rain = new Effect(device, m.ToArray());
                    }
                }
                catch (Exception e) { Log("No rain shader: " + e.Message); }
            }
            if (rain == null) return false;
            try
            {
                EndFrame();
                if (scene == null) scene = new RenderTarget2D(device, device.PresentationParameters.BackBufferWidth, device.PresentationParameters.BackBufferHeight);
                device.SetRenderTarget(scene);
                device.Clear(Color.Black);
                return true;
            }
            catch (Exception e) { Log("Rain shader off: " + e.Message); rain = null; device.SetRenderTarget(null); return false; }
        }

        public override void Release(float x, float y, float zoom, float time, float intensity, float size, uint color)
        {
            EndFrame();
            device.SetRenderTarget(null);
            device.Clear(Color.Black);
            var all = new Rectangle(0, 0, scene.Width, scene.Height);
            try
            {
                float w = Game.Width / zoom, h = Game.Height / zoom;
                rain.Parameters["View"].SetValue(new Vector4(x + (Game.Width - w) / 2, y + (Game.Height - h) / 2, w, h));
                rain.Parameters["Time"].SetValue(time);
                rain.Parameters["Intensity"].SetValue(intensity);
                rain.Parameters["RainScale"].SetValue(size);
                rain.Parameters["RainColor"].SetValue(new Vector3((color >> 16 & 255) / 255f, (color >> 8 & 255) / 255f, (color & 255) / 255f));
                batch.Begin(SpriteSortMode.Immediate, BlendState.Opaque, SamplerState.LinearClamp, null, null, rain);
                batch.Draw(scene, all, Color.White);
                batch.End();
            }
            catch (Exception e)
            {
                Log("Rain shader off: " + e);
                rain = null;
                batch.Dispose();
                batch = new SpriteBatch(device);
                batch.Begin(SpriteSortMode.Deferred, BlendState.Opaque);
                batch.Draw(scene, all, Color.White);
                batch.End();
            }
        }

        public void EndFrame() { if (open) batch.End(); open = false; }

        public override void Draw(object texture, float x, float y, float scaleX, float scaleY, int sx, int sy, int sw, int sh,
                                  bool flipX, bool flipY, float r, float g, float b, float a, bool smooth, float angle = 0)
        {
            if (open && (smooth != smoothNow || Multiply != multiplyNow)) EndFrame();
            if (!open)
            {
                batch.Begin(SpriteSortMode.Deferred, Multiply ? Darken : BlendState.AlphaBlend, smooth ? SamplerState.LinearClamp : SamplerState.PointClamp);
                open = true; smoothNow = smooth; multiplyNow = Multiply;
            }
            batch.Draw((Texture2D)texture, new Vector2(left + x * scale, top + y * scale), new Rectangle(sx, sy, sw, sh), new Color(r, g, b, a),
                       angle, Vector2.Zero, new Vector2(scaleX * scale, scaleY * scale), (flipX ? SpriteEffects.FlipHorizontally : 0) | (flipY ? SpriteEffects.FlipVertically : 0), 0f);
        }

        public override ISong OpenSong(string inst, string voices, string others = null)
        {
            return new XboxSong(ReadAll(inst), voices == null ? null : ReadAll(voices), others == null ? null : ReadAll(others));
        }
        public override IVideo OpenVideo(string path) { return new XboxVideo(device, path); }
        public override object DecodeSound(string path) { return new XboxSound(ReadAll(path)); }
        public override void PlaySound(object sound, float volume) { ((XboxSound)sound).Play(volume); }
        public override void PauseSounds(bool on) { XboxSound.PauseAll(on); }
        public override void StopSounds() { XboxSound.StopAll(); }

        private static string SavePath { get { return Path.Combine(ApplicationData.Current.LocalFolder.Path, "save.json"); } }
        public override string LoadSave() { return File.Exists(SavePath) ? File.ReadAllText(SavePath) : ""; }
        public override void WriteSave(string text)
        {
            try { File.WriteAllText(SavePath, text); } catch (Exception e) { Log("Save failed: " + e.Message); }
        }

        public override void OpenUrl(string url) { var _ = Windows.System.Launcher.LaunchUriAsync(new Uri(url)); }
        public override void Vibrate(float strength, float seconds)
        {
            if (rumble > 0 && strength < rumbleStrength) return;
            rumble = seconds;
            rumbleStrength = strength;
            GamePad.SetVibration(PlayerIndex.One, strength, strength);
        }

        public void Update(float dt)
        {
            if (rumble > 0 && (rumble -= dt) <= 0) GamePad.SetVibration(PlayerIndex.One, 0, 0);
        }

        public override void Log(string text) { CrashLog.Write(text); }
    }
}
