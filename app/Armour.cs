using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace DesktopNeon
{
    // The Night City armour finish (picture 3452): brushed metal on the title bar, the section bands and the window's edge,
    // with a sheen on keys. Paint only; nothing moves. Its colours are Night City's, toned to the picked look.
    internal static class Armour
    {
        // Off, the Mainframe paints as before the finish, for the checks that compare the two.
        internal static bool On = true;

        // How far the edge's rails sit out past the window, cut off by it: the rest shows in the window's own margin.
        private const float Outside = 12;

        private static Color C(int rgb) { return Neon.Tone((rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255); }

        private static void Line(Graphics g, Color c, float w, float x, float y, float a, float b)
        {
            using (Pen p = new Pen(c, w)) g.DrawLine(p, x, y, a, b);
        }

        private static PointF[] Points(params float[] v)
        {
            PointF[] p = new PointF[v.Length / 2];
            for (int i = 0; i < p.Length; i++) p[i] = new PointF(v[2 * i], v[2 * i + 1]);
            return p;
        }

        private static PointF[] Cut(float x, float y, float w, float h, float r)
        {
            return Points(x + r, y, x + w - r, y, x + w, y + r, x + w, y + h - r, x + w - r, y + h, x + r, y + h, x, y + h - r, x, y + r);
        }

        // A plate of brushed metal: a drop shadow, a top-lit fill, fine brush strokes, a dark rim and lit upper edges.
        private static void Metal(Graphics g, PointF[] pts, Color bright, Color dark, bool brush)
        {
            using (GraphicsPath path = new GraphicsPath())
            {
                path.AddPolygon(pts);
                RectangleF r = path.GetBounds();
                if (r.Width < 1 || r.Height < 1) return;
                GraphicsState save = g.Save();
                g.TranslateTransform(0, 2);
                using (Brush b = new SolidBrush(Color.FromArgb(190, 0, 0, 0))) g.FillPath(b, path);
                g.Restore(save);
                using (LinearGradientBrush grad = new LinearGradientBrush(r, bright, dark, 90f)) g.FillPath(grad, path);
                if (brush)
                {
                    save = g.Save();
                    g.SetClip(path, CombineMode.Intersect);
                    Random random = new Random((int)r.Width * 31);
                    using (Pen p = new Pen(Color.White, .6f))
                        for (int i = 0; i < (int)(r.Width * r.Height / 23); i++)
                        {
                            float x = r.X + random.Next((int)r.Width), y = r.Y + random.Next((int)r.Height);
                            p.Color = Color.FromArgb(random.Next(2, 9), i % 2 == 0 ? Color.White : Color.Black);
                            g.DrawLine(p, x - 12, y, x + 12, y);
                        }
                    g.Restore(save);
                }
                using (Pen p = new Pen(C(0x010508), 2)) g.DrawPath(p, path);
                for (int i = 0; i < pts.Length; i++)
                {
                    PointF a = pts[i], b = pts[(i + 1) % pts.Length];
                    bool highlight = b.X - a.X > b.Y - a.Y;
                    Line(g, highlight ? Color.FromArgb(108, Neon.Faint) : Color.FromArgb(165, 0, 4, 10), 1, a.X, a.Y, b.X, b.Y);
                }
            }
        }

        private static void Fastener(Graphics g, float x, float y, float r)
        {
            using (Pen p = new Pen(Color.FromArgb(110, 200, 228, 245), 1)) g.DrawEllipse(p, x - r, y - r + 1, 2 * r, 2 * r);
            g.FillEllipse(Brushes.Black, x - r, y - r, 2 * r, 2 * r);
            r *= .76f;
            using (LinearGradientBrush b = new LinearGradientBrush(new RectangleF(x - r, y - r, 2 * r, 2 * r), C(0xdfcbd0), C(0x261723), 80f)) g.FillEllipse(b, x - r, y - r, 2 * r, 2 * r);
            Line(g, C(0x0b141c), 1, x - r * .57f, y + r * .44f, x + r * .57f, y - r * .44f);
        }

        private static void LightStrip(Graphics g, float x, float y, float x2, float y2, Color hue)
        {
            Line(g, C(0x03080a), 6, x, y, x2, y2);
            for (int i = 10; i >= 4; i -= 2) Line(g, Color.FromArgb(15, hue), i, x, y, x2, y2);
            Line(g, hue, 2, x, y, x2, y2);
            Line(g, Color.FromArgb(190, 235, 255, 255), .65f, x, y - .45f, x2, y2 - .45f);
        }

        // A section's band: a bevelled metal plate, the red notch at its left, a fastener and a short cyan line at its right.
        // Unscaled numbers are at 100%; s scales them.
        internal static void Band(Graphics g, RectangleF r, float s, bool title, bool fasteners)
        {
            // A section's band is a 2352 title plate, as 2651's are.
            if (HasParts) { r.Inflate(0, -s); Plate(g, r, s); return; }
            GraphicsState st = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            r.Inflate(0, -s);
            g.TranslateTransform(r.Left, r.Top);
            g.ScaleTransform(s, s);
            float w = r.Width / s, h = r.Height / s;
            if (w > 32 && h > 10)
            {
                PointF[] pts = Points(6, 0, w - 1, 0, w - 1, h - 6, w - 7, h, 1, h, 1, 5);
                Metal(g, pts, title ? Neon.Brim : Neon.Pressed, Neon.Band, true);
                if (fasteners && w > 120) Fastener(g, w - 11, 8, 2.25f);
                if (!title) Line(g, Neon.Hot, 2.6f, 4, 10, 9, 5);
                Line(g, Neon.Rule, .7f, 10, 1, w - 2, 1);
                Line(g, Neon.Cyan, 1, w - 35, h - 1, w - 8, h - 1);
            }
            g.Restore(st);
        }

        // A key's face: a faint top-lit sheen and a lit top and dark bottom edge, inside its own plate.
        internal static void Surface(Graphics g, GraphicsPath plate, Color face, bool tool, float s)
        {
            RectangleF r = plate.GetBounds();
            if (r.Width <= 3 || r.Height <= 3) return;
            GraphicsState st = g.Save();
            g.SetClip(plate, CombineMode.Intersect);
            using (LinearGradientBrush b = new LinearGradientBrush(r, Color.FromArgb(tool ? 28 : 19, Neon.Faint), Color.FromArgb(0, face), 90f)) g.FillPath(b, plate);
            Line(g, Color.FromArgb(55, Neon.Faint), s, r.Left, r.Top + s, r.Right, r.Top + s);
            Line(g, Color.FromArgb(144, 1, 4, 7), s, r.Left, r.Bottom - s, r.Right, r.Bottom - s);
            if (tool)
            {
                GraphicsState inner = g.Save();
                g.TranslateTransform(r.Left, r.Top);
                g.ScaleTransform(s, s);
                float w = r.Width / s, h = r.Height / s;
                Fastener(g, w - 6, 6, 2.15f);
                Line(g, Color.FromArgb(85, Neon.Rose), .8f, 1, 10, 1, h - 1);
                LightStrip(g, w * .37f, 2, w * .63f, 2, Neon.Cyan);
                g.Restore(inner);
            }
            g.Restore(st);
        }

        // The title bar's plate, kept per width, scale and colours: the brush strokes are many.
        private static Bitmap header;
        private static string headerFor;

        internal static void Header(Graphics g, int width, float s)
        {
            string key = width + "|" + s + "|" + Neon.PaletteStamp;
            if (header == null || headerFor != key)
            {
                Bitmap made = new Bitmap(Math.Max(1, width), Math.Max(1, (int)Math.Ceiling(HeaderTall * s)), System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                using (Graphics paint = Graphics.FromImage(made))
                {
                    paint.SmoothingMode = SmoothingMode.AntiAlias;
                    paint.ScaleTransform(s, s);
                    // Inside the rails and clear of the corners' diagonals, as 2651's plates sit, never under the edge.
                    float w = width / s - 16;
                    // With the 2352 parts, her title bar is one of its title plates.
                    if (HasParts) Plate(paint, RectangleF.FromLTRB(Inside + 1, HeaderPlateTop, width / s - Inside - 1, HeaderPlateBottom), 1, 32);
                    else
                    {
                        Metal(paint, Points(16, 26, 28, 14, w - 12, 14, w, 26, w, 37, w - 10, 47, 16, 47), Neon.Edge, Neon.Glow, true);
                        Line(paint, Neon.Hot, 1.5f, 29, 15, 92, 15);
                        for (int j = 0; j < 7; j++) Line(paint, Neon.Ground, 3, 102 + j * 6, 18, 106 + j * 6, 14);
                        Line(paint, Color.FromArgb(75, Neon.Rose), 1, 18, 44, w - 10, 44);
                        Line(paint, Neon.Rule, 1, 18, 46, w - 11, 46);
                        Fastener(paint, 21, 32, 2.4f);
                        Fastener(paint, 21, 41, 2.4f);
                    }
                }
                if (header != null) header.Dispose();
                header = made;
                headerFor = key;
            }
            g.DrawImageUnscaled(header, 0, 0);
        }

        // How far in a window's corners are cut: the corner piece's outer slope, (6, 30) to (30, 6) less the rails' Outside.
        internal const float CornerCut = 36 - 2 * Outside;
        // How far in from a window's sides its rails reach, at 100%: plates and bands stay inside this.
        internal const float Inside = 20;

        // How far down the title bar's plate reaches, at 100%. Its face is tall enough that the title's keys, 20 to 42, sit inside it.
        internal const int HeaderTall = 52;
        // The title plate's top and bottom, at 100%: its face one row gap under the top rail and over TOOLS and a
        // settings group's plate.
        private const float HeaderPlateTop = 18, HeaderPlateBottom = 56;

        private static void Corner(Graphics g, float w, float h, bool right, bool bottom)
        {
            GraphicsState state = g.Save();
            g.TranslateTransform(right ? w - 1 : 0, bottom ? h - 1 : 0);
            g.ScaleTransform(right ? -1 : 1, bottom ? -1 : 1);
            PointF[] shape = Points(6, 30, 30, 6, 100, 6, 100, 13, 87, 25, 40, 25, 25, 40, 25, 79, 13, 91, 6, 91);
            Metal(g, shape, Neon.Brim, Neon.Glow, true);
            Line(g, C(0x200916), 1.4f, 31, 9, 9, 31);
            Fastener(g, 17, 44, 4.2f);
            Fastener(g, 45, 16, 4.2f);
            Fastener(g, 80, 16, 3.5f);
            LightStrip(g, 10, 59, 10, 81, Neon.Hot);
            Line(g, Neon.Hot, 1, 31, 7, 93, 7);
            Line(g, Neon.Hot, 1, 7, 31, 31, 7);
            g.Restore(state);
        }

        private static void Rails(Graphics g, float w, float h)
        {
            Metal(g, Cut(9, 9, w - 19, h - 19, 25), C(0x422636), C(0x110e19), true);
            Metal(g, Cut(18, 18, w - 37, h - 37, 19), C(0x08060a), C(0x482030), false);
            Metal(g, Cut(23, 23, w - 47, h - 47, 16), C(0x221320), C(0x0a0a10), false);
            for (int i = 0; i < 2; i++)
            {
                GraphicsState t = g.Save();
                if (i == 1) { g.TranslateTransform(0, h - 1); g.ScaleTransform(1, -1); }
                float c = w / 2;
                Metal(g, Points(49, 9, c - 112, 9, c - 101, 6, c + 101, 6, c + 112, 9, w - 49, 9, w - 49, 20, c + 104, 20, c + 98, 15, c - 98, 15, c - 104, 20, 49, 20), C(0x472131), C(0x150e1a), true);
                LightStrip(g, c - 50, 18, c + 50, 18, Neon.Cyan);
                for (int j = 0; j < 5; j++)
                {
                    float x = 115 + 8 * j;
                    Line(g, C(0x0b060d), 4, x, 17, x + 5, 11);
                    Line(g, C(0x0b060d), 4, w - x - 5, 17, w - x, 11);
                }
                if (w > 550)
                    for (int j = 0; j < 2; j++)
                    {
                        Fastener(g, c - 132 - j * 17, 14, 2.9f);
                        Fastener(g, c + 132 + j * 17, 14, 2.9f);
                    }
                g.Restore(t);
                t = g.Save();
                if (i == 1) { g.TranslateTransform(w - 1, 0); g.ScaleTransform(-1, 1); }
                float m = h / 2;
                Metal(g, Points(10, 57, 21, 57, 21, m - 96, 17, m - 86, 17, m + 86, 21, m + 96, 21, h - 57, 10, h - 57, 10, m + 136, 7, m + 130, 7, m - 130, 10, m - 136), C(0x4a2c39), C(0x1c1220), true);
                LightStrip(g, 19, m - 62, 19, m + 62, Neon.Cyan);
                Fastener(g, 14, m - 110, 3);
                Fastener(g, 14, m + 110, 3);
                g.Restore(t);
            }
            for (int i = 0; i < 4; i++) Corner(g, w, h, i % 2 == 1, i > 1);
        }

        // The window's edge: the rails, corners and light strips, drawn once per size, scale and colours with the middle
        // left clear, so whatever is painted under it shows through.
        private static readonly Dictionary<Size, KeyValuePair<string, Bitmap>> frames = new Dictionary<Size, KeyValuePair<string, Bitmap>>();

        internal static void Frame(Graphics g, Size size, float s)
        {
            if (size.Width <= 0 || size.Height <= 0) return;
            string key = s + "|" + Neon.PaletteStamp;
            KeyValuePair<string, Bitmap> kept;
            if (!frames.TryGetValue(size, out kept) || kept.Key != key)
            {
                if (kept.Value != null) kept.Value.Dispose();
                Bitmap made = new Bitmap(size.Width, size.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                using (Graphics paint = Graphics.FromImage(made))
                {
                    paint.SmoothingMode = SmoothingMode.AntiAlias;
                    paint.ScaleTransform(s, s);
                    paint.TranslateTransform(-Outside, -Outside);
                    float w = size.Width / s + Outside * 2, h = size.Height / s + Outside * 2;
                    Rails(paint, w, h);
                    // The middle clear: inside the rails' inner rim.
                    paint.CompositingMode = CompositingMode.SourceCopy;
                    using (Brush clear = new SolidBrush(Color.Transparent))
                        paint.FillPolygon(clear, Cut(27, 27, w - 54, h - 54, 13));
                }
                // Only the last few sizes are kept: a dragged Settings edge passes through many.
                if (frames.Count >= 6)
                {
                    foreach (KeyValuePair<string, Bitmap> old in frames.Values) old.Value.Dispose();
                    frames.Clear();
                }
                kept = new KeyValuePair<string, Bitmap>(key, made);
                frames[size] = kept;
            }
            g.DrawImageUnscaled(kept.Value, 0, 0);
        }

        // The 2651 parts (cut from picture 2352): a key and a title plate, recoloured once per look. Grey
        // metal takes the finish's warm steel; a part's lit trim takes the colour asked for, so it follows the picked look.
        private static readonly Dictionary<string, Bitmap> parts = new Dictionary<string, Bitmap>();
        private static int partsStamp;

        private static Bitmap Part(string name, Color? trim)
        {
            int stamp = Neon.PaletteStamp;
            if (stamp != partsStamp)
            {
                foreach (Bitmap old in parts.Values) old.Dispose();
                parts.Clear();
                partsStamp = stamp;
            }
            string key = name + "|" + (trim.HasValue ? trim.Value.ToArgb().ToString() : "-");
            Bitmap made;
            if (parts.TryGetValue(key, out made)) return made;
            using (System.IO.Stream from = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("Neon.Armour." + name + ".png"))
            {
                if (from == null) return null;
                using (Bitmap read = new Bitmap(from)) made = Recolour(read, trim);
            }
            parts[key] = made;
            return made;
        }

        // Each pixel by its own light: a grey one to the finish's steel at that light, a coloured one (the lit trim) to
        // the trim's colour at that light, blended by how coloured it is.
        private static Bitmap Recolour(Bitmap read, Color? trim)
        {
            Bitmap made = new Bitmap(read.Width, read.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            using (Graphics copy = Graphics.FromImage(made)) copy.DrawImage(read, new Rectangle(0, 0, read.Width, read.Height));
            // The red frame's metal: its rim colour lifted toward white at the brightest, its ground at the darkest.
            Color steel = Mix(Neon.Brim, Color.White, .42f), deep = Mix(Neon.Ground, Color.Black, .35f);
            Color lit = trim ?? steel;
            Rectangle all = new Rectangle(0, 0, made.Width, made.Height);
            System.Drawing.Imaging.BitmapData data = made.LockBits(all, System.Drawing.Imaging.ImageLockMode.ReadWrite, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            try
            {
                int count = data.Stride / 4 * made.Height;
                int[] px = new int[count];
                System.Runtime.InteropServices.Marshal.Copy(data.Scan0, px, 0, count);
                for (int i = 0; i < count; i++)
                {
                    int a = (px[i] >> 24) & 255;
                    if (a == 0) continue;
                    int r = (px[i] >> 16) & 255, g = (px[i] >> 8) & 255, b = px[i] & 255;
                    int high = Math.Max(r, Math.Max(g, b)), low = Math.Min(r, Math.Min(g, b));
                    float light = (r * .3f + g * .59f + b * .11f) / 255f;
                    float coloured = trim.HasValue ? Math.Max(0, Math.Min(1, (high - low - 36) / 110f)) : 0;
                    float glow = high / 255f;
                    int[] o = new int[3];
                    int[] st = { steel.R, steel.G, steel.B }, dp = { deep.R, deep.G, deep.B }, li = { lit.R, lit.G, lit.B };
                    for (int c = 0; c < 3; c++)
                    {
                        float grey = dp[c] + (st[c] - dp[c]) * light;
                        float shine = Math.Min(255, li[c] * glow * 1.08f);
                        o[c] = (int)Math.Max(0, Math.Min(255, grey + (shine - grey) * coloured));
                    }
                    px[i] = (a << 24) | (o[0] << 16) | (o[1] << 8) | o[2];
                }
                System.Runtime.InteropServices.Marshal.Copy(px, 0, data.Scan0, count);
            }
            finally { made.UnlockBits(data); }
            return made;
        }

        private static Color Mix(Color a, Color b, float t)
        {
            return Color.FromArgb((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }

        // A part drawn to a box: its caps (in the part's own pixels, past its 8 pixels of padding) kept at dx and dy, the
        // middle stretched.
        private static void Slice(Graphics g, Bitmap a, RectangleF r, int xcap, int ycap, float dx, float dy)
        {
            if (a == null) return;
            float[] xs = { 8, 8 + xcap, a.Width - 8 - xcap, a.Width - 8 }, ys = { 8, 8 + ycap, a.Height - 8 - ycap, a.Height - 8 };
            float[] xd = { r.X, r.X + dx, r.Right - dx, r.Right }, yd = { r.Y, r.Y + dy, r.Bottom - dy, r.Bottom };
            InterpolationMode was = g.InterpolationMode;
            PixelOffsetMode pixels = g.PixelOffsetMode;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            using (System.Drawing.Imaging.ImageAttributes edges = new System.Drawing.Imaging.ImageAttributes())
            {
                edges.SetWrapMode(WrapMode.TileFlipXY);
                for (int i = 0; i < 3; i++)
                    for (int j = 0; j < 3; j++)
                    {
                        if (xd[i + 1] <= xd[i] || yd[j + 1] <= yd[j] || xs[i + 1] <= xs[i] || ys[j + 1] <= ys[j]) continue;
                        RectangleF to = RectangleF.FromLTRB(xd[i], yd[j], xd[i + 1], yd[j + 1]);
                        g.DrawImage(a, new[] { to.Location, new PointF(to.Right, to.Top), new PointF(to.Left, to.Bottom) },
                            RectangleF.FromLTRB(xs[i], ys[j], xs[i + 1], ys[j + 1]), GraphicsUnit.Pixel, edges);
                    }
            }
            g.InterpolationMode = was;
            g.PixelOffsetMode = pixels;
        }

        // A key of the pick list: brushed steel, or lit in the look's cyan while picked.
        internal static void PickKey(Graphics g, RectangleF r, bool lit, float s) { Key(g, r, lit ? Neon.Cyan : (Color?)null); }

        // Any of the Mainframe's keys (2651): the 2352 key in steel, its trim lit in the colour given.
        internal static void Key(Graphics g, RectangleF r, Color? trim)
        {
            Bitmap a = Part("button-energy", trim);
            if (a != null) Slice(g, a, r, 48, 0, Math.Min(r.Width / 4, 48f * r.Height / (a.Height - 16)), 0);
        }

        // Whether the 2352 parts are in this build; without them the finish draws its own metal.
        internal static bool HasParts { get { return Part("plate-title", Neon.Hot) != null; } }

        // A title plate, its trim in the look's red.
        // The flat face of her title bar's plate in a window this wide, in px: what her title's keys stay inside, clear of
        // the plate's bevelled ends and its top and bottom trims.
        internal static RectangleF TitleFace(int width, float s)
        {
            Bitmap a = Part("plate-title", Neon.Hot);
            float end = Inside + 1 + (a == null ? 18 : 58f * 32 / (a.Height - 16));
            // Up and down, between the face's bright trims: the part's rows 22 and 89, drawn from its row 8 to its last but 8.
            float tall = HeaderPlateBottom - HeaderPlateTop, rows = a == null ? 105 : a.Height - 16;
            float top = a == null ? HeaderPlateTop : HeaderPlateTop + 14 * tall / rows, bottom = a == null ? HeaderPlateBottom : HeaderPlateTop + 81 * tall / rows;
            return RectangleF.FromLTRB(end * s, top * s, width - end * s, bottom * s);
        }

        // endsFor: the height its ends are as wide as, so a taller title plate keeps its ends and its keys where they were.
        internal static void Plate(Graphics g, RectangleF r, float s, float endsFor = 0)
        {
            // Its ends kept at the art's own shape: as wide for the height drawn as they are in the part.
            Bitmap a = Part("plate-title", Neon.Hot);
            if (a != null) Slice(g, a, r, 58, 0, 58f * (endsFor > 0 ? endsFor : r.Height) / (a.Height - 16), 0);
        }

        // The pick list's line icons (from the 2651 review), drawn on a 24 unit square.
        internal static void Symbol(Graphics g, string icon, float x, float y, Color c, float pixels)
        {
            GraphicsState save = g.Save();
            g.TranslateTransform(x, y);
            g.ScaleTransform(pixels / 24f, pixels / 24f);
            using (Pen p = new Pen(c, 1.85f))
            {
                p.LineJoin = LineJoin.Round;
                p.StartCap = p.EndCap = LineCap.Round;
                switch (icon)
                {
                    case "person": g.DrawEllipse(p, 8, 2, 8, 8); g.DrawArc(p, 4, 13, 16, 16, 180, 180); break;
                    case "settings":
                        for (int i = 0; i < 3; i++) { int y1 = 5 + i * 7, x1 = i == 1 ? 16 : 8; g.DrawLine(p, 3, y1, x1 - 3, y1); g.DrawEllipse(p, x1 - 2, y1 - 2, 4, 4); g.DrawLine(p, x1 + 3, y1, 21, y1); }
                        break;
                    case "hologram":
                        g.DrawPolygon(p, Points(12, 2, 21, 7, 21, 17, 12, 22, 3, 17, 3, 7));
                        g.DrawLine(p, 3, 7, 12, 12); g.DrawLine(p, 12, 12, 21, 7); g.DrawLine(p, 12, 12, 12, 22);
                        break;
                    case "heart":
                        using (GraphicsPath path = new GraphicsPath())
                        using (Brush fill = new SolidBrush(c))
                        {
                            path.AddBezier(12, 21, -6, 10, 4, -2, 12, 7);
                            path.AddBezier(12, 7, 20, -2, 30, 10, 12, 21);
                            g.FillPath(fill, path);
                        }
                        break;
                    case "talk": g.DrawPolygon(p, Points(3, 4, 21, 4, 21, 16, 9, 16, 3, 21)); break;
                    case "check": g.DrawLines(p, Points(3, 12, 9, 18, 21, 5)); break;
                    case "focus":
                        g.DrawEllipse(p, 8, 8, 8, 8);
                        for (int i = 0; i < 4; i++) { g.DrawLine(p, 3, 3, 8, 3); g.DrawLine(p, 3, 3, 3, 8); g.TranslateTransform(24, 0); g.RotateTransform(90); }
                        break;
                    case "calls": g.DrawArc(p, 4, 6, 16, 12, 0, 180); g.DrawEllipse(p, 9, 2, 6, 12); g.DrawLine(p, 12, 18, 12, 22); g.DrawLine(p, 8, 22, 16, 22); break;
                    case "music": g.DrawEllipse(p, 2, 16, 6, 5); g.DrawEllipse(p, 15, 13, 6, 5); g.DrawLines(p, Points(8, 18, 8, 6, 21, 3, 21, 15)); break;
                    case "watch": g.DrawBezier(p, 1, 12, 7, 2, 17, 2, 23, 12); g.DrawBezier(p, 1, 12, 7, 22, 17, 22, 23, 12); g.DrawEllipse(p, 9, 9, 6, 6); break;
                    case "layout":
                        g.DrawPolygon(p, Points(2, 7, 12, 2, 22, 7, 12, 12));
                        for (int i = 12; i <= 17; i += 5) g.DrawLines(p, Points(2, i, 12, i + 5, 22, i));
                        break;
                    case "gaming": g.DrawRectangle(p, 2, 6, 20, 13); g.DrawLine(p, 5, 12, 11, 12); g.DrawLine(p, 8, 9, 8, 15); g.DrawEllipse(p, 15, 13, 1, 1); g.DrawEllipse(p, 18, 10, 1, 1); break;
                    case "type": g.DrawRectangle(p, 2, 5, 20, 14); for (int i = 6; i <= 18; i += 4) g.DrawLine(p, i, 10, i + 1, 10); g.DrawLine(p, 8, 14, 16, 14); break;
                    case "activity": g.DrawLines(p, Points(1, 13, 6, 13, 10, 3, 14, 21, 18, 13, 23, 13)); break;
                    case "right": g.DrawLines(p, Points(9, 5, 16, 12, 9, 19)); break;
                }
            }
            g.Restore(save);
        }
    }
}
