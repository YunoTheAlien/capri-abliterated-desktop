using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace CapriDesktop
{
    internal sealed partial class DiveSession
    {
        internal void OrientedPiece(Graphics g, string kind, Rectangle box, int turns)
        {
            if (kind=="neoni-dining-set" && DiningGroup(g,box,turns,false)) return;
            if (KyotoPiece(g,kind,box,turns,0,0,0)) return;
            if (turns==0) { DrawPiece(g,kind,box); return; }
            if (TablePicture(g,kind,box,turns)) return;
            if (CafeFitting(g,kind,box,turns,0,0)) return;
            GraphicsState state = g.Save();
            g.TranslateTransform(box.X+box.Width/2f,box.Y+box.Height/2f);
            g.RotateTransform(turns*90);
            int w = (turns&1)==0 ? box.Width : box.Height, h = (turns&1)==0 ? box.Height : box.Width;
            DrawPiece(g,kind,new Rectangle(-w/2,-h/2,w,h));
            g.Restore(state);
        }

        // Source pixels inside the sheet padding. Keep the appliance faces, upholstery
        // and worktops flush with the build grid at every zoom.
        private static readonly Dictionary<string,Rectangle> Trim = new Dictionary<string,Rectangle> {
            {"neoni-television-west",new Rectangle(26,13,76,230)},
            {"neoni-television-east",new Rectangle(25,13,78,230)},
            {"neoni-corner-sofa",new Rectangle(16,14,222,228)},
            {"neoni-three-seat-sofa",new Rectangle(57,7,270,113)},
            {"neoni-armchair",new Rectangle(9,7,111,113)},
            {"neoni-corner-counter",new Rectangle(30,15,196,226)},
            {"neoni-sink-counter",new Rectangle(37,8,181,111)},
            {"neoni-straight-counter",new Rectangle(25,8,205,111)},
            {"neoni-starter-stove",new Rectangle(18,7,91,112)},
            {"neoni-starter-refrigerator",new Rectangle(24,7,80,112)},
            {DiveWorld.Pantry,new Rectangle(13,7,102,113)},
            {"neoni-washing-machine",new Rectangle(15,7,98,113)},
            {"neoni-clothes-dryer",new Rectangle(14,7,99,113)},
            {"neoni-bathtub",new Rectangle(15,7,224,114)},
            {"neoni-bathroom-vanity",new Rectangle(9,7,110,113)},
            {"neoni-craft-workbench",new Rectangle(54,7,276,113)},
            {"work-table",new Rectangle(60,7,263,113)},
            {"neoni-cafe-service-counter",new Rectangle(55,7,274,113)},
            {"neoni-clinic-reception",new Rectangle(27,7,201,113)},
            {"neoni-public-bench",new Rectangle(14,14,228,100)},
            {"neoni-queen-bed",new Rectangle(14,20,228,215)},
            {"neoni-dining-set",new Rectangle(13,32,229,192)},
            {"neoni-coffee-table",new Rectangle(25,7,207,113)},
            {"neoni-parts-shelf",new Rectangle(34,6,187,114)},
            {"neoni-cafe-booth",new Rectangle(24,7,207,113)},
            {"neoni-cafe-table-for-two",new Rectangle(14,39,228,178)},
            {"neoni-grocery-pantry-shelf",new Rectangle(24,7,207,114)},
            {"neoni-grocery-produce-display",new Rectangle(14,9,229,111)},
            {"neoni-medical-cabinet",new Rectangle(12,6,103,114)},
            {"neoni-clinic-examination-bed",new Rectangle(7,28,113,200)},
            {"neoni-waiting-room-chairs",new Rectangle(14,15,229,98)},
            {"neoni-3d-printer",new Rectangle(8,6,112,114)},
            {"neoni-soldering-station",new Rectangle(7,16,113,94)},
            {"neoni-bedside-table",new Rectangle(16,7,95,113)},
            {"neoni-low-bookshelf",new Rectangle(13,18,229,93)},
            {"neoni-workstation-west",new Rectangle(46,14,163,229)},
            {"neoni-workstation-east",new Rectangle(47,15,161,227)},
            {"neoni-workstation-north",new Rectangle(14,28,228,199)},
            {"neoni-workstation-south",new Rectangle(14,29,227,197)}
        };

        // Use the same cushion pitch on both sides of a join. Only the two
        // exposed ends of a run have the armrest and throw pillow from the sheet.
        private void Cushion(Graphics g,Bitmap sheet,int x,bool openLeft,bool openRight)
        {
            int left=openLeft ? 57 : openRight ? 231 : 153;
            int width=openLeft ? 96 : openRight ? 95 : 78;
            g.DrawImage(sheet,new Rectangle(x,0,Unit,Unit),new Rectangle(left,7,width,112),GraphicsUnit.Pixel);
        }

        private void Sofa(Graphics g,int start,string kind,int turn,int moving)
        {
            Bitmap sheet=Picture("neoni-three-seat-sofa");
            if (sheet==null) return;
            int across=DiveWorld.Steps[(turn+1)%4], down=DiveWorld.Steps[(turn+2)%4];
            if (kind=="neoni-corner-sofa")
            {
                Bitmap elbow=Picture(kind);
                if (elbow==null) return;
                g.DrawImage(elbow,new Rectangle(0,0,Unit,Unit),new Rectangle(16,15,111,108),GraphicsUnit.Pixel);
                Cushion(g,sheet,Unit,false,!World.Joined(start+across,across,turn,kind,moving));
                g.TranslateTransform(0,2*Unit);
                g.RotateTransform(-90);
                Cushion(g,sheet,0,!World.Joined(start+down,down,(turn+3)%4,kind,moving),false);
                return;
            }
            int count=World.Foot(kind).Width;
            bool left=World.Joined(start,-across,turn,kind,moving);
            bool right=World.Joined(start+across*(count-1),across,turn,kind,moving);
            if (!left && !right) { DrawPiece(g,kind,new Rectangle(0,0,count*Unit,Unit)); return; }
            for (int i=0;i<count;i++) Cushion(g,sheet,i*Unit,i==0 && !left,i==count-1 && !right);
        }

        // Work in the unrotated piece's coordinates. Ends meeting another unit
        // lose their raised trim. Exposed ends retain the original finished edge.
        private void Section(Graphics g, string kind, int turn, int at, Size size, int moving)
        {
            if (kind==DiveWorld.Desk)
            {
                int step=DiveWorld.Steps[(turn+1)%4];
                int first=at-Math.Min(step,0);
                GraphicsState state=g.Save();
                g.ScaleTransform(2,1);
                Desktop(g,World.Joined(first,-step,turn,kind,moving),World.Joined(first+step,step,turn,kind,moving));
                g.Restore(state);
                return;
            }
            Bitmap image=Picture(kind==DiveWorld.CounterTile ? "neoni-straight-counter" : kind=="work-table" ? "neoni-repair-workbench" : kind);
            if (image==null) return;
            int w=size.Width*Unit, h=size.Height*Unit;
            int across=DiveWorld.Steps[(turn+1)%4], down=DiveWorld.Steps[(turn+2)%4];
            int start=at-Math.Min(0,across)*(size.Width-1)-Math.Min(0,down)*(size.Height-1);
            if (DiveWorld.Sofa(kind)) { Sofa(g,start,kind,turn,moving); return; }
            bool left=World.Joined(start,-across,turn,kind,moving);
            bool right=World.Joined(start+across*(size.Width-1),across,turn,kind,moving);
            bool tools=kind=="neoni-craft-workbench" || kind=="neoni-repair-workbench" || kind=="work-table";
            if ((tools || (floor==3 && kind=="neoni-grocery-produce-display")) &&
                MarketTable(g,tools,w,turn,left,right,tools && floor!=3 ? kind : null)) return;
            if (kind=="neoni-corner-counter")
            {
                // Split at the elbow so both arms are exactly one tile deep.
                bool extend=World.Joined(start+down,down,(turn+3)%4,kind,moving);
                int x=30, y=15, elbow=111, bottom=126;
                int endX=right ? 219 : 226, endY=extend ? 203 : 240;
                g.DrawImage(image,new Rectangle(0,0,Unit,Unit),Rectangle.FromLTRB(x,y,elbow,bottom),GraphicsUnit.Pixel);
                g.DrawImage(image,new Rectangle(Unit,0,Unit,31),Rectangle.FromLTRB(elbow,y,endX,89),GraphicsUnit.Pixel);
                g.DrawImage(image,new Rectangle(Unit,31,Unit,Unit-31),Rectangle.FromLTRB(elbow,89,endX,bottom),GraphicsUnit.Pixel);
                if (extend && Picture("neoni-straight-counter")!=null)
                {
                    g.TranslateTransform(0,2*Unit);
                    g.RotateTransform(-90);
                    g.DrawImage(Picture("neoni-straight-counter"),new Rectangle(0,0,Unit,Unit),new Rectangle(31,8,193,111),GraphicsUnit.Pixel);
                }
                else g.DrawImage(image,new Rectangle(0,Unit,Unit,Unit),Rectangle.FromLTRB(x,bottom,elbow,endY),GraphicsUnit.Pixel);
                return;
            }
            Rectangle source;
            if (kind==DiveWorld.CounterTile || (kind==DiveWorld.Pantry && (left || right))) kind="neoni-straight-counter";
            if (kind=="neoni-straight-counter" || kind=="neoni-sink-counter" ||
                kind=="neoni-cafe-service-counter" || kind=="neoni-clinic-reception")
            {
                Worktop(g,kind,image,w,left,right);
                return;
            }
            if (!Trim.TryGetValue(kind,out source)) { DrawPiece(g,kind,new Rectangle(0,0,w,h)); return; }

            // The clinic pair shares a lamp. Turn the chairs to face
            // north but keep the lamp and its books upright.
            if (kind=="neoni-waiting-room-chairs" && turn==2)
            {
                g.DrawImage(image,new Rectangle(0,0,49,h),Rectangle.FromLTRB(14,15,101,113),GraphicsUnit.Pixel);
                g.DrawImage(image,new Rectangle(w-49,0,49,h),Rectangle.FromLTRB(156,15,243,113),GraphicsUnit.Pixel);
                g.TranslateTransform(w,h);
                g.RotateTransform(180);
                g.DrawImage(image,new Rectangle(49,0,w-98,h),Rectangle.FromLTRB(101,15,156,113),GraphicsUnit.Pixel);
                return;
            }
            // Cut back only the finished sides where the neighbouring piece
            // supplies the continuation. Keep functional details on the fronts.
            int trim=0;
            switch (kind)
            {
                case "neoni-bathroom-vanity": trim=5; break;
                case "neoni-cafe-booth": trim=12; break;
                case "neoni-waiting-room-chairs": trim=17; break;
                case "neoni-public-bench": trim=36; break;
                case "neoni-craft-workbench": case "work-table": trim=17; break;
                case "neoni-low-bookshelf": case "neoni-parts-shelf":
                case "neoni-grocery-pantry-shelf": case "neoni-grocery-produce-display": trim=18; break;
            }
            if (left) { source.X+=trim; source.Width-=trim; }
            if (right) source.Width-=trim;
            DrawTrimmed(g,kind,image,new Rectangle(0,0,w,h),source);
        }

        private static void DrawTrimmed(Graphics g,string kind,Bitmap image,Rectangle box,Rectangle source)
        {
            if (kind!="neoni-craft-workbench" && kind!="work-table")
            {
                g.DrawImage(image,box,source,GraphicsUnit.Pixel);
                return;
            }
            // Cool the wood and lamp to the steel palette while retaining the tools and plans.
            using (var finish=new System.Drawing.Imaging.ImageAttributes())
            {
                finish.SetColorMatrix(new System.Drawing.Imaging.ColorMatrix {
                    Matrix00=.27f, Matrix10=.36f, Matrix20=.11f,
                    Matrix01=.20f, Matrix11=.56f, Matrix21=.14f,
                    Matrix02=.21f, Matrix12=.49f, Matrix22=.36f,
                    Matrix41=.012f, Matrix42=.018f
                });
                g.DrawImage(image,box,source.X,source.Y,source.Width,source.Height,GraphicsUnit.Pixel,finish);
            }
        }

        internal const string Booth="neoni-cafe-booth", TeaCounter="neoni-cafe-service-counter";
        private static readonly Rectangle[] BoothViews={
            new Rectangle(44,200,418,238),new Rectangle(674,565,200,442),
            new Rectangle(560,232,420,206),new Rectangle(149,565,200,442)
        };

        internal Bitmap CafeSheet()
        {
            Bitmap art=Picture("booths");
            return art!=null && art.Width==1024 && art.Height==1536 ? art : null;
        }

        // The long axis always runs left to right or top to bottom on screen.
        // Trim meeting ends in that order, even when the seat faces away.
        private bool CafeFitting(Graphics g,string kind,Rectangle box,int turn,int at,int moving)
        {
            if (kind!=Booth && kind!=TeaCounter) return false;
            Bitmap art=CafeSheet();
            if (art==null) return false;
            bool vertical=(turn&1)!=0;
            int step=vertical ? 100 : 1;
            bool first=at!=0 && World.Joined(at,-step,turn,kind,moving);
            bool last=at!=0 && World.Joined(at+step*(kind==Booth ? 1 : 2),step,turn,kind,moving);
            GraphicsState state=g.Save();
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            if (kind==Booth)
            {
                Rectangle source=BoothViews[turn];
                if (vertical)
                {
                    if (first) { source.Y+=45; source.Height-=45; }
                    if (last) source.Height-=43;
                }
                else
                {
                    if (first) { source.X+=27; source.Width-=27; }
                    if (last) source.Width-=27;
                }
                g.DrawImage(art,box,source,GraphicsUnit.Pixel);
            }
            else
            {
                // Only the customer side shows the drawers. Keep a clear slab
                // under player items and a closed timber panel on the other sides.
                Rectangle slab=Rectangle.FromLTRB(first ? 58 : 27,1216,last ? 448 : 480,1342);
                g.TranslateTransform(box.X+box.Width/2f,box.Y+box.Height/2f);
                g.RotateTransform(turn*90);
                g.ScaleTransform((vertical ? box.Height : box.Width)/192f,(vertical ? box.Width : box.Height)/64f);
                int edge=turn==0 ? 20 : 7;
                g.DrawImage(art,new Rectangle(-96,-32,192,64-edge),slab,GraphicsUnit.Pixel);
                Rectangle panel=turn==0 ? Rectangle.FromLTRB(first ? 58 : 32,1341,last ? 448 : 474,1419)
                    : new Rectangle(67,1321,370,20);
                g.DrawImage(art,new Rectangle(-96,32-edge,192,edge),panel,GraphicsUnit.Pixel);
            }
            g.Restore(state);
            return true;
        }

        private static bool StorageFront(string kind)
        {
            return kind=="neoni-low-bookshelf" || kind==DiveWorld.Pantry || kind=="neoni-medical-cabinet" ||
                kind=="neoni-grocery-pantry-shelf" || kind=="neoni-parts-shelf";
        }

        // Project a shallow cap and an upright front from the same footprint.
        // A unit backed by another fitting must not cover the fitting behind it.
        private bool Headroom(int at,int width)
        {
            for (int p=at;p<at+width;p++)
            {
                string behind=World.Kind(p-100);
                if (behind!="" && behind!="wall") return false;
                string edge;
                if (World.S.Hangings.ContainsKey(p-100)) return false;
                if (World.S.Edges.TryGetValue(DiveWorld.Edge(p,p-100),out edge) &&
                    (edge==DiveWorld.Door || edge==DiveWorld.Window)) return false;
            }
            return true;
        }

        private bool UprightStorage(Graphics g,string kind,int at,Rectangle box,int width,int height,int turn)
        {
            if (!StorageFront(kind)) return false;
            bool books=kind=="neoni-low-bookshelf";
            Bitmap image=Picture(kind);
            if (image==null) return false;
            // The cabinet door stays upright along a side wall. Its narrow
            // return, handle and shadow are on the side facing the aisle.
            if (kind==DiveWorld.Pantry && (turn&1)!=0)
            {
                bool east=turn==3;
                int depth=box.Width*4/5;
                int x=east ? box.Left : box.Right-depth;
                Rectangle srcDoor=Trim[kind];
                var state=g.Save();
                g.TranslateTransform(x,box.Top);
                if (!east) { g.TranslateTransform(depth,0); g.ScaleTransform(-1,1); }
                int edge=Math.Max(2,depth/7);
                g.DrawImage(image,new Rectangle(0,0,edge,box.Height),
                    new Rectangle(srcDoor.X,srcDoor.Y,12,srcDoor.Height),GraphicsUnit.Pixel);
                g.DrawImage(image,new Rectangle(edge,0,depth-edge,box.Height),srcDoor,GraphicsUnit.Pixel);
                g.Restore(state);
                return true;
            }
            bool cutaway=World.S.Edges.ContainsKey(2*(at+100*height)) ||
                World.Kind(at+100*height)=="wall";
            int rise=!cutaway && Headroom(at,width) ? 62 : 0;
            int unit=box.Height/height;
            int top=box.Top-rise*unit/Unit;
            int bottom=box.Bottom-(cutaway || World.SolidFace(at-100) ? 0 : unit/12);
            int w=box.Width;
            Rectangle src=books ? Rectangle.FromLTRB(13,29,242,100) : Trim[kind];
            int cap=Math.Max(2,unit/6);
            Box(g,Color.FromArgb(100,27,17,14),box.X+2,bottom-4,w-2,cap);
            // End-on storage has two bays. Show the near ends of both
            // shelves instead of stretching the cap across an entire tile.
            g.DrawImage(image,new Rectangle(box.X,top,w,cap),
                new Rectangle(src.X,src.Y,src.Width,11),GraphicsUnit.Pixel);
            top+=cap;
            if (height>1)
            {
                int middle=(bottom+top)/2;
                Rectangle half=new Rectangle(src.X,src.Y,src.Width/2,src.Height);
                for (int i=0;i<2;i++)
                {
                    half.X=(turn==1)==(i==0) ? src.X : src.Right-half.Width;
                    int y=i==0 ? top : middle, end=i==0 ? middle : bottom;
                    if (books)
                    {
                        int split=(y+end)/2;
                        g.DrawImage(image,new Rectangle(box.X,y,w,split-y),half,GraphicsUnit.Pixel);
                        y=split;
                    }
                    g.DrawImage(image,new Rectangle(box.X,y,w,end-y),half,GraphicsUnit.Pixel);
                }
                return true;
            }
            if (books)
            {
                int rows=rise>0 ? 3 : 2;
                for (int i=0;i<rows;i++)
                {
                    int y=top+(bottom-top)*i/rows, end=top+(bottom-top)*(i+1)/rows;
                    var state=g.Save();
                    g.TranslateTransform(box.X,y);
                    if ((i&1)!=0) { g.TranslateTransform(w,0); g.ScaleTransform(-1,1); }
                    g.DrawImage(image,new Rectangle(0,0,w,end-y),src,GraphicsUnit.Pixel);
                    g.Restore(state);
                }
            }
            else g.DrawImage(image,new Rectangle(box.X,top,w,bottom-top),src,GraphicsUnit.Pixel);
            return true;
        }

        // An edge can meet the far end of a long desk or only one
        // square of a bed. Test the whole side, including old solid walls.
        private bool WallAlong(int p,int step,int length,int outward)
        {
            for (int i=0;i<length;i++,p+=step)
                if (World.S.Edges.ContainsKey(DiveWorld.Edge(p,p+outward)) ||
                    (floor!=1 && floor!=2 && World.Kind(p+outward)=="wall")) return true;
            return false;
        }

        private Rectangle FittingBox(int at,Rectangle box,int width,int height)
        {
            int inset=Math.Max(1,box.Width/(width*8));
            if (WallAlong(at,100,height,-1)) { box.X+=inset; box.Width-=inset; }
            if (WallAlong(at,1,width,-100)) { box.Y+=inset; box.Height-=inset; }
            if (WallAlong(at+width-1,100,height,1)) box.Width-=inset;
            if (WallAlong(at+(height-1)*100,1,width,100)) box.Height-=inset;
            return box;
        }

        // Share the oven's top edge. Keep the base on the floor, and carry
        // the projected slab into placement previews and tabletop anchors.
        private static Rectangle CounterHeight(string kind,Rectangle box,int bottom,int cell,int height)
        {
            if (kind!=DiveWorld.CounterTile && kind!="neoni-straight-counter" &&
                kind!="neoni-sink-counter" && kind!="neoni-corner-counter" &&
                kind!="neoni-starter-stove" && kind!="neoni-washing-machine" &&
                kind!="neoni-bathroom-vanity" && kind!="neoni-clothes-dryer" && kind!=TeaCounter &&
                kind!="neoni-clinic-reception" && kind!="neoni-craft-workbench" &&
                kind!="neoni-repair-workbench" && kind!="work-table") return box;
            // A window takes wall space, not worktop height. Do not scale a
            // slab to the narrower clearance box at the end of a run.
            box.Y=bottom-height*cell-cell*10/Unit;
            box.Height=bottom-box.Y;
            return box;
        }

        private bool UprightFixture(Graphics g,int at,string kind,Rectangle box,int turn)
        {
            if (kind==DiveWorld.Chest) { DrawChest(g,box); return true; }
            if (kind=="fueled-smithy")
            {
                Bitmap forge=Picture("interiors");
                if (forge==null) return false;
                if ((turn&1)==0)
                {
                    if (World.SolidFace(at-100) && Headroom(at,3))
                    {
                        int chimney=box.Height/3;
                        box.Y-=chimney;
                        box.Height+=chimney;
                    }
                    g.DrawImage(forge,box,Rectangle.FromLTRB(14,514,605,743),GraphicsUnit.Pixel);
                }
                else
                {
                    // Stack the tools, firebox and log bay along the actual
                    // three-cell run. The chimney stays above the fire.
                    int[] cuts={0,196,449,619};
                    for (int i=0;i<3;i++)
                    {
                        int bay=turn==1 ? i : 2-i;
                        int y=box.Top+box.Height*i/3;
                        g.DrawImage(forge,new Rectangle(box.X,y,box.Width,box.Top+box.Height*(i+1)/3-y),
                            Rectangle.FromLTRB(cuts[bay],505,cuts[bay+1],750),GraphicsUnit.Pixel);
                    }
                }
                return true;
            }
            bool lamp=kind==DiveWorld.Lamp || kind=="lantern" || kind=="neoni-streetlight";
            if (lamp && World.Covered(at)) kind=DiveWorld.Lamp;
            else if (kind!="neoni-starter-refrigerator" && kind!="neoni-washing-machine" &&
                kind!="neoni-clothes-dryer" && kind!="neoni-starter-stove" &&
                kind!="neoni-3d-printer" && kind!="neoni-soldering-station") return false;
            Bitmap image=Picture(kind);
            if (image==null) return false;
            Rectangle src;
            if (!Trim.TryGetValue(kind,out src)) src=new Rectangle(0,0,image.Width,image.Height);
            var state=g.Save();
            g.TranslateTransform(box.X,box.Bottom);
            if (turn==1 || turn==2) { g.TranslateTransform(box.Width,0); g.ScaleTransform(-1,1); }
            int rise=Headroom(at,1) ? box.Height*(kind=="neoni-starter-refrigerator" ? 42 : 10)/Unit : 0;
            if (kind=="neoni-starter-refrigerator" || kind=="neoni-washing-machine" || kind=="neoni-clothes-dryer")
            {
                int cap=box.Height/4;
                g.DrawImage(image,new Rectangle(0,-box.Height-rise,box.Width,cap),
                    Rectangle.FromLTRB(src.Left,src.Top,src.Right,56),GraphicsUnit.Pixel);
                g.DrawImage(image,new Rectangle(0,cap-box.Height-rise,box.Width,box.Height+rise-cap),
                    Rectangle.FromLTRB(src.Left,56,src.Right,src.Bottom),GraphicsUnit.Pixel);
            }
            else if (kind=="neoni-starter-stove")
            {
                int hob=box.Height*3/7;
                g.DrawImage(image,new Rectangle(0,-box.Height-rise,box.Width,hob),
                    Rectangle.FromLTRB(src.Left,src.Top,src.Right,56),GraphicsUnit.Pixel);
                g.DrawImage(image,new Rectangle(0,hob-box.Height-rise,box.Width,box.Height+rise-hob),
                    Rectangle.FromLTRB(src.Left,56,src.Right,src.Bottom),GraphicsUnit.Pixel);
            }
            else g.DrawImage(image,new Rectangle(0,-box.Height-rise,box.Width,box.Height+rise),src,GraphicsUnit.Pixel);
            g.Restore(state);
            return true;
        }

        internal static bool RoomFitting(string kind)
        {
            return kind=="work-table" || kind=="fueled-smithy" || kind==DiveWorld.Chest || kind=="lantern" ||
                (kind.StartsWith("neoni-") && !kind.StartsWith("neoni-grow-bed-"));
        }

        internal void RoomPiece(Graphics g,int at,string kind,Rectangle box,int turn,int moving=0)
        {
            Size size=World.Foot(kind);
            int width=(turn&1)==0 ? size.Width : size.Height, height=(turn&1)==0 ? size.Height : size.Width;
            int cell=box.Width/width;
            int bottom=box.Bottom;
            box=FittingBox(at,box,width,height);
            box=CounterHeight(kind,box,bottom,cell,height);
            if (KyotoPiece(g,kind,box,turn,at,moving,cell)) return;
            if (KyotoStorage(g,kind,at,box,width,height,turn)) return;
            if (kind==DiveWorld.OfficeChair) { OfficeSeat(g,box,turn); return; }
            if (kind=="neoni-dining-set" && DiningGroup(g,box,turn,false)) return;
            if (kind=="neoni-dining-chair" && DiningChair(g,box,(turn+2)&3,false)) return;
            int right=at+width-1;
            if (kind==Booth && floor==8)
            {
                // The café perimeter wall projects into the first usable square.
                int gap=box.Width/(width*5);
                if (DiveWorld.Perimeter(at-1)) { box.X+=gap; box.Width-=gap; }
                if (DiveWorld.Perimeter(right+1)) box.Width-=gap;
            }
            // The side sheets include transparent margins on both sides.
            // Anchor the stand at the rear edge instead of floating mid-tile.
            if (kind=="neoni-television-west" || kind=="neoni-television-east")
            {
                bool west=kind=="neoni-television-west";
                int depth=box.Width*2/3;
                if (west) box.X+=box.Width-depth;
                box.Width=depth;
                DrawPiece(g,kind,box);
                return;
            }
            if (kind=="neoni-bedside-table" && World.SolidFace(at-100) && !World.S.Hangings.ContainsKey(at-100))
            {
                int back=box.Height/12;
                box.Y-=back;
                box.Height+=back;
            }
            if (kind=="neoni-public-bench" && turn==2) turn=0;
            if (CafeFitting(g,kind,box,turn,at,moving)) return;
            if (UprightStorage(g,kind,at,box,width,height,turn) || UprightFixture(g,at,kind,box,turn)) return;
            GraphicsState state=g.Save();
            g.TranslateTransform(box.X+box.Width/2f,box.Y+box.Height/2f);
            g.ScaleTransform(box.Width/(float)(width*Unit),box.Height/(float)(height*Unit));
            g.RotateTransform(turn*90);
            g.TranslateTransform(-size.Width*Unit/2,-size.Height*Unit/2);
            Section(g,kind,turn,at,size,moving);
            g.Restore(state);
        }

        // Use the furnishing's silhouette so open space between chairs and
        // the inside of an L stay clear. A small mask softens the outline.
        private void FurnitureShadow(Graphics g,int at,string kind,int x,int y,int w,int h)
        {
            using (var mask=new Bitmap(w/4,h/4,System.Drawing.Imaging.PixelFormat.Format32bppPArgb))
            using (var shade=new System.Drawing.Imaging.ImageAttributes())
            {
                using (Graphics layer=Graphics.FromImage(mask))
                {
                    layer.PixelOffsetMode=PixelOffsetMode.Half;
                    layer.InterpolationMode=InterpolationMode.Bilinear;
                    layer.ScaleTransform(.25f,.25f);
                    RoomPiece(layer,at,kind,new Rectangle(0,0,w,h),World.Turn(at));
                }
                shade.SetColorMatrix(new System.Drawing.Imaging.ColorMatrix {
                    Matrix00=.14f,Matrix11=.10f,Matrix22=.09f,Matrix33=.40f
                });
                g.DrawImage(mask,new Rectangle(x,y+6,w,h),0,0,mask.Width,mask.Height,GraphicsUnit.Pixel,shade);
            }
        }

        // Light and shadows follow the actual furnishings, including when moved to a new room.
        private void ApartmentFloor(Graphics g, Rectangle bounds)
        {
            foreach (var tile in World.S.Floors)
            {
                if (DiveWorld.Z(tile.Key)!=floor) continue;
                int x = (DiveWorld.X(tile.Key)-bounds.X)*Unit, y = (DiveWorld.Y(tile.Key)-bounds.Y)*Unit;
                Color tone;
                switch (tile.Value)
                {
                    case "floor-sterile-tile": tone = Color.FromArgb(158,35,93,109); break;
                    case "floor-steel-tile": tone = Color.FromArgb(145,47,64,76); break;
                    case "floor-wood-floor": tone = Color.FromArgb(116,60,35,32); break;
                    case "floor-slate-tile": tone = Color.FromArgb(144,14,28,36); break;
                    default: continue;
                }
                Box(g,tone,x,y,Unit,Unit);
            }
            foreach (var item in World.S.Pieces)
            {
                if (DiveWorld.Z(item.Key)!=floor) continue;
                string kind = item.Value;
                if (!kind.StartsWith("neoni-")) continue;
                Size size = World.Foot(kind,World.Turn(item.Key));
                int x=(DiveWorld.X(item.Key)-bounds.X)*Unit, y=(DiveWorld.Y(item.Key)-bounds.Y)*Unit;
                int w=size.Width*Unit, h=size.Height*Unit;
                if (!g.IsVisible(x-152,y-152,w+304,h+304)) continue;
                if (kind=="neoni-coffee-table" || kind=="neoni-queen-bed")
                {
                    bool bed = kind=="neoni-queen-bed";
                    int left=x-(bed ? 29 : 36), top=y-(bed ? 14 : 42);
                    int wide=w+(bed ? 35 : 72), high=h+(bed ? 28 : 84);
                    GraphicsState rug=g.Save();
                    g.SetClip(new Rectangle(left,top,wide,high),CombineMode.Intersect);
                    for (int dy=-1;dy<=size.Height;dy++)
                        for (int dx=-1;dx<=size.Width;dx++)
                            if (!World.S.Floors.ContainsKey(item.Key+dy*100+dx))
                                g.ExcludeClip(new Rectangle(x+dx*Unit,y+dy*Unit,Unit,Unit));
                    if (!KyotoRug(g,new Rectangle(left,top,wide,high),bed ? 2 : 0))
                    {
                        Box(g,bed ? Color.FromArgb(90,56,40) : Color.FromArgb(49,42,48),left,top,wide,high);
                        using (HatchBrush weave = new HatchBrush(HatchStyle.Weave,Color.FromArgb(42,Color.Wheat),Color.Transparent))
                            g.FillRectangle(weave,left,top,wide,high);
                        using (Pen trim=new Pen(Color.FromArgb(153,Color.BurlyWood),2))
                            foreach (int inset in new[] {4,9}) g.DrawRectangle(trim,left+inset,top+inset,wide-inset*2,high-inset*2);
                    }
                    g.Restore(rug);
                }
                if (World.S.Floors.ContainsKey(item.Key) && !kind.StartsWith("neoni-grow-bed-")) FurnitureShadow(g,item.Key,kind,x,y,w,h);
                bool blue=kind.StartsWith("neoni-television-") || kind.StartsWith("neoni-workstation-") ||
                    kind=="neoni-bathtub" || kind=="neoni-starter-refrigerator";
                if (blue || kind=="neoni-bedside-table" || kind=="neoni-fire-pit" || kind=="neoni-dining-set" ||
                    kind=="neoni-starter-stove")
                    Shine(g,x+w/2,y+h/2,blue ? Color.FromArgb(106,27,189,202) : Color.FromArgb(170,255,155,52),blue ? 116 : 152);
            }
        }

        private const int WallRise=54, RearLift=60;

        // Only the outside back wall can project above its row. A partition
        // shares that space with the furniture and occupants of the next room.
        private int RearWallLift(int p)
        {
            if (floor>=7) return DiveWorld.Y(p)==DiveWorld.Bounds(floor).Top+1 ? RearLift : 0;
            if (floor==0 && World.Covered(p) && !World.Covered(p-100) && World.Kind(p-100)=="") return RearLift;
            return 0;
        }

        // Both the solid timber rooms and the modular partitions use the
        // same vertical grain, cap, recessed panels and skirting.
        private void Panelling(Graphics g,int x,int y,bool timber,int lift,bool window=false)
        {
            if (KyotoPanel(g,x,y,lift,window)) return;
            var state=g.Save();
            g.TranslateTransform(x,y-lift);
            int height=Unit+lift;
            Bitmap boards=Picture("wood-planks");
            Box(g,Color.FromArgb(95,65,46),0,0,Unit,height);
            if (boards!=null)
            {
                var grain=g.Save();
                g.TranslateTransform(Unit,0);
                g.RotateTransform(90);
                g.DrawImage(boards,new Rectangle(0,0,height,Unit),new Rectangle(4,4,182,182),GraphicsUnit.Pixel);
                g.Restore(grain);
            }
            var face=new Rectangle(0,0,Unit,height);
            using (var shade=new LinearGradientBrush(face,Color.FromArgb(175,29,19,21),
                timber ? Color.FromArgb(70,112,52,21) : Color.FromArgb(142,25,32,39),90f))
                g.FillRectangle(shade,face);
            Box(g,Color.FromArgb(95,17,12,11),0,10,3,46+lift);
            Box(g,Color.FromArgb(99,232,174,99),3,10,1,46+lift);
            Bitmap trim=Picture(timber ? "wall-EW" : "apartment-outer-EW");
            if (trim!=null)
            {
                g.DrawImage(trim,new Rectangle(0,0,Unit,13),new Rectangle(0,48,128,32),GraphicsUnit.Pixel);
                if (lift>0) g.DrawImage(trim,new Rectangle(0,height-39,Unit,6),new Rectangle(0,57,128,23),GraphicsUnit.Pixel);
                g.DrawImage(trim,new Rectangle(0,height-10,Unit,10),new Rectangle(0,57,128,23),GraphicsUnit.Pixel);
            }
            g.Restore(state);
        }

        // Occupied bounds in the filtered 384 x 256 atlas, in WallDecor order.
        // Leave the upper and lower wall trim visible. Fit without stretching.
        private static readonly Rectangle[] WallCutouts={
            Rectangle.FromLTRB(23,13,105,113), Rectangle.FromLTRB(135,36,249,106),
            Rectangle.FromLTRB(264,26,375,111), Rectangle.FromLTRB(14,147,114,238),
            Rectangle.FromLTRB(133,153,250,229), Rectangle.FromLTRB(264,150,375,240)
        };

        private static readonly Rectangle[,] KyotoDetails={
            { Cut(47,15,268,305),Cut(343,25,599,299),Cut(641,59,926,274),Cut(949,62,1242,270) },
            { Cut(24,325,289,618),Cut(337,377,604,571),Cut(645,376,922,590),Cut(987,323,1211,640) },
            { Cut(24,652,289,921),Cut(395,643,544,930),Cut(646,646,920,929),Cut(963,643,1233,912) },
            { Cut(23,955,291,1241),Cut(327,971,614,1222),Cut(638,964,929,1235),Cut(990,1010,1206,1225) },
        };

        private bool Detail(Graphics g,int id,Rectangle box)
        {
            Bitmap sheet=Picture("kyoto-hang");
            if (sheet==null || sheet.Width!=1254 || sheet.Height!=1254) return false;
            Rectangle src=KyotoDetails[id/4,id%4];
            int h=Math.Min(box.Height,box.Width*src.Height/src.Width);
            int w=h*src.Width/src.Height;
            g.DrawImage(sheet,new Rectangle(box.X+(box.Width-w)/2,box.Y+(box.Height-h)/2,w,h),src,GraphicsUnit.Pixel);
            return true;
        }

        internal void DrawHanging(Graphics g,string kind,Rectangle box)
        {
            int index=Array.IndexOf(DiveWorld.WallDecor,kind);
            int id=index>=0 ? index : kind==DiveWorld.WallShelf ? 6 : kind==DiveWorld.WallPlant ? 7 : 8;
            if (Detail(g,id,Rectangle.Inflate(box,-box.Width/12,-box.Height/7))) return;
            if (index>=0)
            {
                Bitmap sheet=Picture("wall-decor");
                if (sheet==null) return;
                Rectangle crop=WallCutouts[index];
                float scale=Math.Min(box.Width*.86f/crop.Width,box.Height*.64f/crop.Height);
                int w=(int)Math.Round(crop.Width*scale), h=(int)Math.Round(crop.Height*scale);
                var target=new Rectangle(box.X+(box.Width-w)/2,box.Y+(box.Height-h)/2+box.Height/40,w,h);
                g.DrawImage(sheet,target,crop,GraphicsUnit.Pixel);
                return;
            }
            var state=g.Save();
            g.TranslateTransform(box.X,box.Y);
            g.ScaleTransform(box.Width/(float)Unit,box.Height/(float)Unit);
            bool books=kind==DiveWorld.WallShelf;
            Rectangle frame=books ? new Rectangle(6,23,52,22) : new Rectangle(15,14,34,37);
            if (kind!=DiveWorld.WallPlant)
                Box(g,Color.FromArgb(106,14,10,10),frame.X+1,frame.Y+3,frame.Width,frame.Height);
            if (books)
            {
                Bitmap shelf=Picture("neoni-low-bookshelf");
                if (shelf!=null) g.DrawImage(shelf,frame,new Rectangle(13,29,229,71),GraphicsUnit.Pixel);
            }
            else DrawPiece(g,kind==DiveWorld.WallPlant ? "neoni-trailing-houseplant" : DiveWorld.Pantry,frame);
            g.Restore(state);
        }

        internal int HangingLift(int p,int cell)
        {
            if (World.SolidFace(p))
                return (floor==1 || floor==2) && !World.S.Floors.ContainsKey(p-100) ? RearLift*2/3*cell/Unit : 0;
            return RearWallLift(p+100)*2/3*cell/Unit;
        }

        private void WallDecor(Graphics g,int p,int x,int y)
        {
            string item;
            if (World.S.Hangings.TryGetValue(p,out item)) DrawHanging(g,item,new Rectangle(x,y,Unit,Unit));
        }

        private void SolidWall(Graphics g,int p,int x,int y)
        {
            if (World.SolidFace(p))
            {
                int lift=(floor==1 || floor==2) && !World.S.Floors.ContainsKey(p-100) ? RearLift : 0;
                Panelling(g,x,y,true,lift);
                WallDecor(g,p,x,y-HangingLift(p,Unit));
                return;
            }
            if (floor==1 || floor==2)
            {
                // A perimeter wall owns a solid tile outside the usable room.
                // Its visible timber meets the floor on the INSIDE edge.
                bool west=!World.S.Floors.ContainsKey(p-1), east=!World.S.Floors.ContainsKey(p+1);
                bool front=!World.S.Floors.ContainsKey(p+100);
                if ((west!=east || front) && World.S.Floors.ContainsKey(p))
                {
                    Box(g,Neon.Deep,x,y,Unit,Unit);
                    int centre=west ? x+Unit-8 : x+8;
                    var state=g.Save();
                    g.SetClip(new Rectangle(x,y,Unit,Unit),CombineMode.Intersect);
                    if (west!=east)
                    {
                        DrawPiece(g,"wall-NS",new Rectangle(centre-Unit/2,y,Unit,Unit));
                        if (World.Kind(p-100)!="wall" || front)
                        {
                            Box(g,Color.FromArgb(56,32,23),centre-8,y,16,15);
                            Box(g,Color.FromArgb(151,86,45),centre-6,y+2,12,10);
                            Box(g,Color.FromArgb(206,139,71),centre-6,y+2,12,3);
                        }
                        if (front) Box(g,Neon.Deep,x,y+16,Unit,Unit-16);
                    }
                    else if (front) DrawPiece(g,"wall-EW",new Rectangle(x,y-Unit/2+8,Unit,Unit));
                    g.Restore(state);
                    return;
                }
            }
            DrawPiece(g,Wall(p),new Rectangle(x,y,Unit,Unit));
        }

        // Bake only the raised part. The foot of each wall stays visible in the
        // floor cache, including when Build mode lowers the walls for placement.
        private Bitmap wallFaces;
        // The fixed rear wall is behind the furnishings, never a foreground
        // overlay. Keep the entrance sill and mask the unused outer floor.
        private void RoomShell(Graphics g,Rectangle bounds)
        {
            int w=bounds.Width*Unit,h=bounds.Height*Unit;
            Box(g,Neon.Deep,0,0,w,2*Unit);
            Box(g,Neon.Deep,0,Unit,Unit,h-Unit);
            Box(g,Neon.Deep,w-Unit,Unit,Unit,h-Unit);
            Box(g,Neon.Deep,Unit,h-Unit,w-2*Unit,Unit);
            if (wallFaces==null) return;
            using (var back=new Region(new Rectangle(0,0,w,2*Unit+10)))
                BackWall(g,back);
        }

        private void BackWall(Graphics g,Region back)
        {
            using (Region dirty=g.Clip) back.Intersect(dirty);
            if (back.IsEmpty(g)) return;
            var state=g.Save();
            g.Clip=back;
            g.DrawImageUnscaled(wallFaces,0,0);
            g.Restore(state);
            using (Graphics faces=Graphics.FromImage(wallFaces))
            {
                faces.CompositingMode=CompositingMode.SourceCopy;
                faces.FillRegion(Brushes.Transparent,back);
            }
        }

        // A raised fence or wall north of a tall garden object is behind
        // its roof or crown. Keep side and nearer walls in the actor layer.
        private void GardenWalls(Graphics g,Rectangle bounds)
        {
            ApartmentWalls(g,bounds);
            if (wallFaces==null) return;
            using (var back=new Region())
            {
                back.MakeEmpty();
                foreach (var edge in World.S.Edges)
                {
                    if (edge.Value==DiveWorld.DeckRail || (edge.Key&1)!=0 || DiveWorld.Z(edge.Key/2)!=0) continue;
                    int p=edge.Key/2;
                    string kind=World.Kind(p);
                    bool crown=false;
                    for (int dy=0;dy<=200 && !crown;dy+=100)
                        for (int dx=-1;dx<=1;dx++)
                            if (World.Kind(p+dy+dx)==DiveWorld.TreeWall) { crown=true; break; }
                    int lift=RearWallLift(p);
                    if (lift==0 && !crown && !DiveWorld.TallFitting(kind) && kind!="neoni-starter-stove" &&
                        kind!="neoni-clothes-dryer" && kind!="neoni-washing-machine" &&
                        kind!="lantern" && kind!="neoni-porch-planter" && kind!="neoni-henhouse-closed") continue;
                    int x=(DiveWorld.X(p)-bounds.X)*Unit,y=(DiveWorld.Y(p)-bounds.Y)*Unit;
                    var strip=new Rectangle(x,y-Unit-lift,Unit,Unit+10+lift);
                    back.Union(strip);
                }
                BackWall(g,back);
            }
        }

        private void RaiseWalls(Rectangle bounds,Region dirty)
        {
            if (!BuildFloor) return;
            const int rise=WallRise;
            long lap=Mark();
            if (wallFaces==null)
            {
                foreach (var edge in World.S.Edges)
                    if (DiveWorld.Z(edge.Key/2)==floor)
                    {
                        wallFaces=new Bitmap(ground.Width,ground.Height,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                        break;
                    }
            }
            if (wallFaces==null) return;
            using (Graphics g=Graphics.FromImage(wallFaces))
            {
                g.Clip=dirty;
                g.CompositingMode=CompositingMode.SourceCopy;
                g.FillRegion(Brushes.Transparent,dirty);
                g.CompositingMode=CompositingMode.SourceOver;
                g.PixelOffsetMode=PixelOffsetMode.Half;
                g.InterpolationMode=InterpolationMode.Bilinear;
                foreach (var edge in World.S.Edges)
                {
                    int p=edge.Key/2;
                    if (DiveWorld.Z(p)!=floor || edge.Value==DiveWorld.Door || edge.Value==DiveWorld.DeckRail) continue;
                    bool vertical=(edge.Key&1)!=0;
                    int x=(DiveWorld.X(p)-bounds.X)*Unit, y=(DiveWorld.Y(p)-bounds.Y)*Unit;
                    if (vertical)
                    {
                        Box(g,Color.FromArgb(61,45,37),x-8,y-rise,16,Unit+rise);
                        Box(g,Color.FromArgb(192,126,72),x-7,y-rise,2,Unit+rise);
                        Box(g,Color.FromArgb(32,26,30),x+5,y-rise,3,Unit+rise);
                        continue;
                    }
                    int lift=RearWallLift(p);
                    Panelling(g,x,y-Unit,false,lift,edge.Value==DiveWorld.Window);
                    WallDecor(g,p-100,x,y-Unit-HangingLift(p-100,Unit));
                }
                // Vertical posts tie the projecting cap back to its footprint.
                HashSet<int> posts=new HashSet<int>();
                foreach (var edge in World.S.Edges)
                {
                    int p=edge.Key/2;
                    if (DiveWorld.Z(p)!=floor || edge.Value==DiveWorld.DeckRail) continue;
                    posts.Add(p);
                    posts.Add(p+((edge.Key&1)==0 ? 1 : 100));
                }
                foreach (int p in posts)
                {
                    int x=(DiveWorld.X(p)-bounds.X)*Unit, y=(DiveWorld.Y(p)-bounds.Y)*Unit;
                    bool side=WallPost(2*p+1) || WallPost(2*(p-100)+1);
                    if (!side) continue;
                    int post=rise+CapLift(p);
                    Box(g,Color.FromArgb(53,34,26),x-8,y-post,16,post+6);
                    Box(g,Color.FromArgb(135,84,47),x-6,y-post,4,post+4);
                    Box(g,Color.FromArgb(230,152,69),x-6,y-3,11,2);
                }
                g.TranslateTransform(0,-rise);
                ApartmentWalls(g,bounds,true);
                g.ResetTransform();
                // A door cuts the full projected surface, including the end of a
                // neighbouring north/south run. Keep both jambs on one plane.
                foreach (var edge in World.S.Edges)
                {
                    int p=edge.Key/2;
                    if (DiveWorld.Z(p)!=floor || edge.Value!=DiveWorld.Door) continue;
                    int x=(DiveWorld.X(p)-bounds.X)*Unit, y=(DiveWorld.Y(p)-bounds.Y)*Unit;
                    bool side=(edge.Key&1)!=0;
                    g.CompositingMode=CompositingMode.SourceCopy;
                    g.FillRectangle(Brushes.Transparent,side ? new Rectangle(x-13,y+7,26,Unit-14) :
                        FrontRail(p) ? new Rectangle(x,y-Unit,Unit,Unit+10) :
                        new Rectangle(x+7,y-rise-10,Unit-14,rise+20));
                    g.CompositingMode=CompositingMode.SourceOver;
                    if (!side && !FrontRail(p)) DoorFrame(g,x,y,rise);
                }
                // Leave the contents of low shelves and the seats in front of
                // the south wall visible above the rail.
                g.CompositingMode=CompositingMode.SourceCopy;
                foreach (var edge in World.S.Edges)
                {
                    int p=edge.Key/2;
                    if (DiveWorld.Z(p)!=floor || (edge.Key&1)!=0 || edge.Value==DiveWorld.Door || edge.Value==DiveWorld.DeckRail) continue;
                    string behind=World.Kind(p-100);
                    bool cutaway=FrontRail(p);
                    if ((!cutaway || World.S.Hangings.ContainsKey(p-100)) &&
                        (behind=="" || behind=="wall" || behind=="exit" || behind=="open-oak-door")) continue;
                    int x=(DiveWorld.X(p)-bounds.X)*Unit, y=(DiveWorld.Y(p)-bounds.Y)*Unit;
                    g.FillRectangle(Brushes.Transparent,x,y-rise-10,Unit,rise+3);
                }
                g.CompositingMode=CompositingMode.SourceOver;
            }
            Took(StageWalls,lap);
        }

        private bool WallPost(int edge)
        {
            string kind;
            return World.S.Edges.TryGetValue(edge,out kind) && kind!=DiveWorld.DeckRail;
        }

        private bool FrontRail(int p)
        {
            if (floor>=7) return DiveWorld.Perimeter(p) && DiveWorld.Y(p)==DiveWorld.Bounds(floor).Bottom-1;
            if (floor!=0 || !World.S.Floors.ContainsKey(p-100)) return false;
            return !World.S.Floors.ContainsKey(p) || !World.Covered(p) && World.Covered(p-100);
        }

        private void DoorFrame(Graphics g,int x,int y,int rise)
        {
            Bitmap door=Picture(DiveWorld.Door);
            if (door==null) return;
            int height=rise+16;
            g.DrawImage(door,new Rectangle(x-3,y-rise-8,12,height),new Rectangle(35,61,14,50),GraphicsUnit.Pixel);
            g.DrawImage(door,new Rectangle(x+Unit-9,y-rise-8,12,height),new Rectangle(79,61,14,50),GraphicsUnit.Pixel);
        }

        // Clip only the foreground in front of each moving actor. The lower rail
        // and floor remain visible, so the opening can't be mistaken for a door.
        private void ShowWalls(Graphics g,Rectangle bounds,Rectangle visible,int cell,bool compact)
        {
            GraphicsState state=g.Save();
            if ((!compact || Opened) && floor==World.Level)
                Reveal(g,World.Seated==0 ? World.S.Player : World.Seated,World.Previous,cell);
            if (floor==DiveWorld.Z(World.S.Her)) Reveal(g,World.S.Her,World.PreviousHer,cell);
            DrawLayer(g,wallFaces,bounds,visible,cell,compact);
            g.Restore(state);
        }

        private void Reveal(Graphics g,int at,int previous,int cell)
        {
            Point shift=at==World.S.Her ? HerShift(cell) : Shift(at,previous,cell);
            int cx=DiveWorld.X(at)*cell+cell/2+shift.X, foot=(DiveWorld.Y(at)+1)*cell+shift.Y;
            using (GraphicsPath cut=new GraphicsPath())
            {
                cut.AddEllipse(cx-cell,foot-cell*4/5,cell*2,cell);
                g.SetClip(cut,CombineMode.Exclude);
            }
        }

        // MapMaker's masks are centred on grid intersections. Two neighbouring half
        // runs meet at the middle of an edge. Leave the gap under each open door clear.
        private int CapLift(int p)
        {
            return Math.Max(WallPost(2*p) ? RearWallLift(p) : 0,WallPost(2*(p-1)) ? RearWallLift(p-1) : 0);
        }

        private void ApartmentWalls(Graphics g, Rectangle bounds,bool cap=false)
        {
            HashSet<int> corners = new HashSet<int>();
            GraphicsState state=g.Save();
            foreach (var edge in World.S.Edges)
            {
                int p=edge.Key/2;
                if (DiveWorld.Z(p)!=floor || edge.Value==DiveWorld.DeckRail) continue;
                bool vertical=(edge.Key&1)!=0;
                corners.Add(p);
                corners.Add(p+(vertical ? 100 : 1));
                int x=(DiveWorld.X(p)-bounds.Left)*Unit, y=(DiveWorld.Y(p)-bounds.Top)*Unit;
                if (edge.Value==DiveWorld.Door)
                    g.ExcludeClip(vertical ? new Rectangle(x-13,y+7,26,50) : new Rectangle(x+7,y-13,50,26));
                else Box(g,Color.FromArgb(90,13,15,19),x-8,y-4,vertical ? 20 : Unit+16,vertical ? Unit+16 : 20);
            }
            foreach (int p in corners)
            {
                string mask="", family="apartment";
                int[] keys = {2*(p-100)+1,2*p,2*p+1,2*(p-1)};
                for (int i=0;i<4;i++)
                {
                    string kind;
                    if (!World.S.Edges.TryGetValue(keys[i],out kind) || kind==DiveWorld.DeckRail) continue;
                    mask+="NESW"[i];
                    if (kind=="apartment-outer") family=kind;
                }
                int x=(DiveWorld.X(p)-bounds.Left)*Unit, y=(DiveWorld.Y(p)-bounds.Top)*Unit;
                if (cap) y-=CapLift(p);
                DrawPiece(g,family+"-"+mask,new Rectangle(x-32,y-32,Unit,Unit));
            }
            g.Restore(state);
            foreach (var edge in World.S.Edges)
            {
                int p=edge.Key/2;
                if (DiveWorld.Z(p)!=floor || (edge.Value!=DiveWorld.Door && edge.Value!=DiveWorld.Window)) continue;
                bool vertical=(edge.Key&1)!=0;
                int x=(DiveWorld.X(p)-bounds.Left)*Unit, y=(DiveWorld.Y(p)-bounds.Top)*Unit;
                if (cap && (vertical || edge.Value==DiveWorld.Door)) continue;
                if (cap && edge.Value==DiveWorld.Window && floorParts.ContainsKey(-112)) continue;
                state=g.Save();
                g.TranslateTransform(x+(vertical ? 0 : 32),y+(vertical ? 32 : 0));
                if (vertical) g.RotateTransform(90);
                if (edge.Value==DiveWorld.Door) DoorFrame(g,-32,0,0);
                else DrawPiece(g,edge.Value,new Rectangle(-32,cap ? -18-RearWallLift(p)/2 : -32,Unit,Unit));
                g.Restore(state);
            }
        }
    }
}
