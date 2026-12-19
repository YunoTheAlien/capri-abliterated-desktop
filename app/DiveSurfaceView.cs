using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace CapriDesktop
{
    internal sealed partial class DiveSession
    {
        // Upright views in the filtered 418 x 418 sheet, ordered by clockwise
        // turns. The bowl and sewing box use the opposite column order.
        private static readonly Rectangle[,] TableViews={
            {new Rectangle(9,16,95,76),new Rectangle(111,16,95,76),new Rectangle(213,12,95,76),new Rectangle(315,16,95,76)},
            {new Rectangle(12,111,86,83),new Rectangle(320,111,86,83),new Rectangle(219,110,86,83),new Rectangle(118,111,86,83)},
            {new Rectangle(9,209,92,86),new Rectangle(316,209,92,86),new Rectangle(214,206,92,86),new Rectangle(115,209,92,86)},
            {new Rectangle(20,309,76,101),new Rectangle(117,309,76,101),new Rectangle(224,307,76,101),new Rectangle(323,309,76,101)}
        };

        private bool TablePicture(Graphics g,string kind,Rectangle box,int turn)
        {
            int row=Array.IndexOf(DiveWorld.TableDecor,kind);
            if (row<0) return false;
            int kitchen=row-TableViews.GetLength(0);
            Bitmap sheet=Picture(kitchen<0 ? "tabletop" : "kitchen-tops");
            if (sheet==null) return true;
            Rectangle view;
            if (kitchen<0) view=TableViews[row,turn&3];
            else
            {
                // Jug and mortar run anticlockwise on the sheet. Use a fixed
                // scale per row so the narrow profiles keep their proportions.
                int column=(kitchen==1 || kitchen==4 ? -turn : turn)&3;
                view=new Rectangle(column*128+1,kitchen*128+1,126,126);
            }
            // Set the base down inside the slab, independent of the direction
            // of the desk. A tall brush can project above its back edge.
            int width=(int)Math.Round(Math.Min(box.Width*.76,box.Height*.79*view.Width/view.Height));
            int height=width*view.Height/view.Width;
            var target=new Rectangle(box.X+(box.Width-width)/2,box.Y+box.Height*3/4-height,width,height);
            g.DrawImage(sheet,target,view,GraphicsUnit.Pixel);
            return true;
        }

        // Crop the chair from each matching workstation. The wheels belong
        // at the foot of the sprite even when the sitter faces north.
        private void OfficeSeat(Graphics g,Rectangle box,int turn,bool backOnly=false)
        {
            GraphicsState state=g.Save();
            g.TranslateTransform(box.X,box.Y);
            g.ScaleTransform(box.Width/64f,box.Height/64f);
            switch (turn&3)
            {
                case 0:
                    if (backOnly) g.SetClip(new Rectangle(0,34,64,30),CombineMode.Intersect);
                    Sample(g,"neoni-workstation-north",new Rectangle(85,136,85,89),new Rectangle(6,4,52,55),
                        6,16,13,13,16,7,22,5,41,5,49,7,51,13,58,16,58,59,6,59);
                    break;
                case 1:
                    Sample(g,"neoni-workstation-east",new Rectangle(50,79,64,91),new Rectangle(12,3,42,56));
                    break;
                case 2:
                    Sample(g,"neoni-workstation-south",new Rectangle(85,32,85,80),new Rectangle(6,5,52,51));
                    break;
                case 3:
                    Sample(g,"neoni-workstation-west",new Rectangle(141,79,65,91),new Rectangle(10,3,42,56));
                    break;
            }
            g.Restore(state);
        }

        private bool FurnishingPart(Graphics g,string kind,Rectangle box)
        {
            if (kind==DiveWorld.OfficeChair) { OfficeSeat(g,box,0); return true; }
            if (kind!=DiveWorld.Desk && !DiveWorld.TopItem(kind)) return false;
            if (TablePicture(g,kind,box,0)) return true;
            GraphicsState state=g.Save();
            g.TranslateTransform(box.X,box.Y);
            g.ScaleTransform(box.Width/64f,box.Height/64f);
            if (kind==DiveWorld.Desk) Desktop(g,false,false);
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
            int anchor=World.At(support);
            int facing=World.Turn(anchor);
            if (anchor!=0)
            {
                Size size=World.Foot(World.Kind(anchor),facing);
                int dx=DiveWorld.X(support)-DiveWorld.X(anchor),dy=DiveWorld.Y(support)-DiveWorld.Y(anchor);
                Rectangle slab=FittingBox(anchor,new Rectangle(box.X-dx*box.Width,box.Y-dy*box.Height,
                    size.Width*box.Width,size.Height*box.Height),size.Width,size.Height);
                slab=CounterHeight(anchor,World.Kind(anchor),slab,size.Width);
                box=new Rectangle(slab.X+dx*slab.Width/size.Width,slab.Y+dy*slab.Height/size.Height,
                    slab.Width/size.Width,slab.Height/size.Height);
            }
            string host=World.Kind(support);
            if (host==DiveWorld.CounterTile || host=="neoni-straight-counter" || host=="neoni-corner-counter")
            {
                // Keep the basin and small appliances on the shallower worktop.
                int inset=box.Height/9;
                if ((facing&1)==0) { if (facing==2) box.Y+=inset; box.Height-=inset; }
                else { if (facing==1) box.X+=inset; box.Width-=inset; }
            }
            int offset=box.Width*(host==DiveWorld.Desk ? 8 : 10)/64;
            box.Offset(new[]{0,offset,0,-offset}[facing],new[]{-offset,0,offset,0}[facing]);
            if (TablePicture(g,kind,box,turn)) return;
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
