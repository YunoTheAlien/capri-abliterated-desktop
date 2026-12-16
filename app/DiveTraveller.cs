using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace CapriDesktop
{
    // Local pixel art. Every layer shares a 64 by 80 canvas and the resident's half-scale foot anchor.
    internal sealed class DiveTraveller : IDisposable
    {
        internal static readonly string[] Labels = { "Traveller", "Body", "Skin", "Hair", "Hair dye", "Ears", "Tail", "Top", "Legs", "Boots" };
        internal static readonly string[][] Options = {
            new[] { "Female", "Male" }, new[] { "Peach", "Honey", "Umber", "Espresso" },
            new[] { "Bob", "Crop", "Ponytail", "Buns" }, new[] { "Chestnut", "Raven", "Snow", "Copper", "Orchid", "Lagoon" },
            new[] { "Fox", "Rabbit", "Cat", "Human" }, new[] { "Brush", "Puff", "Curled", "None" },
            new[] { "Jade wrap", "Berry coat", "Blue denim", "Honey vest" },
            new[] { "Ink trousers", "Cocoa shorts", "Indigo skirt" },
            new[] { "Chestnut", "Black", "Ivory", "Red" }
        };
        private static readonly Color[] Skin = { Color.FromArgb(229,174,131), Color.FromArgb(194,128,83), Color.FromArgb(150,84,56), Color.FromArgb(106, 64, 52) };
        private static readonly Color[] Hair = { Color.FromArgb(120, 63, 48), Color.FromArgb(55,44,49), Color.FromArgb(206,199,190), Color.FromArgb(171,76,39), Color.FromArgb(136,76,120), Color.FromArgb(51,98,98) };
        private static readonly Color[] Coats = { Color.FromArgb(44,104,91), Color.FromArgb(143,51,62), Color.FromArgb(63,88,116), Color.FromArgb(171,113,50) };
        private static readonly Color[] Legs = { Color.FromArgb(57, 51, 77), Color.SaddleBrown, Color.SlateBlue };
        private static readonly Color[] Boots = { Color.Sienna, Color.FromArgb(54, 43, 60), Color.Bisque, Color.Firebrick };
        private static readonly Color Ink = Color.FromArgb(42,27,24);
        private static readonly Color Trim = Color.FromArgb(205,152,80);
        private readonly Bitmap[] frames = new Bitmap[16];
        private int[] selected;

        internal static bool Valid(int[] values)
        {
            if (values == null || values.Length != Options.Length) return false;
            for (int i = 0; i < values.Length; i++) if (values[i] < 0 || values[i] >= Options[i].Length) return false;
            return true;
        }

        public void Dispose()
        {
            for (int i = 0; i < frames.Length; i++)
            {
                if (frames[i] != null) frames[i].Dispose();
                frames[i] = null;
            }
        }

        internal void Draw(Graphics g, int[] values, int face, int phase, int x, int y, int height)
        {
            bool same = selected != null;
            for (int i = 0; same && i < values.Length; i++) same = selected[i] == values[i];
            if (!same) { Dispose(); selected = (int[])values.Clone(); }
            int index = face * 4 + phase;
            if (frames[index] == null) frames[index] = Compose(values, face, phase);
            GraphicsState state = g.Save();
            g.InterpolationMode = InterpolationMode.HighQualityBilinear;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.DrawImage(frames[index], new Rectangle(x - height * 32 / 80, y - height * 77 / 80, height * 64 / 80, height));
            g.Restore(state);
        }

        private static Color Shade(Color c, int by)
        {
            return Color.FromArgb(Math.Max(0, Math.Min(255, c.R + by)), Math.Max(0, Math.Min(255, c.G + by)), Math.Max(0, Math.Min(255, c.B + by)));
        }

        private static void Patch(Graphics g, Color c, int x, int y, int w, int h)
        {
            DiveSession.Box(g, c, x, y, w, h);
        }

        private static void Round(Graphics g, Color c, int x, int y, int w, int h)
        {
            using (var path=new GraphicsPath())
            {
                path.AddEllipse(x,y,w,h);
                using (var light=new PathGradientBrush(path))
                {
                    light.CenterPoint=new PointF(x+w*.39f,y+h*.31f);
                    light.CenterColor=Shade(c,29);
                    light.SurroundColors=new[] { Shade(c,-35) };
                    light.FocusScales=new PointF(.24f,.23f);
                    g.FillPath(light,path);
                }
                using (var outline=new Pen(Ink,1.2f)) g.DrawPath(outline,path);
            }
        }

        private static void Shape(Graphics g, Color c, params int[] coords)
        {
            Point[] points = new Point[coords.Length / 2];
            for (int i = 0; i < points.Length; i++) points[i] = new Point(coords[2 * i], coords[2 * i + 1]);
            using (var path=new GraphicsPath())
            {
                path.AddPolygon(points);
                using (var b=new LinearGradientBrush(path.GetBounds(),Shade(c,22),Shade(c,-28),62f))
                    g.FillPath(b,path);
            }
            using (Pen line = new Pen(Ink)) g.DrawPolygon(line, points);
        }

        private static Bitmap Compose(int[] v, int face, int phase)
        {
            Bitmap sprite = new Bitmap(128, 160);
            bool side = face == 1 || face == 3, back = face == 0, female = v[0] == 0;
            int stride = phase == 1 ? -1 : phase == 3 ? 1 : 0;
            int bob = Math.Abs(stride);
            Color skin = Skin[v[1]], hair = Hair[v[3]], coat = Coats[v[6]], pants = Legs[v[7]], leather = Boots[v[8]];
            using (Graphics g = Graphics.FromImage(sprite))
            {
                g.ScaleTransform(2,2);
                g.SmoothingMode=SmoothingMode.AntiAlias;
                if (face == 3) { g.TranslateTransform(63, 0); g.ScaleTransform(-1, 1); }
                if (!back) Tail(g, v[5], hair, stride, side);
                for (int leg = -1; leg <= 1; leg += 2)
                {
                    int x = 32 + (side ? stride * 5 : 5) * leg;
                    int up = stride * leg > 0 ? 3 : 0;
                    Patch(g, Ink, x - 4, 59, 9, 14 - up);
                    Patch(g, v[7] == 0 ? pants : skin, x - 3, 60, 7, 13 - up);
                    Round(g, leather, x - 4, 69 - up, 10, 7);
                    Patch(g, Shade(leather, 42), x - 2, 71 - up, 4, 1);
                    Patch(g, Shade(leather,-18),x-3,68-up,8,2);
                    Patch(g, Trim,x+1,68-up,2,1);
                    Patch(g, Ink, x - 4, 75 - up, 10, 2);
                }
                g.TranslateTransform(0, -bob);
                int width = side ? 8 : female ? 10 : 12;
                Shape(g, pants, 32 - width, 55, 32 + width, 55, 34 + width, 65, 30 - width, 65);
                if (v[7] == 2)
                {
                    Shape(g, pants, 23, 55, 41, 55, 47, 67, 17, 67);
                    Patch(g, Shade(pants, 52), 21, 64, 22, 2);
                }
                Shape(g, coat, 32 - width, 43, 32 + width, 43, 31 + width, 60, 33 - width, 60);
                if (!back && !side)
                {
                    Shape(g, Color.Bisque, 25, 45, 39, 45, 32, 54);
                    if (v[6] == 0) Shape(g, Shade(coat, 45), 21, 57, 40, 45, 42, 47, 26, 59);
                    else if (v[6] == 2) Patch(g, Color.LightBlue, 24, 49, 16, 7);
                    else for (int i = 0; i < 2; i++) Patch(g, Trim, 31, 51 + i * 4, 2, 2);
                }
                if (!side)
                {
                    // Stitched shoulder strap and a small worn belt pouch.
                    using (var strap=new Pen(Color.FromArgb(95,54,32),3))
                    using (var seam=new Pen(Color.FromArgb(179,121,65),.7f))
                    {
                        g.DrawLine(strap,39,46,24,59);
                        g.DrawLine(seam,38,46,23,59);
                    }
                }
                Patch(g, Ink, 32 - width, 57, 2 * width, 4);
                Patch(g, Color.Sienna, 32 - width, 58, 2 * width, 2);
                Patch(g, Trim, 30, 57, 5, 4);
                Patch(g, Ink,31,58,3,2);
                if (!side)
                {
                    Round(g,Color.SaddleBrown,22,56,7,7);
                    Patch(g,Trim,24,59,2,1);
                }
                if (back) Tail(g, v[5], hair, stride, false);
                for (int arm = -1; arm <= (side ? -1 : 1); arm += 2)
                {
                    int ax = side ? 28 - stride * 4 : 28 + arm * (width + 1);
                    int ay = 47 + arm * stride * 2;
                    Round(g, skin, ax + 1, ay + 8, 7, 8);
                    Round(g, v[6] == 3 ? Color.Bisque : coat, ax, ay, 9, 12);
                    Patch(g, Trim, ax + 1, ay + 8, 7, 2);
                }
                // Let the coat and swinging arms read beneath the head.
                g.TranslateTransform(32,46);
                g.ScaleTransform(.89f,.94f);
                g.TranslateTransform(-32,-48);
                if (v[2] == 2) Round(g, hair, side ? 5 : 15, 19, 16, 32);
                if (v[2] == 3)
                {
                    Round(g, hair, 9, 11, 16, 17);
                    if (!side) Round(g, hair, 39, 11, 16, 17);
                }
                Round(g, hair, 13, 14, 38, v[2] == 0 ? 36 : 32);
                if (v[4] != 3)
                    for (int ear = -1; ear <= 1; ear += 2)
                    {
                        int ex = side ? 29 + ear * 6 : 32 + ear * 12;
                        if (v[4] == 1)
                        {
                            Round(g, hair, ex - 4, 2, 9, 20);
                            DiveSession.Oval(g, Color.RosyBrown, ex - 2, 5, 5, 13);
                        }
                        else
                        {
                            int point = v[4] == 0 ? 5 : 10;
                            Shape(g, hair, ex - 7, 22, ex + ear * 5, point, ex + 7, 22);
                            Shape(g, Color.RosyBrown, ex - 3, 20, ex + ear * 4, point + 6, ex + 4, 20);
                        }
                    }
                if (!back)
                {
                    int fx = side ? 37 : 32;
                    Round(g, skin, fx - 16, 21, 32, 27);
                    for (int eye = side ? 1 : -1; eye <= 1; eye += 2)
                    {
                        int ex = fx + (side ? 6 : 8) * eye;
                        Round(g,Ink,ex-2,34,4,6);
                        Patch(g, female ? Color.CadetBlue : Color.Peru, ex-1,37,2,2);
                        Patch(g, Color.Ivory, ex-1,35,1,1);
                        Patch(g, Shade(hair,-12),ex-3,32,6,1);
                        Patch(g, Color.FromArgb(110,168,70,47),ex-2,41,5,2);
                    }
                    Patch(g, Ink, fx + (side ? 10 : -1), 44, 3, 1);
                    if (v[2] == 0 || side) Round(g, hair, 14, 24, 8, 21);
                    if (v[2] == 0 && !side) Round(g, hair, 43, 24, 7, 21);
                }
                Round(g,hair,15,14,34,15);
                if (!back)
                {
                    int fringe = v[2] == 1 ? 27 : 32;
                    Shape(g, hair, 15, 27, 17, 22, 30, 17, 45, 20, 50, 29, 38, 25, 36, fringe, 29, 25, 24, fringe, 23, 26, 17, 32);
                }
                for(int j=0;j<9;j++)
                {
                    int root=26+j, tip=16+j*4;
                    int end=back ? 39+(j%3)*2 : 25+(j%3);
                    using (var lockLine=new Pen(Shade(hair,j%2==0 ? 29 : -13),1.2f))
                        g.DrawBezier(lockLine,root,16,(root+tip)/2,17,tip,21,tip,end);
                }
                using (var gleam=new Pen(Shade(hair,63),1.3f))
                    g.DrawBezier(gleam,20,22,22,19,25,18,28,18);
                if (v[2] == 2 || v[2] == 3) Round(g, coat, 13, 21, 6, 6);
            }
            return sprite;
        }

        private static void Tail(Graphics g, int style, Color hair, int stride, bool side)
        {
            if (style == 3) return;
            int y = 43 + stride * 2;
            if (style == 0)
            {
                Shape(g, hair, 28, 59, 16, 53, 4, y, 4, 57, 10, 65, 23, 65);
                Shape(g, Color.Bisque, 4, y, 15, 53, 11, 54, 10, 58, 4, 55);
            }
            else if (style == 1) Round(g, Color.Bisque, side ? 13 : 22, 55, 13, 12);
            else
            {
                using (Pen edge = new Pen(Ink, 6))
                using (Pen fill = new Pen(hair, 4))
                    foreach (Pen pen in new[] { edge, fill }) g.DrawBezier(pen, 29, 60, 4, 77, 1, y, 12, 52);
            }
        }
    }
}
