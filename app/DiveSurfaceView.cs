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

        private static readonly Rectangle[,] KyotoProps={
            {Cut(33,57,281,301),Cut(420,45,516,301),Cut(655,57,906,301),Cut(1046,45,1145,301)},
            {Cut(48,353,274,610),Cut(365,353,565,610),Cut(674,353,894,610),Cut(1007,353,1206,610)},
            {Cut(16,690,294,915),Cut(368,690,535,915),Cut(642,690,925,915),Cut(1028,690,1207,915)},
            {Cut(41,949,267,1229),Cut(384,949,566,1229),Cut(671,949,898,1229),Cut(995,949,1179,1229)}
        };

        private static readonly Rectangle[,] KyotoTable={
            { Cut(33,79,284,274),Cut(399,79,544,274),Cut(658,80,908,274),Cut(1025,79,1170,274) },
            { Cut(38,362,280,581),Cut(1020,361,1173,580),Cut(662,361,905,581),Cut(395,360,549,580) },
            { Cut(22,672,297,908),Cut(398,673,544,907),Cut(643,672,920,908),Cut(1023,672,1169,907) },
            { Cut(74,963,239,1240),Cut(405,963,533,1240),Cut(701,963,866,1240),Cut(1032,966,1161,1240) },
            { Cut(47,22,307,305),Cut(386,24,558,305),Cut(681,22,908,305),Cut(1014,24,1186,305) },
            { Cut(59,344,312,605),Cut(1002,344,1186,605),Cut(688,341,888,605),Cut(378,344,561,605) },
            { Cut(64,653,276,889),Cut(370,653,555,889),Cut(689,655,888,889),Cut(1010,655,1196,889) },
            { Cut(19,950,311,1228),Cut(356,951,581,1228),Cut(647,951,938,1228),Cut(993,950,1212,1228) },
            { Cut(89,60,281,274),Cut(402,52,566,274),Cut(685,61,876,274),Cut(999,54,1163,274) },
            { Cut(35,390,329,578),Cut(1010,389,1173,578),Cut(640,392,920,579),Cut(401,385,562,578) },
            { Cut(40,710,315,890),Cut(396,709,564,889),Cut(644,715,908,889),Cut(997,707,1169,889) },
            { Cut(49,936,313,1230),Cut(399,936,563,1226),Cut(649,936,914,1229),Cut(1002,936,1165,1226) },
        };

        private bool TablePicture(Graphics g,string kind,Rectangle box,int turn)
        {
            int prop=kind==DiveWorld.Monitor ? 0 : kind==DiveWorld.Espresso ? 1 :
                kind==DiveWorld.Sink ? 2 : kind==DiveWorld.DeskPlant ? 3 : -1;
            if (prop>=0)
            {
                Bitmap art=Picture("kyoto-props");
                if (art!=null && art.Width==1254 && art.Height==1254)
                {
                    Rectangle src=KyotoProps[prop,turn&3];
                    int h=box.Height*(prop==2 ? 38 : 44)/Unit;
                    int w=Math.Min(box.Width,h*src.Width/src.Height);
                    var state=g.Save();
                    g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                    g.DrawImage(art,new Rectangle(box.X+(box.Width-w)/2,box.Y+box.Height*3/4-h,w,h),src,GraphicsUnit.Pixel);
                    g.Restore(state);
                    return true;
                }
            }
            int row=Array.IndexOf(DiveWorld.TableDecor,kind);
            if (kind==DiveWorld.Biscuits) row=10;
            if (kind==DiveWorld.Reading || kind=="neoni-books-and-mug") row=11;
            if (row<0) return false;
            Bitmap fresh=Picture(row<4 ? "kyoto-food" : row<8 ? "kyoto-tea" : "kyoto-study");
            if (fresh!=null && fresh.Width==1254 && fresh.Height==1254)
            {
                Rectangle src=KyotoTable[row,turn&3];
                int h=Math.Min(box.Height*2/3,box.Width*3*src.Height/(4*src.Width));
                int w=h*src.Width/src.Height;
                var state=g.Save();
                g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                g.DrawImage(fresh,new Rectangle(box.X+(box.Width-w)/2,box.Y+box.Height*3/4-h,w,h),src,GraphicsUnit.Pixel);
                g.Restore(state);
                return true;
            }
            if (row>=10) return false;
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
            if (backOnly)
            {
                var clip=g.Save();
                g.SetClip(new Rectangle(box.X,box.Y+box.Height/2,box.Width,box.Height/2),CombineMode.Intersect);
                bool drawn=KyotoPiece(g,DiveWorld.OfficeChair,box,turn,0,0,box.Width);
                g.Restore(clip);
                if (drawn) return;
            }
            else if (KyotoPiece(g,DiveWorld.OfficeChair,box,turn,0,0,box.Width)) return;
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

        // Select the upright chair for its approach side. The same seat centre
        // positions both the upholstery and the actor. Only the slab turns.
        private bool DiningChair(Graphics g,Rectangle box,int face,bool back)
        {
            Bitmap seating=Picture("kyoto-seating");
            if (seating!=null && seating.Width==1254 && seating.Height==1254)
            {
                var state=g.Save();
                if (back) g.SetClip(new Rectangle(box.X,box.Y+box.Height/3,box.Width,box.Height),CombineMode.Intersect);
                g.DrawImage(seating,box,FurnitureViews[19,(face+2)%4],GraphicsUnit.Pixel);
                g.Restore(state);
                return true;
            }
            Bitmap chairs=TeaSheet();
            if (chairs==null) return false;
            int id=face==0 ? 5 : face==2 ? 4 : face==1 ? 2 : 3;
            Rectangle crop=TeaPieces[id];
            if (back)
            {
                int cut=crop.Height/3;
                crop.Y+=cut;
                crop.Height-=cut;
                box.Y+=box.Height/3;
                box.Height-=box.Height/3;
            }
            g.DrawImage(chairs,box,crop,GraphicsUnit.Pixel);
            return true;
        }

        // A two-square dining set has two chairs on each long side and
        // one on each end. The north row goes behind the top, south in front.
        private static Point DiningCentre(bool across,int face,int place)
        {
            int along=place==0 ? 43 : 85;
            if ((face&1)==0) return new Point(across ? along : 64,face==0 ? 101 : 19);
            return new Point(face==1 ? 16 : 112,across ? 61 : along);
        }

        private static Rectangle DiningSurface(bool across)
        {
            return across ? new Rectangle(21,28,86,52) : new Rectangle(34,24,60,60);
        }

        // Keep the table's existing contents and light in front of the far sitter.
        private void ClipDiningFront(Graphics g,int cell)
        {
            int at=World.At(World.Seated);
            Rectangle box=DiningBox(at,cell),top=DiningSurface((World.Turn(at)&1)==0);
            g.ExcludeClip(new Rectangle(box.Left+top.X*box.Width/128,box.Top+top.Y*box.Height/128,
                top.Width*box.Width/128,box.Height));
        }

        private bool DiningGroup(Graphics g,Rectangle box,int turn,bool overlap)
        {
            Bitmap wood=Picture("kyoto-living");
            if (wood==null || wood.Width!=1254 || wood.Height!=1254) return false;
            bool across=(turn&1)==0;
            var state=g.Save();
            g.TranslateTransform(box.X,box.Y);
            g.ScaleTransform(box.Width/128f,box.Height/128f);
            for(int face=2;face>=0;face-=2)
            {
                if (face==0 && !overlap)
                {
                    Rectangle surface=DiningSurface(across);
                    int left=surface.X,top=surface.Y,w=surface.Width,h=surface.Height;
                    g.DrawImage(wood,new Rectangle(left,top,w,h+19),FurnitureViews[41,turn&3],GraphicsUnit.Pixel);
                }
                if (overlap && face==2) continue;
                for (int place=0;place<(across ? 2 : 1);place++)
                {
                    Point seat=DiningCentre(across,face,place);
                    DiningChair(g,new Rectangle(seat.X-18,seat.Y-30,36,face==0 ? 52 : 55),face,overlap);
                }
            }
            if (!overlap)
                for (int side=1;side<=3;side+=2)
                    for(int place=0;place<(across ? 1 : 2);place++)
                    {
                        Point seat=DiningCentre(across,side,place);
                        DiningChair(g,new Rectangle(seat.X-16,seat.Y-31,32,51),side,false);
                    }
            g.Restore(state);
            return true;
        }

        private Rectangle DiningBox(int at,int cell)
        {
            return FittingBox(at,new Rectangle(DiveWorld.X(at)*cell,DiveWorld.Y(at)*cell,cell*2,cell*2),2,2);
        }

        private void DiningPosition(int cell,ref int x,ref int y)
        {
            int p=World.Seated;
            if (World.Kind(p)!="neoni-dining-set") return;
            int at=World.At(p),face=World.S.Facing;
            Rectangle box=DiningBox(at,cell);
            Point seat=DiningCentre((World.Turn(at)&1)==0,face,(face&1)==0 ? (p-at)%100 : (p-at)/100);
            x=box.Left+box.Width*seat.X/128;
            y=box.Top+box.Height*seat.Y/128+(face==0 ? cell/3 : cell/2);
        }

        private void DiningOverlap(Graphics g,int cell)
        {
            int at=World.At(World.Seated);
            if (World.Kind(at)=="neoni-dining-set" && World.S.Facing==0)
                DiningGroup(g,DiningBox(at,cell),World.Turn(at),true);
            if (World.Kind(at)=="neoni-dining-chair" && World.S.Facing==0)
                DiningChair(g,FittingBox(at,new Rectangle(DiveWorld.X(at)*cell,DiveWorld.Y(at)*cell,cell,cell),1,1),0,true);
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
                slab=CounterHeight(World.Kind(anchor),slab,box.Y+(size.Height-dy)*box.Height,box.Height,size.Height);
                int stride=World.Kind(anchor)=="neoni-corner-counter" ? box.Height : slab.Height/size.Height;
                box=new Rectangle(slab.X+dx*slab.Width/size.Width,slab.Y+dy*stride,
                    slab.Width/size.Width,slab.Height-(size.Height-1)*stride);
            }
            string host=World.Kind(support);
            int row=FurnitureRow(host);
            bool raised=(row==12 || row==13 || row==20 || row==21) && Picture(KyotoFurniture[row/4])!=null;
            if (raised)
            {
                // The slab stays above its vertical face for all four turns.
                // The support tile supplies the horizontal placement, even
                // when a desk has its long edge running up the screen.
                int lift=box.Height*(row==12 ? 29 : 26)/64;
                box.Offset(0,-lift);
            }
            else if (host==DiveWorld.CounterTile || host=="neoni-straight-counter" || host=="neoni-corner-counter")
            {
                // Keep the basin and small appliances on the shallower worktop.
                int inset=box.Height/6;
                if ((facing&1)==0) { if (facing==2) box.Y+=inset; box.Height-=inset; }
                else { if (facing==1) box.X+=inset; box.Width-=inset; }
            }
            int offset=raised ? 0 : box.Width*(host==DiveWorld.Desk ? 8 : 10)/64;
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
