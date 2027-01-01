using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Windows.Storage;

namespace FNF
{
    public sealed class Selection : IDisposable
    {
        private const int Rows = 12;
        private const string FontPath = "assets/images/gen/vcr";
        private static readonly string Local = ApplicationData.Current.LocalFolder.Path;
        private static readonly Windows.ApplicationModel.PackageId App = Windows.ApplicationModel.Package.Current.Id;
        private static readonly string OldInstall = @"D:\DevelopmentFiles\WindowsApps\" + App.Name + "_1.0.0.0_x64__" + App.PublisherId;
        private static readonly string Remembered = Path.Combine(Local, "selected.txt");

        private class Item { public string Name, Path; public StorageFile Usb; }
        private struct Glyph { public Rectangle Area; public int X, Y, Step; }

        private readonly GraphicsDevice device;
        private readonly SpriteBatch batch;
        private readonly Texture2D font, white;
        private readonly Dictionary<char, Glyph> glyphs = new Dictionary<char, Glyph>();
        private static volatile List<string> looked = new List<string>();
        private static readonly Item RefreshButton = new Item { Name = "Refresh" };
        private List<Item> items = new List<Item> { RefreshButton };
        private Task<List<Item>> scan = Task.Run(Scan);
        private Task<bool> opening;
        private bool up, down, accept = true, started;
        private int selected;
        private string message = "";

        public bool Done { get; private set; }

        public Selection(GraphicsDevice device)
        {
            this.device = device;
            batch = new SpriteBatch(device);
            white = new Texture2D(device, 1, 1);
            white.SetData(new[] { Color.White });
            using (var s = TitleContainer.OpenStream(FontPath + ".png")) font = Texture2D.FromStream(device, s);
            using (var r = new StreamReader(TitleContainer.OpenStream(FontPath + ".txt")))
            {
                string line;
                while ((line = r.ReadLine()) != null)
                {
                    var n = line.Split(' ');
                    if (n.Length < 8) continue;
                    var v = n.Select(int.Parse).ToArray();
                    glyphs[(char)v[0]] = new Glyph { Area = new Rectangle(v[1], v[2], v[3], v[4]), X = v[5], Y = v[6], Step = v[7] };
                }
            }
        }

        private static async Task<List<Item>> Scan()
        {
            var found = new List<Item>();
            var log = new List<string>();
            AddFolder(found, log, Local);
            var space = Task.Run(FreeSpace);
            if (await Task.WhenAny(space, Task.Delay(2000)) == space && !space.IsFaulted) log.Add("LocalState free space: " + space.Result + " MB");
            AddFolder(found, new List<string>(), OldInstall);
            var usb = Task.Run(UsbZips);
            if (await Task.WhenAny(usb, Task.Delay(3000)) == usb && !usb.IsFaulted) found.AddRange(usb.Result);
            looked = log;
            return found;
        }

        private static async Task<ulong> FreeSpace()
        {
            var about = await ApplicationData.Current.LocalFolder.Properties.RetrievePropertiesAsync(new[] { "System.FreeSpace" });
            return (ulong)about["System.FreeSpace"] / 1048576;
        }

        private static async Task<List<Item>> UsbZips()
        {
            var found = new List<Item>();
            foreach (var drive in await KnownFolders.RemovableDevices.GetFoldersAsync())
                foreach (var file in await drive.GetFilesAsync())
                    if (file.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) found.Add(new Item { Name = "USB: " + file.Name, Usb = file });
            return found;
        }

        private static void AddFolder(List<Item> found, List<string> log, string folder)
        {
            try
            {
                var files = Directory.GetFiles(folder, "*");
                log.Add(folder + " (" + files.Length + " files)");
                foreach (var path in files.Where(p => p.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)))
                    if (!found.Any(i => i.Name == Path.GetFileName(path))) found.Add(new Item { Name = Path.GetFileName(path), Path = path });
            }
            catch (Exception e) { log.Add(folder + " (" + e.GetType().Name + ")"); }
        }

        private static async Task<bool> Open(Item item, List<Item> all)
        {
            var zip = new ZipArchive(item.Usb != null ? await item.Usb.OpenStreamForReadAsync() : File.OpenRead(item.Path), ZipArchiveMode.Read);
            if (!Unpacker.Mount(zip)) { zip.Dispose(); return false; }
            await LoadMods(item, all);
            Remember(item.Name);
            return true;
        }

        private static async Task LoadMods(Item assets, List<Item> all)
        {
            var zips = all.Where(i => i != assets && i != RefreshButton).ToList();
            try
            {
                string folder = Path.Combine(Local, "mods");
                Directory.CreateDirectory(folder);
                foreach (var f in Directory.GetFiles(folder, "*.zip")) zips.Add(new Item { Name = Path.GetFileName(f), Path = f });
            }
            catch (Exception e) { CrashLog.Error("mods", e); }
            foreach (var place in new[] { Local, Path.Combine(Local, "mods"), OldInstall }) LoadFolders(place);
            foreach (var z in zips)
            {
                try
                {
                    var zip = new ZipArchive(z.Usb != null ? await z.Usb.OpenStreamForReadAsync() : File.OpenRead(z.Path), ZipArchiveMode.Read);
                    if (!Unpacker.MountMod(zip, z.Name)) zip.Dispose();
                }
                catch (Exception e) { CrashLog.Error(z.Name, e); }
            }
        }

        private static void LoadFolders(string place)
        {
            try
            {
                foreach (var d in Directory.GetDirectories(place))
                    if (Path.GetFileName(d) != "mods") Unpacker.MountModFolder(d);
            }
            catch (Exception e) { CrashLog.Write(place + ": " + e.Message); }
        }

        private static void Remember(string name)
        {
            try { File.WriteAllText(Remembered, name); } catch (Exception) { }
        }

        private static string LastPick()
        {
            try { return File.ReadAllText(Remembered); } catch (Exception) { return null; }
        }

        public void Update()
        {
            var g = GamePad.GetState(PlayerIndex.One);
            var k = Keyboard.GetState();
            bool u = g.IsButtonDown(Buttons.DPadUp) || g.ThumbSticks.Left.Y > .5f || k.IsKeyDown(Microsoft.Xna.Framework.Input.Keys.Up);
            bool d = g.IsButtonDown(Buttons.DPadDown) || g.ThumbSticks.Left.Y < -.5f || k.IsKeyDown(Microsoft.Xna.Framework.Input.Keys.Down);
            bool a = g.IsButtonDown(Buttons.A) || k.IsKeyDown(Microsoft.Xna.Framework.Input.Keys.Enter);

            if (opening != null) FinishOpening();
            else if (scan != null) FinishScan(g.IsButtonDown(Buttons.B));
            else
            {
                if (u && !up && selected > 0) selected--;
                if (d && !down && selected < items.Count - 1) selected++;
                if (a && !accept) Choose(items[selected]);
            }
            up = u; down = d; accept = a;
        }

        private void FinishScan(bool stay)
        {
            if (!scan.IsCompleted) return;
            items = new List<Item> { RefreshButton };
            items.AddRange(scan.Result);
            scan = null;
            if (started) return;
            started = true;
            selected = Math.Min(1, items.Count - 1);
            string last = LastPick();
            var again = items.FirstOrDefault(i => i != RefreshButton && i.Name == last);
            if (again != null && !stay) Choose(again);
        }

        private void Choose(Item item)
        {
            message = "";
            if (item == RefreshButton) { selected = 0; scan = Task.Run(Scan); return; }
            var all = items;
            opening = Task.Run(() => Open(item, all));
        }

        private void FinishOpening()
        {
            if (!opening.IsCompleted) return;
            if (opening.IsFaulted)
            {
                var e = opening.Exception.InnerException;
                CrashLog.Error("Selection", e);
                message = "Couldn't open it: " + e.Message;
            }
            else if (opening.Result) Done = true;
            else message = "Those aren't the right assets, check the README.";
            opening = null;
        }

        public void Draw()
        {
            device.Clear(new Color(24, 24, 28));
            float scale = Math.Min(device.PresentationParameters.BackBufferWidth / 1920f, device.PresentationParameters.BackBufferHeight / 1080f);
            batch.Begin(SpriteSortMode.Deferred, BlendState.NonPremultiplied, SamplerState.LinearClamp, null, null, null, Matrix.CreateScale(scale));
            Write("Selection", 100, 70, 64, Color.White);
            Write("Upload the assets referenced on the README to the LocalState of this app,", 100, 170, 32, Color.LightGray);
            Write("then select them below.", 100, 210, 32, Color.LightGray);
            Write("Select v0.5.0 assets", 100, 270, 36, Color.White);
            Write("Select v0.5.0 assets", 102, 270, 36, Color.White);

            batch.Draw(white, new Rectangle(100, 330, 1720, Rows * 48 + 20), new Color(40, 40, 46));
            if (items.Count == 1)
            {
                var log = looked;
                Write(log.Count == 0 ? "Looking for zips..." : "No zips here yet. Looked in:", 120, 396, 30, Color.Gray);
                for (int i = 0; i < log.Count; i++) Write(log[i], 120, 448 + i * 40, 24, Color.Gray);
            }
            int first = Math.Max(0, Math.Min(selected - Rows / 2, items.Count - Rows));
            for (int i = first; i < items.Count && i < first + Rows; i++)
            {
                int y = 340 + (i - first) * 48;
                if (i == selected) batch.Draw(white, new Rectangle(100, y, 1720, 48), new Color(66, 110, 180));
                Write(items[i].Name, 120, y + 8, 30, Color.White);
            }
            Write(opening != null ? "Loading..." : scan != null ? "Refreshing..." : message, 100, 950, 32, Color.Yellow);
            batch.End();
        }

        private void Write(string text, float x, float y, float size, Color color)
        {
            float k = size / 64;
            foreach (char c in text)
            {
                Glyph g;
                if (!glyphs.TryGetValue(c, out g)) g = glyphs['?'];
                if (g.Area.Width > 0) batch.Draw(font, new Vector2(x + g.X * k, y + g.Y * k), g.Area, color, 0, Vector2.Zero, k, SpriteEffects.None, 0);
                x += g.Step * k;
            }
        }

        public void Dispose() { batch.Dispose(); font.Dispose(); white.Dispose(); }
    }
}
