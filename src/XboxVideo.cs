using System;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework.Graphics;
using Windows.Graphics.DirectX.Direct3D11;
using Windows.Media.Core;
using Windows.Media.Playback;
using D3D = SharpDX.Direct3D11;
using DXGI = SharpDX.DXGI;

namespace FNF
{
    public sealed class XboxVideo : IVideo
    {
        private readonly object gate = new object();
        private readonly GraphicsDevice graphics;
        private readonly MediaPlayer player;
        private readonly D3D.Device device;
        private readonly D3D.Texture2D target, readable;
        private readonly IDirect3DSurface surface;
        private readonly byte[] pixels;
        private Texture2D texture;
        private bool fresh, disposed;
        private volatile bool finished;

        public bool Finished { get { return finished; } }
        public int Width { get { return 1280; } }
        public int Height { get { return 720; } }

        [DllImport("d3d11.dll", ExactSpelling = true)]
        private static extern int CreateDirect3D11SurfaceFromDXGISurface(IntPtr dxgiSurface, out IntPtr graphicsSurface);

        public XboxVideo(GraphicsDevice graphics, string path)
        {
            if (!File.Exists(Path.Combine(Windows.ApplicationModel.Package.Current.InstalledLocation.Path, path.Replace('/', '\\'))))
                throw new FileNotFoundException(path);
            this.graphics = graphics;
            pixels = new byte[Width * Height * 4];
            device = new D3D.Device(SharpDX.Direct3D.DriverType.Hardware, D3D.DeviceCreationFlags.BgraSupport);
            var about = new D3D.Texture2DDescription
            {
                Width = Width, Height = Height, MipLevels = 1, ArraySize = 1,
                Format = DXGI.Format.B8G8R8A8_UNorm,
                SampleDescription = new DXGI.SampleDescription(1, 0),
                Usage = D3D.ResourceUsage.Default,
                BindFlags = D3D.BindFlags.RenderTarget | D3D.BindFlags.ShaderResource
            };
            target = new D3D.Texture2D(device, about);
            about.Usage = D3D.ResourceUsage.Staging;
            about.BindFlags = D3D.BindFlags.None;
            about.CpuAccessFlags = D3D.CpuAccessFlags.Read;
            readable = new D3D.Texture2D(device, about);

            using (var dxgi = target.QueryInterface<DXGI.Surface>())
            {
                IntPtr pointer;
                Marshal.ThrowExceptionForHR(CreateDirect3D11SurfaceFromDXGISurface(dxgi.NativePointer, out pointer));
                try { surface = (IDirect3DSurface)Marshal.GetObjectForIUnknown(pointer); }
                finally { Marshal.Release(pointer); }
            }

            player = new MediaPlayer { AutoPlay = false, IsVideoFrameServerEnabled = true };
            player.CommandManager.IsEnabled = false;
            player.VideoFrameAvailable += (s, e) => Copy();
            player.MediaEnded += (s, e) => finished = true;
            player.MediaFailed += (s, e) => finished = true;
            player.Source = MediaSource.CreateFromUri(new Uri("ms-appx:///" + path));
        }

        private void Copy()
        {
            lock (gate)
            {
                if (disposed) return;
                try
                {
                    player.CopyFrameToVideoSurface(surface);
                    var context = device.ImmediateContext;
                    context.CopyResource(target, readable);
                    var box = context.MapSubresource(readable, 0, D3D.MapMode.Read, D3D.MapFlags.None);
                    try
                    {
                        for (int y = 0; y < Height; y++) Marshal.Copy(box.DataPointer + y * box.RowPitch, pixels, y * Width * 4, Width * 4);
                    }
                    finally { context.UnmapSubresource(readable, 0); }
                    fresh = true;
                }
                catch (Exception) { finished = true; }
            }
        }

        public object Frame()
        {
            lock (gate)
            {
                if (disposed || !fresh) return texture;
                if (texture == null) texture = new Texture2D(graphics, Width, Height, false, SurfaceFormat.Bgra32);
                texture.SetData(pixels);
                fresh = false;
                return texture;
            }
        }

        public void Play() { player.Play(); }
        public void Pause() { player.Pause(); }

        public void Dispose()
        {
            lock (gate)
            {
                if (disposed) return;
                disposed = true;
            }
            player.Pause();
            player.Source = null;
            player.Dispose();
            readable.Dispose();
            target.Dispose();
            device.Dispose();
            if (texture != null) texture.Dispose();
        }
    }
}
