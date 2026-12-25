using System;
using System.Collections.Generic;
using System.Linq;

namespace FNF
{
    public static class WordButton
    {
        private const int Scale = 3, Height = 74;

        public static Atlas Make(string word)
        {
            string name = "gen/button-" + word;
            int sheetW, sheetH;
            var letters = Assets.Letters(word);
            int width = letters.Sum(l => l[0].W) * Scale;
            var atlas = new Atlas();
            for (int i = 0; i < 4; i++)
                atlas.Frames.Add(new Frame
                {
                    Name = (i < 2 ? "basic" : "white") + (i % 2),
                    Y = i * Height * Scale, W = width, H = Height * Scale, FullW = width, FullH = Height * Scale
                });
            if (Assets.Has(name)) { atlas.Tex = Assets.Image(name); return atlas; }

            var sheet = Platform.I.DecodeImage("assets/images/alphabet.png", out sheetW, out sheetH);
            var pixels = new byte[width * Height * Scale * 4 * 4];
            for (int i = 0; i < 4; i++)
            {
                int x = 0;
                foreach (var l in letters)
                {
                    DrawLetter(pixels, width, x, (i * Height + (Height - l[i % 2].H) / 2) * Scale, sheet, sheetW, l[i % 2], i < 2);
                    x += l[0].W * Scale;
                }
            }
            atlas.Tex = Assets.Add(name, pixels, width, Height * Scale * 4);
            return atlas;
        }

        private static void DrawLetter(byte[] pixels, int width, int left, int top, byte[] sheet, int sheetW, Frame f, bool inverted)
        {
            for (int y = 0; y < f.H * Scale; y++)
                for (int x = 0; x < f.W * Scale; x++)
                {
                    float sx = (x + 0.5f) / Scale - 0.5f, sy = (y + 0.5f) / Scale - 0.5f;
                    float a = Sample(sheet, sheetW, f, sx, sy, 3), light = a > 0 ? Sample(sheet, sheetW, f, sx, sy, 0) / a : 0;
                    a = Sharpen(a);
                    light = Sharpen(light);
                    if (a <= 0 || left + x >= width) continue;
                    int at = ((top + y) * width + left + x) * 4;
                    byte v = (byte)((inverted ? 1 - light : light) * a * 255);
                    pixels[at] = pixels[at + 1] = pixels[at + 2] = v;
                    pixels[at + 3] = (byte)(a * 255);
                }
        }

        private static float Sharpen(float v) { return Math.Max(0, Math.Min(1, (v - 0.5f) * 2.5f + 0.5f)); }

        private static float Sample(byte[] sheet, int sheetW, Frame f, float x, float y, int channel)
        {
            int x0 = (int)Math.Floor(x), y0 = (int)Math.Floor(y);
            float fx = x - x0, fy = y - y0;
            return Util.Lerp(Util.Lerp(Pixel(sheet, sheetW, f, x0, y0, channel), Pixel(sheet, sheetW, f, x0 + 1, y0, channel), fx),
                             Util.Lerp(Pixel(sheet, sheetW, f, x0, y0 + 1, channel), Pixel(sheet, sheetW, f, x0 + 1, y0 + 1, channel), fx), fy);
        }

        private static float Pixel(byte[] sheet, int sheetW, Frame f, int x, int y, int channel)
        {
            if (x < 0 || y < 0 || x >= f.W || y >= f.H) return 0;
            return sheet[((f.Y + y) * sheetW + f.X + x) * 4 + channel] / 255f;
        }
    }
}
