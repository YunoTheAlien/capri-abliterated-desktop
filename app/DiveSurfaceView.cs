using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace CapriDesktop
{
    internal sealed partial class DiveSession
    {
        private bool FurnishingPart(Graphics g,string kind,Rectangle box)
        {
            if (kind!=DiveWorld.OfficeChair && kind!=DiveWorld.Desk && !DiveWorld.TopItem(kind)) return false;
            GraphicsState state=g.Save();
            g.TranslateTransform(box.X,box.Y);
            g.ScaleTransform(box.Width/64f,box.Height/64f);
            if (kind==DiveWorld.Desk) Desktop(g,false,false);
            else if (kind==DiveWorld.OfficeChair)
            {
                g.TranslateTransform(64,0);
                g.RotateTransform(90);
                Sample(g,"neoni-workstation-west",new Rectangle(139,79,67,91),new Rectangle(9,3,46,58));
            }
            else if (kind==DiveWorld.Monitor)
            {
                Sample(g,"neoni-workstation-north",new Rectangle(70,31,116,50),new Rectangle(5,1,54,23),
                    6,1,58,1,59,18,42,18,42,24,22,24,22,18,5,18);
                Sample(g,"neoni-workstation-north",new Rectangle(86,87,82,31),new Rectangle(12,25,40,16));
            }
            else if (kind==DiveWorld.Sink)
                Sample(g,"neoni-sink-counter",new Rectangle(78,7,102,79),new Rectangle(5,1,54,42),
                    5,10,28,10,30,1,35,1,36,10,59,10,59,43,5,43);
            else if (kind==DiveWorld.Biscuits)
                Sample(g,"neoni-cafe-service-counter",new Rectangle(246,26,80,66),new Rectangle(9,4,46,38));
            else if (kind==DiveWorld.Espresso)
                Sample(g,"neoni-cafe-service-counter",new Rectangle(141,10,64,74),new Rectangle(13,0,38,44));
            else if (kind==DiveWorld.DeskPlant)
                Sample(g,"neoni-workstation-north",new Rectangle(196,47,35,38),new Rectangle(14,3,36,39),
                    15,13,20,12,19,6,26,7,31,3,36,8,44,7,44,13,50,16,47,26,43,29,41,38,35,41,26,41,21,37,20,29,15,28,17,21,14,17);
            else if (kind==DiveWorld.Reading)
                Sample(g,"neoni-books-and-mug",new Rectangle(6,8,115,112),new Rectangle(11,2,42,41));
            g.Restore(state);
            return true;
        }

        private void Sample(Graphics g,string source,Rectangle crop,Rectangle target,params int[] outline)
        {
            Bitmap art=Picture(source);
            if (art==null) return;
            GraphicsState state=g.Save();
            if (outline.Length!=0)
            {
                Point[] points=new Point[outline.Length/2];
                for (int i=0;i<points.Length;i++) points[i]=new Point(outline[2*i],outline[2*i+1]);
                using (GraphicsPath shape=new GraphicsPath())
                {
                    shape.AddPolygon(points);
                    g.SetClip(shape,CombineMode.Intersect);
                }
            }
            g.DrawImage(art,target,crop,GraphicsUnit.Pixel);
            g.Restore(state);
        }

        private void Desktop(Graphics g,bool left,bool right)
        {
            Bitmap wood=Picture("neoni-workstation-north");
            if (wood==null) return;
            GraphicsState state=g.Save();
            g.ScaleTransform(.5f,1);
            // Continue the bare wood grain between the end rails.
            g.DrawImage(wood,new Rectangle(0,0,128,6),new Rectangle(32,51,32,6),GraphicsUnit.Pixel);
            g.DrawImage(wood,new Rectangle(0,6,128,42),new Rectangle(25,107,43,19),GraphicsUnit.Pixel);
            using (var wash=new LinearGradientBrush(new Rectangle(0,6,128,42),
                Color.FromArgb(104,45,23,14),Color.FromArgb(18,213,165,108),90f))
                g.FillRectangle(wash,0,6,128,42);
            g.DrawImage(wood,new Rectangle(0,48,128,16),new Rectangle(28,127,60,40),GraphicsUnit.Pixel);
            if (!left) g.DrawImage(wood,new Rectangle(0,0,6,64),new Rectangle(14,51,12,118),GraphicsUnit.Pixel);
            if (!right) g.DrawImage(wood,new Rectangle(122,0,6,64),new Rectangle(230,51,12,118),GraphicsUnit.Pixel);
            g.Restore(state);
        }

        internal void DrawTop(Graphics g,string kind,Rectangle box,int turn,int support)
        {
            // Offset toward the back of the supporting slab. Turning the object
            // only rotates it around the centre of that usable surface.
            int facing=World.Turn(World.At(support));
            int offset=box.Width*(World.Kind(support)==DiveWorld.Desk ? 8 : 10)/64;
            box.Offset(new[]{0,offset,0,-offset}[facing],new[]{-offset,0,offset,0}[facing]);
            GraphicsState state=g.Save();
            g.TranslateTransform(box.X+box.Width/2f,box.Y+box.Height/2f);
            g.RotateTransform(turn*90);
            box.X=-box.Width/2;
            box.Y=-box.Height/2+box.Height*10/64;
            FurnishingPart(g,kind,box);
            g.Restore(state);
        }
    }
}
