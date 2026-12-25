using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;

namespace TJAPlayer3
{
    // TEMPORARY Nijiiro skin images copied from TaikoOne
    // (Lumen folder, plain PNG files only) with the author's
    // permission for temporary use, on the understanding that
    // they will be replaced with original CowTaiko assets later.
    // See docs/donkatsu-feature-plan.md part 13 for the file
    // list and provenance. Encrypted .tbtex assets were NOT
    // decrypted or copied.
    //
    // Images live in <exe dir>\System\NijiiroTemp\. Every draw
    // returns false when the image is missing, so the screens
    // fall back to the previous code-drawn look.
    internal static class CNijiiroTempImages
    {
        private static readonly Dictionary<string, Bitmap> Cache =
            new Dictionary<string, Bitmap>();
        private static readonly HashSet<string> Missing =
            new HashSet<string>();

        private static Bitmap Load(string name)
        {
            Bitmap bmp;
            if (Cache.TryGetValue(name, out bmp)) return bmp;
            if (Missing.Contains(name)) return null;
            string[] roots =
            {
                AppDomain.CurrentDomain.BaseDirectory,
                Environment.CurrentDirectory,
            };
            foreach (string root in roots)
            {
                try
                {
                    string path = Path.Combine(root, "System",
                        "NijiiroTemp", name);
                    if (!File.Exists(path)) continue;
                    using (var fs = new FileStream(path,
                        FileMode.Open, FileAccess.Read,
                        FileShare.Read))
                    using (var img = Image.FromStream(fs))
                        bmp = new Bitmap(img);
                    Cache[name] = bmp;
                    return bmp;
                }
                catch
                {
                    // fall through to code-drawn look
                }
            }
            Missing.Add(name);
            return null;
        }

        // Draw stretched into rect. False when unavailable.
        public static bool TryDraw(Graphics g, string name,
            Rectangle rect)
        {
            var bmp = Load(name);
            if (bmp == null) return false;
            g.DrawImage(bmp, rect);
            return true;
        }

        // Draw covering rect (crop overflow, keep aspect).
        public static bool TryDrawCover(Graphics g, string name,
            Rectangle rect)
        {
            var bmp = Load(name);
            if (bmp == null) return false;
            double scale = Math.Max(
                (double)rect.Width / bmp.Width,
                (double)rect.Height / bmp.Height);
            int w = (int)Math.Ceiling(bmp.Width * scale);
            int h = (int)Math.Ceiling(bmp.Height * scale);
            g.DrawImage(bmp, rect.X + (rect.Width - w) / 2,
                rect.Y + (rect.Height - h) / 2, w, h);
            return true;
        }

        // Nijiiro entry / demo background from the temporary
        // images. False when the main image is missing.
        public static bool TryDrawEntryBackground(Graphics g)
        {
            if (!TryDrawCover(g, "entry_bg_sky.png",
                new Rectangle(0, 0, 1280, 720)))
                return false;
            TryDraw(g, "entry_cloud.png",
                new Rectangle(120, 70, 640, 150));
            TryDraw(g, "entry_bg_fuji.png",
                new Rectangle(180, 300, 920, 420));
            TryDraw(g, "entry_header.png",
                new Rectangle(0, 0, 1280, 118));
            return true;
        }

        // Nijiiro song-select / difficulty background.
        public static bool TryDrawSelectBackground(Graphics g)
        {
            if (!TryDrawCover(g, "select_bg.png",
                new Rectangle(0, 0, 1280, 720)))
                return TryDrawEntryBackground(g);
            TryDraw(g, "entry_header.png",
                new Rectangle(0, 0, 1280, 118));
            TryDraw(g, "select_katsu.png",
                new Rectangle(-30, 470, 220, 214));
            TryDraw(g, "select_don.png",
                new Rectangle(1090, 470, 220, 214));
            return true;
        }
    }
}
