using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace CapriDesktop
{
    internal sealed partial class DiveSession
    {
        // The map uses Fronts. These south-facing buildings are for walking.
        private static readonly Rectangle[] Exteriors={
            new Rectangle(16,80,488,406),new Rectangle(536,25,464,461),new Rectangle(1023,3,505,483),
            new Rectangle(1,558,502,435),new Rectangle(506,576,479,418),new Rectangle(995,531,541,468)
        };

        // Small props use the original design unit. A walking actor including
        // ears is nearly 1.5 cells high. Give the opening that much clearance.
        private const int DoorHeight=Unit*7/8;
        private const int Opening=Unit*3/2;
        private const string Trades="kyoto-trades", Homes="kyoto-homes";
        private static readonly int[] TradeBeams={301,294,291,802,804,800};
        private static readonly int[] HouseBeams={300,295,298,789,788,795};

        // Same opening, steps and centre line in the preview, terrain and
        // foreground. Different lots absorb the remaining depth in the roof.
        private bool KyotoFront(Graphics g,int index,int at,Rectangle face)
        {
            int room=index==6 ? World.CottageRoom(at) : -1;
            if (ShopFacade(g,index,room,face)) return true;
            bool trade=index<3 || room>=DiveWorld.TownHall;
            int id=index<3 ? index+3 : index<6 ? index-3 :
                trade ? room-DiveWorld.TownHall : 3+(room-12)%3;
            if ((uint)id>=6) return false;
            Bitmap sheet=SnowSheet(trade ? Trades : Homes);
            if (sheet==null || sheet.Width!=1536 || sheet.Height!=1024) return false;
            int sill=trade ? (id<3 ? 424 : 937) : (id<3 ? 437 : 943);
            int beam=(trade ? TradeBeams : HouseBeams)[id];
            DoorScale(g,sheet,CottagePanel(id),beam,sill,index==5 ? 42 : 32,face);
            return true;
        }
        private static readonly Rectangle[] Rooftops={
            Rectangle.FromLTRB(15,12,504,536), Rectangle.FromLTRB(519,0,1008,536),
            Rectangle.FromLTRB(1016,12,1521,536), Rectangle.FromLTRB(5,544,499,1018),
            Rectangle.FromLTRB(506,544,992,1018), Rectangle.FromLTRB(1000,538,1534,1018)
        };
        private static readonly int[] Lintels={397,414,400,864,868,865};
        private static readonly int[] Sills={485,486,485,952,953,944};

        // Restoration changes the finish, not the lintel, doorstep or lot.
        // Use the same sheet behind a traveller and in the moving preview.
        private Bitmap StreetRoof(int index)
        {
            if (index>=0 && index<DiveWorld.Buildings.Length && World.Open(index))
            {
                Bitmap shops=SnowSheet("shopfronts");
                if (shops!=null && shops.Width==1536 && shops.Height==1024) return shops;
            }
            return SnowSheet("rooftops");
        }

        // Four buildable rooms, the mill keeper and a spare facade.
        private static readonly int[] CottageEaves={334,336,319,832,827,828};
        private static readonly int[] CottageLintels={354,354,354,857,857,857};
        private static readonly int[] CottageSills={449,449,449,958,959,959};
        private static Rectangle CottagePanel(int i)
        {
            return new Rectangle(i%3*512,i/3*512,512,512);
        }

        private bool CottageFront(Graphics g,int at,Rectangle face)
        {
            Bitmap sheet=SnowSheet("cottages");
            if (sheet==null || sheet.Width!=1536 || sheet.Height!=1024) return false;
            int i=World.CottageRoom(at)-12;
            if (i>=DiveWorld.TownHall-12) i-=DiveWorld.TownHall-12;
            if (i<0 || i>4) i=5;
            DoorScale(g,sheet,CottagePanel(i),CottageLintels[i],CottageSills[i],32,face);
            return true;
        }
        private static readonly Rectangle[] Waterworks={
            Rectangle.FromLTRB(611,36,1184,605), Rectangle.FromLTRB(42,639,641,1225),
            Rectangle.FromLTRB(90,88,538,603), Rectangle.FromLTRB(657,640,1200,1221)
        };

        // Keep the posts vertical. Fit the roof to the lot depth and give
        // the landing its own strip so the step stays under the doorway.
        private static void DoorScale(Graphics g,Bitmap art,int index,Rectangle face)
        {
            DoorScale(g,art,Rooftops[index],Lintels[index],Sills[index],index==5 ? 42 : 32,face);
        }

        private static void DoorScale(Graphics g,Bitmap art,Rectangle src,int a,int b,int step,Rectangle face)
        {
            int sill=face.Bottom-step;
            int lintel=sill-Opening;
            g.DrawImage(art,new Rectangle(face.X,face.Y,face.Width,lintel-face.Y),
                new Rectangle(src.X,src.Y,src.Width,a-src.Y),GraphicsUnit.Pixel);
            g.DrawImage(art,new Rectangle(face.X,lintel,face.Width,Opening),
                new Rectangle(src.X,a,src.Width,b-a),GraphicsUnit.Pixel);
            g.DrawImage(art,new Rectangle(face.X,sill,face.Width,face.Bottom-sill),
                new Rectangle(src.X,b,src.Width,src.Bottom-b),GraphicsUnit.Pixel);
        }

        // Hang a small enamel trade sign from the left eave. Keep the
        // doorstep and all moving actors clear of the bracket.
        private void ShopSign(Graphics g,int index,Rectangle face)
        {
            Bitmap sheet=Picture("trades");
            if (sheet==null) return;
            int x=face.Left+5,y=face.Bottom-Opening-(index==5 ? 43 : 33);
            int w=40,h=55;
            Box(g,Color.FromArgb(66,38,22),x-4,y-3,50,5);
            Box(g,Color.FromArgb(171,111,63),x-4,y-3,50,1);
            Box(g,Color.FromArgb(139,29,18,12),x+6,y+12,w-6,h-10);
            var src=new Rectangle(116+468*(index%3),2+515*(index/3),367,491);
            var state=g.Save();
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            g.DrawImage(sheet,new Rectangle(x,y,w,h),src,GraphicsUnit.Pixel);
            g.Restore(state);
        }

        private static readonly Rectangle[] VergeArt={
            new Rectangle(80,6,204,335),new Rectangle(503,6,187,338),new Rectangle(778,18,371,324),new Rectangle(1249,20,198,323),
            new Rectangle(0,376,409,265),new Rectangle(426,432,310,194),new Rectangle(768,455,381,162),new Rectangle(1165,421,357,193),
            new Rectangle(6,743,365,239),new Rectangle(397,711,360,275),new Rectangle(779,716,365,272),new Rectangle(1161,673,372,336)
        };

        private static readonly Rectangle[] ValleyArt={
            new Rectangle(13,2,434,389),new Rectangle(458,0,446,394),new Rectangle(922,18,325,389),
            new Rectangle(11,421,396,325),new Rectangle(418,449,342,295),new Rectangle(772,459,477,283),
            new Rectangle(8,754,388,497),new Rectangle(401,763,394,487),new Rectangle(796,748,458,504)
        };

        private static readonly Rectangle[] GardenPlants={
            Rectangle.FromLTRB(21,16,397,400), Rectangle.FromLTRB(421,49,831,397), Rectangle.FromLTRB(843,7,1234,410),
            Rectangle.FromLTRB(3,420,410,806), Rectangle.FromLTRB(411,418,844,806), Rectangle.FromLTRB(845,413,1252,812),
            Rectangle.FromLTRB(3,813,405,1234), Rectangle.FromLTRB(410,813,833,1233), Rectangle.FromLTRB(838,814,1246,1236),
            Rectangle.FromLTRB(105,1010,284,1136), Rectangle.FromLTRB(451,911,705,1151), Rectangle.FromLTRB(829,875,1229,1160)
        };

        internal void PlantSprite(Graphics g,int plant,int stage,int cx,int bottom,int size,int seed)
        {
            Bitmap sheet=Picture(stage==3 ? "vegetables" : "garden");
            if (sheet==null) { Harvest(g,stage==3 ? plant : 9+stage,cx,bottom,size); return; }
            Rectangle src=GardenPlants[stage==3 ? plant : 9+stage];
            int span=size*(stage==0 ? 39 : stage==1 ? 56 : stage==2 ? 76 : 100)/100;
            span-=seed%4;
            int w=span*src.Width/Math.Max(src.Width,src.Height);
            int h=span*src.Height/Math.Max(src.Width,src.Height);
            GraphicsState save=g.Save();
            g.TranslateTransform(cx+seed%3-1,bottom);
            if ((seed&4)!=0) g.ScaleTransform(-1,1);
            g.DrawImage(sheet,new Rectangle(-w/2,-h,w,h),src,GraphicsUnit.Pixel);
            g.Restore(save);
        }

        private bool MirrorLantern(int at,int turn)
        {
            return turn>=2 || (floor==3 && at!=0 && (World.Kind(at+1)=="picket" || World.Kind(at+2)=="picket"));
        }

        // The shade centre is measured from the centre of the post's foot.
        // Both the cache and the real-time light use this projection.
        private Rectangle PaperShade()
        {
            return floor==3 ? new Rectangle(-36,-82,24,30) : new Rectangle(-21,-45,14,16);
        }

        private bool VergeSprite(Graphics g,int index,Rectangle box)
        {
            Bitmap art=Picture("verge");
            if (art==null) return false;
            g.DrawImage(art,box,VergeArt[index],GraphicsUnit.Pixel);
            return true;
        }

        private static readonly Rectangle[] Orchard={
            Rectangle.FromLTRB(9,17,562,504), Rectangle.FromLTRB(580,44,1035,492),
            Rectangle.FromLTRB(1153,38,1432,495), Rectangle.FromLTRB(12,515,538,1007),
            Rectangle.FromLTRB(627,565,925,954), Rectangle.FromLTRB(1088,546,1474,954)
        };

        internal static bool StreetArt(int floor,string kind)
        {
            if (kind==DiveWorld.TreeWall || kind==DiveWorld.TeaTable || kind=="lantern") return true;
            return floor==3 || kind==DiveWorld.Greenhouse || floor==0 && (kind=="neoni-coop-fence-straight" || kind=="picket" || kind=="neoni-henhouse-closed" || DiveWorld.FarmPiece(kind) || kind=="neoni-porch-planter" || kind=="neoni-streetside-planter");
        }

        // Icons and placement ghosts use the same projection as the walking view.
        // Rotation exchanges the greenhouse lot dimensions, keeping the glass upright.
        private bool OrchardProp(Graphics g,int at,string kind,Rectangle plot,int turn,bool icon)
        {
            if (kind==DiveWorld.TreeWall) { TreeWall(g,at,plot,icon); return true; }
            if (kind=="cherry") { CherryTree(g,icon ? DiveWorld.Cherry : at,plot,icon); return true; }
            if (kind=="roses" && RoseBox(g,plot,turn,icon)) return true;
            if (!icon && DiveWorld.Z(at)==0 && (kind=="neoni-porch-planter" || kind=="neoni-streetside-planter") && World.Covered(at))
                return false;
            int id,w,h,offset=0;
            bool mirror=false;
            switch(kind)
            {
                case DiveWorld.Greenhouse:
                    id=0;
                    w=((turn&1)==0 ? 3 : 2)*Unit+12;
                    h=(turn&1)==0 ? Unit*3 : Unit*3+12;
                    break;
                case DiveWorld.TownBoard: id=1; w=2*Unit; h=DoorHeight*9/5; break;
                case "guidepost": id=2; w=DoorHeight; h=DoorHeight*3/2; break;
                case "apple":
                    int hash=DiveWorld.Scatter(DiveWorld.X(at),DiveWorld.Y(at),74);
                    id=3; w=DoorHeight*9/4+hash%21; h=w+26;
                    mirror=(hash&1)!=0;
                    offset=w*35/526;
                    break;
                case "neoni-porch-planter": id=4; w=DoorHeight*3/4; h=DoorHeight; break;
                case "neoni-streetside-planter": id=5; w=DoorHeight; h=DoorHeight; break;
                default: return false;
            }
            Bitmap art=!icon && id<=1 ? SnowSheet("orchard") : Picture("orchard");
            if (art==null) return false;
            GraphicsState state=g.Save();
            float scale=icon ? plot.Width/(float)Math.Max(w,h) : plot.Width/(float)(World.Foot(kind,turn).Width*Unit);
            g.TranslateTransform(plot.X+plot.Width/2f,icon ? plot.Y+(plot.Height+h*scale)/2f : plot.Bottom);
            g.ScaleTransform(mirror ? -scale : scale,scale);
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode=PixelOffsetMode.Half;
            // Trees already draw their own contact shadow at the root line.
            if (!icon && id!=3)
            {
                // Centre the pots on their squares so the feet clear the bank.
                if (id==4 || id==5) g.TranslateTransform(0,-16);
                int shade=w*4/5;
                for(int i=0;i<3;i++)
                    Oval(g,Color.FromArgb(44,37,30,16),-shade/2-i*3,-13-i*2,shade+i*6,16+i*4);
            }
            Rectangle face=new Rectangle(-w/2+(icon ? 0 : offset),-h,w,h);
            if (id==0 && (turn&1)!=0)
            {
                // Compress only the side bays on a two-wide lot. Keep the centre
                // bay and steps the same width as on the three-wide elevation.
                Rectangle glass=Orchard[0];
                int half=20;
                DoorScale(g,art,Rectangle.FromLTRB(glass.Left,glass.Top,230,glass.Bottom),320,449,21,
                    Rectangle.FromLTRB(face.Left,face.Top,-half,0));
                DoorScale(g,art,Rectangle.FromLTRB(230,glass.Top,340,glass.Bottom),320,449,21,
                    Rectangle.FromLTRB(-half,face.Top,half,0));
                DoorScale(g,art,Rectangle.FromLTRB(340,glass.Top,glass.Right,glass.Bottom),320,449,21,
                    Rectangle.FromLTRB(half,face.Top,face.Right,0));
            }
            else if (id==0) DoorScale(g,art,Orchard[0],320,449,21,face);
            else if (id==3 && World.GrowingSeason==3 && Picture("valley")!=null)
                WinterTree(g,Picture("valley"),new Rectangle(-w/2,-h,w,h));
            else if (id==3 && !icon) GroundTree(g,art,Orchard[id],face,at,9);
            else g.DrawImage(art,face,Orchard[id],GraphicsUnit.Pixel);
            g.Restore(state);
            return true;
        }

        // Raise a narrow snow lip behind each branch, preserving the trunk
        // and the contact point used by the leafy tree in the other seasons.
        private static void WinterTree(Graphics g,Bitmap art,Rectangle face)
        {
            // End the trunk above the flared roots, at the snow line.
            Rectangle src=Rectangle.FromLTRB(401,763,795,1102);
            face.Y-=12;
            int radius=face.Width/5;
            Oval(g,Color.FromArgb(90,37,43,50),-radius,face.Bottom-10,radius*2,18);
            using (var white=new ImageAttributes())
            {
                var colour=new ColorMatrix();
                colour.Matrix40=.72f;
                colour.Matrix41=.79f;
                colour.Matrix42=.84f;
                white.SetColorMatrix(colour);
                Rectangle snow=face;
                snow.Y-=2;
                g.DrawImage(art,snow,src.X,src.Y,src.Width,src.Height,GraphicsUnit.Pixel,white);
            }
            g.DrawImage(art,face,src,GraphicsUnit.Pixel);
            for (int i=0;i<20;i++)
            {
                int hash=DiveWorld.Scatter(i,face.Width,577);
                int dx=hash%(radius*2)-radius;
                Oval(g,Color.FromArgb(108,190,202,215),dx-3,face.Bottom-(hash>>8)%4,7,4);
            }
        }

        // The shafts turn clockwise from east. Keep the wheels below the bed
        // and the pull handles inside the original two by two square.
        private static readonly Rectangle[] Handcarts={
            Rectangle.FromLTRB(58,138,611,523),Rectangle.FromLTRB(804,32,1077,615),
            Rectangle.FromLTRB(18,766,571,1151),Rectangle.FromLTRB(804,654,1077,1223)
        };

        private bool Handcart(Graphics g,Rectangle plot,int turn)
        {
            Bitmap art=SnowSheet("handcart");
            if (art==null || art.Width!=1254 || art.Height!=1254) return false;
            bool across=(turn&1)==0;
            int w=across ? Unit*2 : DoorHeight*10/7;
            int h=across ? DoorHeight*7/4 : Unit*2;
            var state=g.Save();
            g.TranslateTransform(plot.X+plot.Width/2f,plot.Y+plot.Height/2f);
            g.ScaleTransform(plot.Width/(2f*Unit),plot.Height/(2f*Unit));
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode=PixelOffsetMode.Half;
            int x=turn==0 ? -14 : turn==2 ? 14 : 0;
            int y=turn==1 ? -9 : turn==3 ? 18 : 24;
            int span=across ? 96 : 78;
            Oval(g,Color.FromArgb(95,39,27,18),x-span/2,y-20,span,across ? 38 : 66);
            g.DrawImage(art,new Rectangle(-w/2,-h/2,w,h),Handcarts[turn&3],GraphicsUnit.Pixel);
            g.Restore(state);
            return true;
        }

        // The long planter turns in the ground plane. Its top follows both
        // cells, while the front lip and upright corner posts face the viewer.
        private bool RoseBox(Graphics g,Rectangle plot,int turn,bool icon)
        {
            if (floor==3 && StreetFurniture(g,plot,turn,icon,false)) return true;
            Bitmap timber=Picture("orchard"), flowers=Picture("verge");
            if (timber==null || flowers==null) return false;
            bool along=(turn&1)==0;
            int width=along ? Unit*2 : Unit, depth=along ? Unit : Unit*2;
            float scale=icon ? plot.Width/(2f*Unit) : plot.Width/(float)width;
            var state=g.Save();
            g.TranslateTransform(plot.X+(plot.Width-width*scale)/2,plot.Y+(plot.Height-depth*scale)/2);
            g.ScaleTransform(scale,scale);
            int rim=depth-20;
            Box(g,Color.FromArgb(95,37,30,16),2,12,width-4,depth-10);
            g.DrawImage(timber,new Rectangle(2,2,width-4,8),new Rectangle(1101,837,355,30),GraphicsUnit.Pixel);
            Box(g,World.GrowingSeason==3 ? Color.FromArgb(194,209,222) : Color.FromArgb(63,45,28),6,9,width-12,rim-6);
            if (World.GrowingSeason==3)
            {
                using (var fill=new LinearGradientBrush(new Rectangle(6,8,width-12,rim-8),
                    Color.FromArgb(132,153,173),Color.FromArgb(233,240,246),90f))
                    g.FillRectangle(fill,6,8,width-12,rim-8);
            }
            for (int side=0;side<2;side++)
                g.DrawImage(timber,new Rectangle(side==0 ? 4 : width-11,1,7,depth-5),
                    new Rectangle(side==0 ? 1126 : 1397,593,35,351),GraphicsUnit.Pixel);
            for (int i=0;i<2;i++)
            {
                int x=along ? 8+56*i : 5, bottom=along ? rim+2 : rim-56*(1-i)+2;
                if (World.GrowingSeason==3)
                {
                    Oval(g,Color.FromArgb(93,74,91,107),x+14,bottom-10,27,5);
                    g.DrawImage(flowers,new Rectangle(x+5,bottom-36,44,31),VergeArt[10],GraphicsUnit.Pixel);
                }
                else
                    for (int row=1;row>=0;row--)
                        g.DrawImage(flowers,new Rectangle(x,bottom-37-row*(along ? 15 : 24),along ? 56 : 54,39),
                            new Rectangle(1171+((i+row)%2)*168,426,168,99),GraphicsUnit.Pixel);
            }
            g.DrawImage(timber,new Rectangle(3,rim,width-6,17),new Rectangle(1101,835,355,108),GraphicsUnit.Pixel);
            g.Restore(state);
            return true;
        }

        internal bool StreetIcon(Graphics g,string kind,Rectangle box,int turn)
        {
            if (KyotoPiece(g,kind,box,turn,0,0,0)) return true;
            if (kind==DiveWorld.TeaTable) return TeaGarden(g,0,box,turn);
            if (kind=="lantern")
            {
                int nLamp=box.Height*Unit/(floor==3 ? 127 : DoorHeight*5/4);
                return StreetProp(g,0,kind,new Rectangle(box.X+(box.Width-nLamp)/2,box.Bottom-nLamp,nLamp,nLamp),turn);
            }
            if (floor==3 && kind=="neoni-public-bench" && StreetFurniture(g,box,turn,true,true)) return true;
            if (PasturePiece(g,kind,box,turn,true)) return true;
            if (kind=="picket" || kind=="neoni-coop-fence-straight")
            {
                Bitmap rails=Picture("crossings");
                if (rails==null) return false;
                g.DrawImage(rails,box,new Rectangle(897,98,502,348),GraphicsUnit.Pixel);
                return true;
            }
            if (kind!="crates" && kind!="neoni-parcel") return OrchardProp(g,0,kind,box,turn,true);
            Size size=World.Foot(kind,turn);
            int n=box.Width/Math.Max(size.Width,size.Height);
            return StreetProp(g,0,kind,new Rectangle(box.X+(box.Width-size.Width*n)/2,
                box.Y+(box.Height-size.Height*n)/2,size.Width*n,size.Height*n),turn);
        }

        // Retain the original footprint under every prop. All height grows
        // upwards from the feet. The placement preview uses these same anchors.
        internal bool StreetProp(Graphics g,int at,string kind,Rectangle plot,int turn,int moving=0)
        {
            if (FurnitureRow(kind)>=0 && KyotoPiece(g,kind,plot,turn,at,moving,plot.Width/World.Foot(kind,turn).Width)) return true;
            if (at!=0 && kind=="lantern" && World.Covered(at)) return false;
            if (kind==DiveWorld.TeaTable) return TeaGarden(g,at,plot,turn);
            if (kind=="cart" && Handcart(g,plot,turn)) return true;
            if (kind=="neoni-public-bench" && floor==3 && (at==0 || DiveWorld.Y(at)<31) &&
                StreetFurniture(g,plot,turn,false,true)) return true;
            if (kind=="stone" && Picture("banks")!=null)
            {
                int rock=DiveWorld.Scatter(DiveWorld.X(at),DiveWorld.Y(at),192);
                if (rock%3!=0)
                {
                    int width=plot.Width*(116+(rock>>4)%23)/100;
                    int cx=plot.X+plot.Width/2;
                    Oval(g,Color.FromArgb(92,32,25,14),cx-width/2,plot.Bottom-plot.Height/4,width,plot.Height/4);
                    Waterside(g,rock%3==1 ? 0 : 2,cx,plot.Bottom,width,(rock&1)==0,true);
                    return true;
                }
            }
            if (kind=="tree")
            {
                int seed=DiveWorld.Scatter(DiveWorld.X(at),DiveWorld.Y(at),74);
                int type=LocalTree(at);
                int height=(type==2 ? 193 : 165)+seed%29;
                if (plot.Width==Unit && crownSeason==World.GrowingSeason)
                {
                    CachedCrown(g,new Planting {X=plot.X+Unit/2,Y=plot.Bottom,Height=height,Seed=seed,Type=type,Site=at});
                    return true;
                }
                var treeState=g.Save();
                g.TranslateTransform(plot.X+plot.Width/2,plot.Bottom);
                g.ScaleTransform(plot.Width/(float)Unit,plot.Width/(float)Unit);
                Crown(g,seed,0,0,height,type,CrownForm(type,at));
                g.Restore(treeState);
                return true;
            }
            if (PasturePiece(g,kind,plot,turn,false) || OrchardProp(g,at,kind,plot,turn,false)) return true;
            if (kind=="picket" || kind=="neoni-coop-fence-straight" || kind=="crates" || kind=="neoni-parcel")
            {
                Bitmap timber=Picture("crossings");
                if (timber!=null)
                {
                    int scale=plot.Width/World.Foot(kind,turn).Width;
                    GraphicsState state=g.Save();
                    g.TranslateTransform(plot.X,plot.Y);
                    g.ScaleTransform(scale/(float)Unit,scale/(float)Unit);
                    g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode=PixelOffsetMode.Half;
                    if (kind=="crates" || kind=="neoni-parcel") Freight(g,timber,kind=="crates",turn);
                    else TimberRail(g,timber,at,turn,kind=="picket" ? 1 : 2);
                    g.Restore(state);
                    return true;
                }
            }
            int id,w,h,shift=0;
            switch(kind)
            {
                case "lantern":
                    id=0;
                    // Low garden lanterns leave the crops behind them visible.
                    h=floor==3 ? 127 : DoorHeight*5/4;
                    w=h*204/335;
                    shift=floor==3 ? -10 : -6;
                    break;
                case "neoni-streetlight": id=1; w=69; h=129; shift=12; break;
                case DiveWorld.TownBoard: id=2; w=148; h=124; break;
                case "guidepost": id=3; w=67; h=110; break;
                case DiveWorld.Greenhouse: id=4; w=221; h=158; break;
                case "neoni-public-bench": id=6; w=2*Unit-6; h=DoorHeight*5/7; break;
                case "roses": id=7; w=134; h=76; break;
                case "stone": id=8; w=92; h=66; break;
                case "shrub": id=DiveWorld.Scatter(DiveWorld.X(at),DiveWorld.Y(at),18)%3==0 ? 10 : 9; w=89; h=73; break;
                case "apple": id=11; w=174; h=219; break;
                // Mill opening is 94 of 569 source pixels. The well canopy
                // spans two doorway heights and the stone ring about one and a half.
                case "mill": id=12; w=Unit*5+28; h=DoorHeight*569/94; break;
                case "arbour": id=13; w=Unit*4+20; h=DoorHeight*4; break;
                case "well": id=14; w=DoorHeight*2; h=w*515/448; break;
                case "cart": id=15; w=Unit*2+8; h=DoorHeight*2+18; break;
                case "neoni-parcel": id=16; w=84; h=74; break;
                case "crates": id=16; w=133; h=113; break;
                default: return false;
            }
            Bitmap works=id>=12 && id<=15 ? SnowSheet("waterworks") : null;
            Bitmap art=works ?? Picture(id==6 ? "garden" : id<12 ? "verge" : "valley");
            if (art==null) return false;
            int cell=plot.Width/World.Foot(kind,turn).Width;
            GraphicsState saved=g.Save();
            g.TranslateTransform(plot.X+plot.Width/2,plot.Bottom);
            g.ScaleTransform(cell/(float)Unit,cell/(float)Unit);
            bool lamp=id==0 || id==1;
            bool mirror=id==0 ? MirrorLantern(at,turn) : id==1 && turn>=2;
            if (mirror) g.ScaleTransform(-1,1);
            if (id==6)
            {
                g.TranslateTransform(0,-plot.Height*Unit/(2f*cell));
                if ((turn&1)!=0)
                {
                    // Turn the seat planks in plan. Both end blocks and feet still face the viewer.
                    int edge=w/2,half=h/2;
                    Oval(g,Color.FromArgb(95,37,30,16),-half-3,-edge+6,h+6,w);
                    g.DrawImage(art,new Rectangle(-half,-edge,h,9),new Rectangle(36,214,68,125),GraphicsUnit.Pixel);
                    g.DrawImage(art,new[]{new Point(half,-edge+8),new Point(half,edge-11),new Point(-half,-edge+8)},
                        new Rectangle(113,125,1009,165),GraphicsUnit.Pixel);
                    g.DrawImage(art,new Rectangle(-half+4,edge-6,h-8,8),new Rectangle(85,339,78,37),GraphicsUnit.Pixel);
                    g.DrawImage(art,new Rectangle(-half,edge-12,h,10),new Rectangle(36,214,68,125),GraphicsUnit.Pixel);
                    g.Restore(saved);
                    return true;
                }
                g.TranslateTransform(0,h/2+5);
            }
            int shade=lamp ? 39 : id==11 ? 94 : w*4/5;
            for(int i=0;i<4;i++)
                Oval(g,Color.FromArgb(41,37,30,16),-shade/2-i*4,-14-i*2,shade+8*i,18+4*i);
            Rectangle dest=new Rectangle(-w/2+shift,-h+1,w,h);
            Rectangle src=id==6 ? new Rectangle(20,turn==2 ? 479 : 70,1210,317) :
                id<12 ? VergeArt[id] : works!=null ? Waterworks[id-12] : ValleyArt[id-12];
            g.DrawImage(art,dest,src,GraphicsUnit.Pixel);
            // Keep the unlit paper shade in the tile cache. The live light
            // pass supplies the warm centre and glow without touching terrain.
            if (id==0)
            {
                Rectangle shadeBox=PaperShade();
                Oval(g,Color.FromArgb(157,85,66,45),shadeBox.X,shadeBox.Y,shadeBox.Width,shadeBox.Height);
            }
            g.Restore(saved);
            return true;
        }

        // Keep the grain at a much smaller scale than the player. Soil
        // showing through the turf varies continuously across tile edges.
        private static int Noise(int x,int y,int bits)
        {
            int n=1<<bits,u=x>>bits,v=y>>bits,a=x&(n-1),b=y&(n-1);
            int top=(DiveWorld.Scatter(u,v,bits)&255)*(n-a)+(DiveWorld.Scatter(u+1,v,bits)&255)*a;
            int bottom=(DiveWorld.Scatter(u,v+1,bits)&255)*(n-a)+(DiveWorld.Scatter(u+1,v+1,bits)&255)*a;
            return (top*(n-b)+bottom*b)>>(bits*2);
        }

        // A trunk ends inside its shadow. Clip the dangling roots in the
        // source, then let the grass overlap the cut at the ground plane.
        private static void GroundTree(Graphics g,Bitmap art,Rectangle src,Rectangle dest,int seed,int trim,int offset=0)
        {
            int cx=dest.X+dest.Width/2+offset, y=dest.Bottom-12, r=dest.Width/5;
            int roots=src.Height*trim/100;
            src.Height-=roots;
            dest.Y-=12;
            for (int i=3;i>=0;i--)
                Oval(g,Color.FromArgb(72-i*14,32,31,12),cx-r-i*6,y-10-i*2,2*r+i*12,17+4*i);
            g.DrawImage(art,dest,src,GraphicsUnit.Pixel);
            // The first maple has a low spray of leaves beside the trunk.
            if (src.Left==GroveTrees[0].Left && src.Top==GroveTrees[0].Top)
                g.DrawImage(art,new Rectangle(dest.Left,y,dest.Width/3,roots*dest.Height/src.Height),
                    new Rectangle(src.Left,src.Bottom,src.Width/3,roots),GraphicsUnit.Pixel);
            using(var blade=new Pen(Color.Olive,1.6f))
                for (int i=0;i<64;i++)
                {
                    int a=DiveWorld.Scatter(i,seed,93);
                    int dx=a%(2*r)-r, v=y+1+(a>>10)%6-Math.Abs(dx)*4/r;
                    if (Math.Abs(dx)>r*2/3 && a%3!=0) continue;
                    blade.Color=Color.FromArgb(151,53+(a>>6)%65,73+(a>>8)%58,22+(a>>13)%29);
                    g.DrawLine(blade,cx+dx,v,cx+dx+(a>>3)%9-4,v-2-(a>>17)%8);
                }
        }

        private static readonly Rectangle[] GroveTrees={
            Rectangle.FromLTRB(2,42,433,434),Rectangle.FromLTRB(435,11,763,440),
            Rectangle.FromLTRB(765,2,1125,456),Rectangle.FromLTRB(1127,40,1534,435),
            Rectangle.FromLTRB(1,541,407,928),Rectangle.FromLTRB(408,514,755,945),
            Rectangle.FromLTRB(756,503,1116,946),Rectangle.FromLTRB(1118,538,1535,925)
        };

        // Hand-fit the uneven atlas gutters. The bent wisteria has its trunk
        // well to the right of centre, so anchor its base separately.
        private static readonly Rectangle[] ExtraCrowns={
            Rectangle.FromLTRB(30,0,279,294),Rectangle.FromLTRB(297,4,633,299),
            Rectangle.FromLTRB(638,67,947,298),Rectangle.FromLTRB(947,4,1254,297),
            Rectangle.FromLTRB(36,305,277,609),Rectangle.FromLTRB(282,360,625,596),
            Rectangle.FromLTRB(626,311,936,598),Rectangle.FromLTRB(937,334,1254,599),
            Rectangle.FromLTRB(0,614,286,927),Rectangle.FromLTRB(288,683,635,917),
            Rectangle.FromLTRB(678,604,877,923),Rectangle.FromLTRB(927,628,1249,917),
            Rectangle.FromLTRB(5,932,272,1242),Rectangle.FromLTRB(280,934,616,1244),
            Rectangle.FromLTRB(617,931,921,1240),Rectangle.FromLTRB(922,928,1254,1242)
        };

        // Both sheets use the same species order, with different silhouettes,
        // gutters and trunk positions. Measure from the foot of each trunk.
        private static readonly Rectangle[] Boughs={
            Rectangle.FromLTRB(47,0,277,308),Rectangle.FromLTRB(313,17,618,300),
            Rectangle.FromLTRB(635,7,929,304),Rectangle.FromLTRB(945,0,1243,305),
            Rectangle.FromLTRB(0,312,313,609),Rectangle.FromLTRB(347,315,589,613),
            Rectangle.FromLTRB(624,313,942,609),Rectangle.FromLTRB(944,315,1254,610),
            Rectangle.FromLTRB(0,629,308,929),Rectangle.FromLTRB(310,620,621,928),
            Rectangle.FromLTRB(622,620,938,930),Rectangle.FromLTRB(970,621,1227,930),
            Rectangle.FromLTRB(0,939,301,1239),Rectangle.FromLTRB(314,940,615,1241),
            Rectangle.FromLTRB(617,938,940,1236),Rectangle.FromLTRB(941,940,1254,1234)
        };

        private bool ExtraTree(Graphics g,int type,int form,int seed,int x,int bottom,int h)
        {
            bool bare=Bare(type);
            int first=bare ? 0 : type==4 ? 3 : 2;
            if (form<first) return false;
            int perSheet=bare || type==3 ? 4 : 2;
            bool second=form-first>=perSheet;
            Bitmap art=Picture(second ? "boughs" : "crowns");
            if (second && (art==null || art.Width!=1254 || art.Height!=1254))
            {
                second=false;
                art=Picture("crowns");
            }
            if (art==null || art.Width!=1254 || art.Height!=1254) return false;
            int start=bare ? 0 : type==0 ? 8 : type==1 ? 12 : type==2 ? 10 : type==3 ? 4 : 14;
            int id=start+(form-first)%perSheet;
            Rectangle[] sheet=second ? Boughs : ExtraCrowns;
            if (!bare && (type==0 && World.GrowingSeason!=2 || type==3 && World.GrowingSeason!=0))
                art=LeafyGroves(art,sheet);
            Rectangle src=sheet[id];
            int w=Math.Min(h,h*(src.Width+src.Height)/(2*src.Height));
            var saved=g.Save();
            g.TranslateTransform(x,bottom);
            if ((seed&8)!=0) g.ScaleTransform(-1,1);
            int offset=second ? (id==6 ? -w/7 : id==13 ? -w/6 : 0)
                : id==5 ? w*23/100 : id==2 || id==11 ? -w/8 : 0;
            // Keep the asymmetric crown inside its redraw and cache bounds.
            if (offset!=0) { w=w*3/4; offset=offset*3/4; }
            var face=new Rectangle(-w/2-offset,-h,w,h);
            if (bare)
            {
                face.Y-=12;
                Oval(g,Color.FromArgb(94,37,43,50),-w/5,-21,2*w/5,17);
                g.DrawImage(art,face,src,GraphicsUnit.Pixel);
            }
            else GroundTree(g,art,src,face,seed,1,offset);
            g.Restore(saved);
            return true;
        }

        // The grove sheet depicts autumn maples and spring wisteria. Cache a
        // leafy version for the other seasons, preserving bark, shade and alpha.
        private unsafe Bitmap LeafyGroves(Bitmap art,Rectangle[] sheet)
        {
            Bitmap leaves;
            bool extra=sheet!=GroveTrees;
            string key=sheet==Boughs ? "leafy-boughs" : extra ? "leafy-crowns" : "leafy-groves";
            if (pictures.TryGetValue(key,out leaves)) return leaves;
            leaves=new Bitmap(art);
            var data=leaves.LockBits(new Rectangle(Point.Empty,leaves.Size),
                ImageLockMode.ReadWrite,PixelFormat.Format32bppArgb);
            try
            {
                foreach (int index in extra ? new[]{4,5,6,7,8,9} : new[]{0,4,3,7})
                {
                    Rectangle src=sheet[index];
                    src.Intersect(new Rectangle(Point.Empty,leaves.Size));
                    for (int y=src.Top;y<src.Bottom;y++)
                    {
                        byte* p=(byte*)data.Scan0+y*data.Stride+src.Left*4;
                        for (int x=src.Left;x<src.Right;x++,p+=4)
                        {
                            if (p[3]==0) continue;
                            int r=p[2],g=p[1],b=p[0];
                            bool maple=extra ? index>=8 : index%4==0;
                            if (maple ? r<g+23 || r<76 && b<g : b<g-6 || b<r-45) continue;
                            int light=maple ? (r*2+g)/3 : (r+g+b)/3;
                            p[2]=(byte)(light*67/100);
                            p[1]=(byte)(light*82/100);
                            p[0]=(byte)(light*39/100);
                        }
                    }
                }
            }
            finally { leaves.UnlockBits(data); }
            pictures.Add(key,leaves);
            return leaves;
        }

        private bool ForestTree(Graphics g,int type,int form,int seed,int cx,int bottom,int h)
        {
            Bitmap art=Picture("groves");
            if (art==null) return false;
            if ((type==0 && World.GrowingSeason!=2) || (type==3 && World.GrowingSeason!=0))
                art=LeafyGroves(art,GroveTrees);
            int index=type+(form%2)*4;
            int w=Math.Min(h*(type==1 ? 68 : type==2 ? 79 : 96)/100,188);
            var saved=g.Save();
            g.TranslateTransform(cx,bottom);
            if ((seed&8)!=0) g.ScaleTransform(-1,1);
            GroundTree(g,art,GroveTrees[index],new Rectangle(-w/2,-h,w,h),seed,type==1 ? 12 : 14);
            g.Restore(saved);
            return true;
        }

        private static readonly Rectangle[] WildArt={
            Rectangle.FromLTRB(66,46,449,477),Rectangle.FromLTRB(512,21,1024,477),
            Rectangle.FromLTRB(1136,25,1423,484),Rectangle.FromLTRB(20,582,496,952),
            Rectangle.FromLTRB(570,519,961,997),Rectangle.FromLTRB(1127,590,1444,934)
        };

        private void WildDetail(Graphics g,int id,int cx,int bottom,int w)
        {
            Bitmap art=Picture("wilds");
            if (art==null) return;
            Rectangle src=WildArt[id];
            int h=w*src.Height/src.Width;
            Oval(g,Color.FromArgb(90,28,27,16),cx-w/2,bottom-w/4,w,w/4);
            g.DrawImage(art,new Rectangle(cx-w/2,bottom-h,w,h),src,GraphicsUnit.Pixel);
        }

        private void Landings(Graphics g)
        {
            Bitmap art=Picture("wilds");
            foreach (int p in DiveWorld.Docks)
            {
                int x=DiveWorld.X(p)*Unit,y=DiveWorld.Y(p)*Unit;
                bool east=DiveWorld.CastDirection(p)<0;
                int bank=east ? x+2*Unit : x;
                int side=east ? 1 : -1;
                Waterside(g,east ? 4 : 3,bank-side*62,y+192,74);
                Waterside(g,4,bank-side*95,y-21,49,true);
                WildDetail(g,east ? 2 : DiveWorld.Y(p)==35 ? 3 : 4,bank+side*32,y+195,east ? 50 : 71);
                BankStone(g,0,bank,y-14,85,false);
                BankStone(g,2,bank,y+176,64,true);
                Waterside(g,5,bank+(east ? -14 : 14),y+154,53);
                Pier(g,art,bank,y,-side);
            }
        }

        // Only the deck boards turn. The pilings stay upright and the
        // horizontal edge beams lead out from the path on either bank.
        private static void Pier(Graphics g,Bitmap art,int bank,int y,int dir)
        {
            int span=2*Unit, end=bank+dir*span, x=Math.Min(bank,end);
            Box(g,Color.FromArgb(115,12,23,28),x+dir*4,y+8,span,span+2);
            Box(g,Color.FromArgb(54,35,22),x,y,span,span);
            if (art==null)
            {
                for (int i=0;i<8;i++) Box(g,Color.Peru,x+i*span/8,y,span/8-1,span);
                return;
            }
            Rectangle wood=WildArt[0];
            var deck=new[]{new Point(bank,y),new Point(bank,y+span),new Point(end,y)};
            g.DrawImage(art,deck,new Rectangle(wood.X+60,wood.Y+166,260,183),GraphicsUnit.Pixel);
            for (int row=0;row<2;row++)
            {
                int edge=y+row*(span-9);
                Box(g,Color.FromArgb(65,40,22),x,edge,span,12);
                g.DrawImage(art,new Rectangle(x,edge,span,9),new Rectangle(131,270,245,35),GraphicsUnit.Pixel);
                for (int outer=0;outer<2;outer++)
                {
                    int post=outer==0 ? bank+dir*5 : end-dir*4;
                    bool left=post<x+Unit;
                    int depth=row==0 ? 65 : outer==0 ? 93 : 135;
                    g.DrawImage(art,new Rectangle(post-10,edge-11,20,depth/3),
                        new Rectangle(left ? 72 : 380,337,62,depth),GraphicsUnit.Pixel);
                }
            }
        }

        // Only the colour maths and disjoint row copies run in parallel.
        // Join before unlocking the bitmap or drawing anything with GDI+.
        private static void TerrainRows(Bitmap layer,Action<int,int[]> fill)
        {
            int width=layer.Width,height=layer.Height;
            int count=width*height<262144 ? 1 : Math.Min(4,Environment.ProcessorCount);
            var data=layer.LockBits(new Rectangle(0,0,width,height),ImageLockMode.WriteOnly,PixelFormat.Format32bppArgb);
            try
            {
                Action<int> band=index=>
                {
                    var row=new int[width];
                    int end=height*(index+1)/count;
                    for (int y=height*index/count;y<end;y++)
                    {
                        fill(y,row);
                        Marshal.Copy(row,0,IntPtr.Add(data.Scan0,y*data.Stride),width);
                    }
                };
                if (count==1) band(0);
                else System.Threading.Tasks.Parallel.For(0,count,band);
            }
            finally { layer.UnlockBits(data); }
        }

        private void Meadow(Graphics g,Rectangle b)
        {
            int width=b.Width*Unit/3,height=b.Height*Unit/3;
            using (var turf=new Bitmap(width,height,PixelFormat.Format32bppArgb))
            {
                TerrainRows(turf,(y,row)=>
                {
                    for(int x=0;x<width;x++)
                    {
                        int detail=(DiveWorld.Scatter(x,y,174)&63)-32;
                        int soil=(Noise(x,y,6)*3+Noise(x,y,4)*2+Noise(x,y,2))/6+detail/2;
                        int a=Math.Min(188,48+Math.Abs(soil-113));
                        int tone=detail+(Noise(x,y,3)-128)/5;
                        int r=soil>153 ? 142 : soil>109 ? 108 : 54;
                        int green=soil>153 ? 98 : soil>109 ? 104 : 73;
                        row[x]=(a<<24)|((r+tone)<<16)|((green+tone)<<8)|(48+tone/2);
                    }
                });
                g.DrawImage(turf,b.X*Unit,b.Y*Unit,b.Width*Unit,b.Height*Unit);
            }
            var rng=new Random(307);
            using (var shadow=new Pen(Color.FromArgb(121,56,58,29),2))
            using (var sun=new Pen(Color.FromArgb(152,180,161,78)))
                for (int i=0;i<2300;i++)
                {
                    int x=rng.Next(Unit,b.Right*Unit),y=rng.Next(Unit,b.Bottom*Unit);
                    int n=rng.Next(4,12);
                    for (int j=0;j<n;j++)
                    {
                        int left=x+rng.Next(-9,10),top=y+rng.Next(-4,4);
                        int dx=rng.Next(-4,5),dy=rng.Next(3,9);
                        g.DrawLine(shadow,left,top,left+dx,top-dy);
                        g.DrawLine(sun,left+1,top-2,left+dx+1,top-dy);
                    }
                }
        }

        // Interpolate between the logical river centres at the same samples
        // as collision. Small variations only affect the bank and shallows.
        private static int RiverCentre(int y)
        {
            double row=y/(double)Unit-.5;
            int a=(int)Math.Floor(row);
            double t=row-a;
            return (int)((DiveWorld.RiverX(a+.5)*(1-t)+DiveWorld.RiverX(a+1.5)*t)*Unit);
        }

        private static readonly Rectangle[] BankSprites={
            new Rectangle(23,108,462,326), new Rectangle(548,18,431,453), new Rectangle(1055,130,451,284),
            new Rectangle(9,582,466,386), new Rectangle(568,594,402,336), new Rectangle(1043,550,479,436)
        };

        // Anchor the plants by their roots. The waterline, not the size of
        // the painted leaves, determines how much of the path stays clear.
        private void Waterside(Graphics g,int index,int cx,int bottom,int width,bool mirror=false,bool looseRock=false)
        {
            Bitmap sheet=looseRock ? SnowSheet("banks") : Picture("banks");
            if (sheet==null) return;
            var src=BankSprites[index];
            int height=width*src.Height/src.Width;
            bool floating=index==3 || index==4;
            if (floating) height=height*4/5;
            var save=g.Save();
            g.TranslateTransform(cx,bottom);
            if (mirror) g.ScaleTransform(-1,1);
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            // Project only the opaque leaves onto the water. A round
            // blob here would show through every gap between the pads.
            if (floating)
                using (var shade=new ImageAttributes())
                {
                    var tint=new ColorMatrix();
                    tint.Matrix00=tint.Matrix11=tint.Matrix22=0;
                    tint.Matrix33=.34f;
                    shade.SetColorMatrix(tint);
                    int offset=Math.Max(2,width/18);
                    g.DrawImage(sheet,new Rectangle(-width/2+offset/2,-height+offset,width,height),
                        src.X,src.Y,src.Width,src.Height,GraphicsUnit.Pixel,shade);
                }
            else
                Oval(g,Color.FromArgb(72,28,31,15),-width*3/8,-height/4,width*3/4,height/4+2);
            g.DrawImage(sheet,new Rectangle(-width/2,-height,width,height),src,GraphicsUnit.Pixel);
            g.Restore(save);
        }

        private const int SpringX=(int)(11.4*Unit),SpringY=(int)(22.65*Unit);
        private const int SpringW=(int)(3.6*Unit),SpringH=(int)(1.98*Unit);

        private int[] waterGrain;
        private int[] WaterGrain()
        {
            return waterGrain ?? (waterGrain=WaterSample(KyotoGround(3) ?? Picture("shallow-water"),Color.SteelBlue));
        }

        private static int WaterColour(int x,int y,int depth,bool spring,int[] sample)
        {
            int detail=(DiveWorld.Scatter(x,y,72)&31)-16;
            depth+=(Noise(x,y,5)-128)/(spring ? 13 : 19)+(Noise(x,y,3)-128)/33;
            if (depth<0)
            {
                int shade=detail+(Noise(x,y,2)-128)/4;
                int a=Math.Max(0,224+depth*10+detail);
                int r=depth>=-4 ? 92 : 137;
                return (a<<24)|((r+shade)<<16)|((r-24+shade)<<8)|Math.Max(0,r-67+shade);
            }
            int grain=((sample[y%184*184+x%184]>>8)&255)/12;
            int shelf=Math.Max(0,40-depth);
            int light=grain+(Noise(x/3,y,4)-128)/18+(Noise(x,y*4,4)-128)/29;
            if (depth<3) light+=23+detail;
            int rWater=16+light+shelf,green=47+light+shelf+(spring ? 10 : 0);
            int blue=56+light+shelf*3/4;
            return unchecked((int)0xff000000)|(rWater<<16)|(green<<8)|blue;
        }

        private static void Glint(Graphics g,Pen pen,int x,int y,int phase,int hash)
        {
            int shine=Math.Min(phase,86-phase);
            pen.Color=Color.FromArgb(shine*2,174,226,218);
            int w=4+shine/5;
            g.DrawLine(pen,x,y,x+w,y-1);
            g.DrawLine(pen,x+w+2,y-1,x+w+6,y);
            if ((hash&1)!=0) g.DrawLine(pen,x-3,y+3,x+2,y+3);
        }

        // Both shores share this cached surface. Perturb the colour and
        // shallow shelf in world coordinates, keeping the tile centres fixed.
        private void Watercourse(Graphics g,bool spring)
        {
            int left=spring ? SpringX-SpringW-40 : 32*Unit,top=spring ? SpringY-SpringH-40 : 0;
            int width=spring ? 2*SpringW+80 : 8*Unit,height=spring ? 2*SpringH+80 : DiveWorld.Bounds(3).Bottom*Unit;
            int[] sample=WaterGrain();
            using (var water=new Bitmap(width,height,PixelFormat.Format32bppArgb))
            {
                TerrainRows(water,(j,row)=>
                {
                    int y=top+j,center=spring ? SpringX : RiverCentre(y);
                    double v=(y-SpringY)/(double)SpringH;
                    for(int i=0;i<width;i++)
                    {
                        int x=i+left,d=Math.Abs(x-center);
                        double u=d/(double)SpringW;
                        int depth=spring ? (int)((1-Math.Sqrt(u*u+v*v))*SpringH) : 116-d;
                        if (depth< -34) { row[i]=0; continue; }
                        row[i]=WaterColour(x,y,depth,spring,sample);
                    }
                });
                g.DrawImageUnscaled(water,left,top);
            }
        }

        private static bool UnderDeck(int y,int margin)
        {
            foreach(int top in DiveWorld.Crossings)
                if (y>=top*Unit-margin && y<=(top+DiveWorld.BridgeRows)*Unit+margin) return true;
            return false;
        }

        // Capture only the silhouette of each fixed shore rock, before
        // planting reeds. Its cap can then thaw without repainting the river.
        private void BankStone(Graphics g,int id,int x,int bottom,int width,bool mirror)
        {
            Waterside(g,id,x,bottom,width,mirror);
            int height=width*BankSprites[id].Height/BankSprites[id].Width;
            using (var rock=new Bitmap(width,height,System.Drawing.Imaging.PixelFormat.Format32bppArgb))
            {
                using (var brush=Graphics.FromImage(rock))
                    Waterside(brush,id,width/2,height,width,mirror);
                SnowLedges(rock,x-width/2,bottom-height,Math.Max(2,height/4),DiveWorld.Bounds(3));
            }
        }

        private void RiverBanks(Graphics g)
        {
            Watercourse(g,false);
            var rng=new Random(511);
            for(int side=-1;side<=1;side+=2)
                for(int y=22;y<DiveWorld.Bounds(3).Bottom*Unit;y+=rng.Next(36,143))
                {
                    if (UnderDeck(y,52)) continue;
                    int lip=RiverCentre(y)+side*rng.Next(108,121);
                    int group=rng.Next(6);
                    if (group!=1) BankStone(g,group==0 || group==3 ? 0 : 2,lip,y,rng.Next(24,58),side==1);
                    if (group>=3 || group==1)
                        Waterside(g,group==5 ? 5 : 1,lip-side*6,y+6,rng.Next(26,52),side<0);
                    if (group==2 || group==4)
                        BankStone(g,2,lip-side*11,y+14,rng.Next(12,24),side<0);
                }
        }

        // A few broken reflections run on the actor clock. Never repaint
        // the terrain for them or draw over the mill and bridge decks.
        private static void Reflections(Graphics g,Rectangle visible,int cell,int tick)
        {
            bool spring=visible.IntersectsWith(new Rectangle(7,20,9,6));
            bool river=visible.Left<40 && visible.Right>32;
            if (!river && !spring) return;
            var state=g.Save();
            g.ScaleTransform(cell/(float)Unit,cell/(float)Unit);
            using (var pen=new Pen(Color.LightCyan,1.2f))
            {
                for(int i=spring ? -20 : visible.Top*4;i<(river ? visible.Bottom*4 : 0);i++)
                {
                    if (i>=0 && i<visible.Top*4) continue;
                    int hash=DiveWorld.Scatter(i+20,3,138);
                    int phase=(tick+(hash&127))&127;
                    if (phase>=86) continue;
                    int y=i<0 ? SpringY-69+hash%135 : i*16+phase/9;
                    if (i>=0 && (UnderDeck(y,40) || DiveWorld.Dock(35,y/Unit)>=0 || DiveWorld.Dock(36,y/Unit)>=0)) continue;
                    int x=i<0 ? SpringX-141+(hash>>9)%270 : RiverCentre(y)-74+(hash>>9)%130;
                    if (i<0 && ((x>SpringX-160 && x<SpringX-20 && y>SpringY-27) ||
                        (x>SpringX+62 && y<SpringY+20))) continue;
                    Glint(g,pen,x,y,phase,hash);
                }
            }
            g.Restore(state);
        }

        // Leave the footprint clear in front. The sheeting comes off once
        // the foundations are in, then only the fitter's tools remain.
        private bool Scaffold(Graphics g,Rectangle plot,int stage)
        {
            Bitmap art=Picture("renovation");
            if (art==null) return false;
            int width=plot.Width-8,height=width*9/20;
            int x=plot.Left+4,bottom=plot.Bottom+3;
            var state=g.Save();
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            if (stage==2)
            {
                x=plot.Right-103;
                Oval(g,Color.FromArgb(133,46,25,11),x-3,bottom-14,106,20);
                g.DrawImage(art,new Rectangle(x,bottom-48,98,48),new Rectangle(1174,350,312,115),GraphicsUnit.Pixel);
                g.DrawImage(art,new Rectangle(x+14,bottom-71,54,32),new Rectangle(1188,206,181,85),GraphicsUnit.Pixel);
            }
            else
            {
                Oval(g,Color.FromArgb(120,34,24,12),x,bottom-22,width,27);
                Rectangle src=new Rectangle(stage==0 ? 11 : 780,91,747,407);
                g.DrawImage(art,new Rectangle(x,bottom-height,width,height),src,GraphicsUnit.Pixel);
            }
            g.Restore(state);
            return true;
        }

        private static readonly Rectangle[] FestivalTrays={
            Rectangle.FromLTRB(20,34,748,274),Rectangle.FromLTRB(782,33,1518,274),
            Rectangle.FromLTRB(20,298,748,521),Rectangle.FromLTRB(781,286,1518,521)
        };

        private Bitmap Bazaar()
        {
            Bitmap art=Picture("bazaar");
            return art!=null && art.Width==1536 && art.Height==1024 ? art : null;
        }

        // The top rotates in plan. The near edge and short feet always face
        // the camera, even when the long axis runs up the street.
        private static void EndOn(Graphics g,Bitmap art,Rectangle src,int edge,Rectangle box,int turn,int rise)
        {
            int y=box.Bottom-rise;
            Point[] corners=turn==1 ?
                new[]{new Point(box.Right,box.Top),new Point(box.Right,y),new Point(box.Left,box.Top)} :
                new[]{new Point(box.Left,y),new Point(box.Left,box.Top),new Point(box.Right,y)};
            g.DrawImage(art,corners,Rectangle.FromLTRB(src.X,src.Y,src.Right,edge),GraphicsUnit.Pixel);
            if (rise!=0) NearEdge(g,art,src,edge,box,rise);
        }

        private static void NearEdge(Graphics g,Bitmap art,Rectangle src,int edge,Rectangle box,int rise)
        {
            int y=box.Bottom-rise;
            int end=src.Width/4;
            for (int half=0;half<2;half++)
                g.DrawImage(art,new Rectangle(box.X+half*box.Width/2,y-1,box.Width/2,rise+1),
                    new Rectangle(half==0 ? src.X : src.Right-end,edge-1,end,src.Bottom-edge+1),GraphicsUnit.Pixel);
        }

        // Stack three upright clumps along the trough. The stone sides run
        // underneath them, with the flowering tips above the far rim.
        private static void LongPlanter(Graphics g,Bitmap art,Rectangle src,Rectangle box,int turn)
        {
            int x=box.Left,y=box.Top;
            for (int side=0;side<2;side++)
                g.DrawImage(art,new Rectangle(x+side*50,y+9,6,99),
                    new Rectangle(side==0 ? 804 : 1475,811,21,113),GraphicsUnit.Pixel);
            for (int row=0;row<3;row++)
            {
                int clump=turn==1 ? row : 2-row;
                g.DrawImage(art,new Rectangle(x+5,y+row*32,46,44),
                    new Rectangle(851+clump*210,774,189,144),GraphicsUnit.Pixel);
            }
            NearEdge(g,art,src,925,box,15);
        }

        // Rows 1 and 2 face across the street. The lower row shows the same
        // troughs end-on with short front boards along the bottom edge.
        private static readonly Rectangle[] Troughs={
            new Rectangle(22,55,599,212),new Rectangle(634,55,599,212),
            new Rectangle(22,291,599,212),new Rectangle(634,291,599,212),
            new Rectangle(62,549,215,630),new Rectangle(368,549,215,630),
            new Rectangle(672,549,215,630),new Rectangle(978,549,215,630)
        };

        // The four backrests are drawn from above, never rotated onto their
        // sides. Coordinates are relative to the original two-square plot.
        private static readonly Rectangle[] TeaPieces={
            Rectangle.FromLTRB(58,60,455,447),Rectangle.FromLTRB(58,569,456,961),
            Rectangle.FromLTRB(623,69,894,427),Rectangle.FromLTRB(1154,69,1425,427),
            Rectangle.FromLTRB(633,574,904,938),Rectangle.FromLTRB(1128,641,1403,932)
        };

        private Bitmap TeaSheet()
        {
            Bitmap art=Picture("teahouse");
            return art!=null && art.Width==1536 && art.Height==1024 ? art : null;
        }

        // Town interiors have a wall face inside the edge of the lot.
        private float TeaScale { get { return floor>=7 ? 54f/Unit : 1f; } }

        private bool TeaGarden(Graphics g,int at,Rectangle plot,int turn)
        {
            Bitmap art=TeaSheet();
            if (art==null) return false;
            bool across=(turn&1)==0;
            bool snow=World.GrowingSeason==3 && (floor==3 || (floor==0 && (at==0 || !World.Covered(at))));
            float scale=TeaScale*Math.Min(plot.Width,plot.Height)/(2f*Unit);
            var state=g.Save();
            g.TranslateTransform(plot.X+plot.Width/2f,plot.Y+plot.Height/2f);
            g.ScaleTransform(scale,scale);
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            Color shade=Color.FromArgb(85,38,26,14);
            Oval(g,shade,-28,-12,56,45);
            if (across)
            {
                Oval(g,shade,-62,-8,36,34);
                Oval(g,shade,26,-8,36,34);
                DiningChair(g,new Rectangle(-63,-26,37,49),1,false);
                DiningChair(g,new Rectangle(26,-26,37,49),3,false);
            }
            else
            {
                Oval(g,shade,-18,-54,36,34);
                Oval(g,shade,-18,30,36,34);
                DiningChair(g,new Rectangle(-19,-69,38,51),2,false);
            }
            DrawTeaTop(g,art,turn,snow);
            if (!across) DiningChair(g,new Rectangle(-19,22,38,40),0,false);
            g.Restore(state);
            return true;
        }

        private void DrawTeaTop(Graphics g,Bitmap art,int turn,bool snow)
        {
            Bitmap fresh=Picture("kyoto-living");
            if (fresh!=null && !snow && fresh.Width==1254 && fresh.Height==1254)
            {
                g.DrawImage(fresh,new Rectangle(-30,-32,60,58),FurnitureViews[40,turn&3],GraphicsUnit.Pixel);
                return;
            }
            var top=g.Save();
            if (turn>=2) g.ScaleTransform(-1,1);
            g.DrawImage(art,new Rectangle(-30,-32,60,58),TeaPieces[snow ? 1 : 0],GraphicsUnit.Pixel);
            g.Restore(top);
        }

        private bool TeaSeat(int cell,ref int x,ref int y)
        {
            int at=World.At(World.Seated);
            if (World.Kind(at)==Booth && CafeSheet()!=null)
            {
                int turn=World.Turn(at);
                if (floor==8 && DiveWorld.Perimeter(World.Seated-1)) x+=cell*3/20;
                if (floor==8 && DiveWorld.Perimeter(World.Seated+1)) x-=cell*3/20;
                if (turn==1) x-=cell/12;
                if (turn==3) x+=cell/12;
                if (turn==2) y-=cell/4;
                return turn==2;
            }
            if (World.Kind(at)!=DiveWorld.TeaTable || TeaSheet()==null) return false;
            int face=World.S.Facing;
            TeaPosition(at,face,cell,ref x,ref y);
            return face==0;
        }

        private void TeaPosition(int at,int face,int cell,ref int x,ref int y)
        {
            float scale=TeaScale*cell/Unit;
            x=(DiveWorld.X(at)+1)*cell+(int)Math.Round((face==1 ? -45 : face==3 ? 45 : 0)*scale);
            y=(DiveWorld.Y(at)+1)*cell+(int)Math.Round((face==0 ? 55 : face==2 ? -27 : 16)*scale);
        }

        private void TeaChairBack(Graphics g,int cell)
        {
            int at=World.At(World.Seated);
            var state=g.Save();
            if (World.Kind(at)==Booth)
            {
                int x=DiveWorld.X(at)*cell,y=DiveWorld.Y(at)*cell;
                g.SetClip(new Rectangle(x,y+cell*31/100,2*cell,cell),CombineMode.Intersect);
                RoomPiece(g,at,Booth,new Rectangle(x,y,2*cell,cell),2);
                g.Restore(state);
                return;
            }
            g.TranslateTransform((DiveWorld.X(at)+1)*cell,(DiveWorld.Y(at)+1)*cell);
            float scale=TeaScale*cell/Unit;
            g.ScaleTransform(scale,scale);
            g.SetClip(new Rectangle(-19,34,38,28),CombineMode.Intersect);
            DiningChair(g,new Rectangle(-19,22,38,40),0,false);
            g.Restore(state);
        }

        private bool StreetFurniture(Graphics g,Rectangle plot,int turn,bool icon,bool bench)
        {
            Bitmap beds=bench ? null : Picture("troughs");
            if (beds!=null && (beds.Width!=1254 || beds.Height!=1254)) beds=null;
            if (!bench && beds==null && World.GrowingSeason==3) return false;
            Bitmap art=beds ?? Bazaar();
            if (art==null) return false;
            bool along=(turn&1)==0;
            int w=along ? 2*Unit : Unit,h=along ? Unit : 2*Unit;
            float scale=icon ? Math.Min(plot.Width,plot.Height)/(2f*Unit) : plot.Width/(float)w;
            var state=g.Save();
            g.TranslateTransform(plot.X+(plot.Width-w*scale)/2,plot.Y+(plot.Height-h*scale)/2);
            g.ScaleTransform(scale,scale);
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            Rectangle src=bench ? Rectangle.FromLTRB(25,810,742,1002) : Rectangle.FromLTRB(800,773,1501,1002);
            int depth=bench ? DoorHeight*5/7 : DoorHeight;
            var box=along ? new Rectangle(3,(Unit-depth)/2+4,122,depth)
                : new Rectangle((Unit-depth)/2,3,depth,122);
            Oval(g,Color.FromArgb(95,37,30,16),box.X,box.Y+box.Height/3,box.Width,box.Height*2/3+2);
            if (beds!=null)
            {
                if (turn>=2) { g.TranslateTransform(w,0); g.ScaleTransform(-1,1); }
                g.DrawImage(art,box,Troughs[(along ? 0 : 4)+World.GrowingSeason],GraphicsUnit.Pixel);
            }
            else if (along) g.DrawImage(art,box,src,GraphicsUnit.Pixel);
            else if (bench) EndOn(g,art,src,936,box,turn,9);
            else LongPlanter(g,art,src,box,turn);
            g.Restore(state);
            return true;
        }

        private bool MarketTable(Graphics g,bool tools,int width,int turn,bool left,bool right,string workshop=null)
        {
            Bitmap bench=tools ? Picture("renovation") : null;
            Bitmap bazaar=bench==null ? Bazaar() : null;
            Bitmap art=bench ?? bazaar ?? Picture("renovation");
            if (art==null) return false;
            Rectangle table=bazaar!=null ?
                (tools ? Rectangle.FromLTRB(20,546,748,764) : Rectangle.FromLTRB(786,545,1516,764)) :
                (tools ? Rectangle.FromLTRB(780,613,1522,959) : Rectangle.FromLTRB(11,599,750,959));
            var state=g.Save();
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            // Keep the front feet facing south. End-on views show the
            // working surface without rotating the legs onto their side.
            int rise=tools ? DoorHeight*3/10 : DoorHeight/5;
            // Five trays on a two-cell stand need less depth than the three-cell bench.
            int inset=bazaar!=null && !tools ? 12 : 0;
            if ((turn&1)!=0)
            {
                // Unwind RoomPiece's rotation for the footings. Only the tabletop turns.
                g.TranslateTransform(width/2,Unit/2);
                g.RotateTransform(-90*turn);
                g.TranslateTransform(-Unit/2,-width/2);
                bool north=turn==1 ? left : right,south=turn==1 ? right : left;
                int topEdge=north ? 0 : 2, bottomEdge=south ? width : width-rise;
                int lip=south ? 0 : rise;
                EndOn(g,art,table,bazaar!=null ? 718 : 840,
                    Rectangle.FromLTRB(inset,topEdge,Unit-inset,bottomEdge+lip),turn,lip);
                g.Restore(state);
                return true;
            }
            if (turn==2)
            {
                g.TranslateTransform(width,Unit);
                g.RotateTransform(180);
                bool swap=left; left=right; right=swap;
            }
            int a=table.Left+(left ? 55 : 0);
            int b=table.Right-(right ? 55 : 0);
            var src=Rectangle.FromLTRB(a,table.Top,b,table.Bottom);
            Oval(g,Color.FromArgb(79,39,23,9),3,Unit-inset-16,width-6,18);
            if (tools && bench!=null)
            {
                // Shorten the working plane, keep the full front rail and legs.
                var surface=workshop==null ? null : Picture(workshop=="neoni-craft-workbench" ? workshop : "neoni-repair-workbench");
                if (workshop!=null && surface!=null)
                {
                    // The original interior sprites only show the work surface.
                    // Stand it on the same rail and legs as the street bench.
                    var srcTop=workshop=="neoni-craft-workbench" ? Rectangle.FromLTRB(54,7,330,104) : Rectangle.FromLTRB(60,7,324,110);
                    DrawTrimmed(g,workshop,surface,new Rectangle(0,-21,width,44),srcTop);
                    DrawTrimmed(g,workshop,art,new Rectangle(0,23,width,41),Rectangle.FromLTRB(a,840,b,table.Bottom));
                }
                else
                {
                    g.DrawImage(art,new Rectangle(0,-18,width,43),Rectangle.FromLTRB(a,table.Top,b,840),GraphicsUnit.Pixel);
                    g.DrawImage(art,new Rectangle(0,25,width,39),Rectangle.FromLTRB(a,840,b,table.Bottom),GraphicsUnit.Pixel);
                }
            }
            else g.DrawImage(art,new Rectangle(0,inset-rise,width,Unit+rise-2*inset),src,GraphicsUnit.Pixel);
            g.Restore(state);
            return true;
        }

        private bool TimberDeck(Graphics g,int x,int y,int w,int h)
        {
            Bitmap art=Picture("verge");
            if (art==null) return false;
            GraphicsState state=g.Save();
            g.TranslateTransform(x-8,y+h);
            g.RotateTransform(-90);
            Box(g,Color.FromArgb(64,43,31),0,0,h,w+16);
            for(int i=0;i<16;i++)
            {
                int n=DiveWorld.Scatter(i,y,12);
                int u=i*17;
                g.DrawImage(art,new Rectangle(0,u,h,16),new Rectangle(822+n%68,468+n/31%25,220,12),GraphicsUnit.Pixel);
                Box(g,Color.FromArgb(74+n%54,83,44,16),0,u,h,16);
                Box(g,Color.FromArgb(98,238,193,116),3,u,h-6,1);
                for(int j=0;j<2;j++)
                {
                    int a=j==0 ? 17 : h-17;
                    Oval(g,Color.FromArgb(81,54,36),a,u+6,4,4);
                    Box(g,Color.Tan,a+1,u+6,2,1);
                }
            }
            g.Restore(state);
            return true;
        }

        // Turn the stack by exchanging positions. The faces stay upright
        // and each lid has the same projection as the tops of the posts.
        private static void Freight(Graphics g,Bitmap art,bool pair,int turn)
        {
            bool across=(turn&1)==0;
            for(int i=0;i<(pair ? 2 : 1);i++)
            {
                int along=pair ? 9+i*46 : 0;
                int x=32+(across ? along : 0),y=56+(across ? 0 : along);
                bool barrel=pair && i==(turn>=2 ? 0 : 1);
                int width=DoorHeight*(barrel ? 5 : 6)/7;
                int height=barrel ? DoorHeight*5/6 : width;
                int front=height*3/7;
                Oval(g,Color.FromArgb(84,36,24,12),x-width/2-4,y-24,width+12,29);
                Oval(g,Color.FromArgb(85,31,19,10),x-width/2,y-27,width+2,28);
                int left=barrel ? 433 : 41,span=barrel ? 292 : 391;
                g.DrawImage(art,new Rectangle(x-width/2,y-height,width,height-front),new Rectangle(left,84,span,271),GraphicsUnit.Pixel);
                g.DrawImage(art,new Rectangle(x-width/2,y-front,width,front),new Rectangle(left,355,span,98),GraphicsUnit.Pixel);
            }
        }

        private bool RailAt(int p)
        {
            string kind=World.Kind(p);
            return kind=="picket" || kind==DiveWorld.FarmGate || kind=="neoni-coop-fence-straight";
        }

        private static void Post(Graphics g,Bitmap art,int cx,int top)
        {
            Oval(g,Color.FromArgb(103,40,26,15),cx-12,top+38,27,12);
            g.DrawImage(art,new Rectangle(cx-10,top,20,47),new Rectangle(291,567,178,417),GraphicsUnit.Pixel);
        }

        private void TimberRail(Graphics g,Bitmap art,int at,int turn,int tiles)
        {
            bool west=RailAt(at-1),east=RailAt(at+tiles);
            bool north=RailAt(at-100),south=RailAt(at+tiles*100);
            bool side=(turn&1)!=0 || (tiles==1 && !west && !east && (north || south));
            if (side || tiles==1 && (north || south))
            {
                int end=side ? tiles*Unit : Unit;
                int start=north ? 0 : side ? 9 : 18;
                int finish=south ? end : side ? end-12 : 18;
                if (finish>start)
                {
                    Box(g,Color.FromArgb(78,46,32,17),26,start,17,finish-start);
                    GraphicsState state=g.Save();
                    g.TranslateTransform(38,start);
                    g.RotateTransform(90);
                    g.DrawImage(art,new Rectangle(0,0,finish-start,12),new Rectangle(914,190,475,43),GraphicsUnit.Pixel);
                    g.Restore(state);
                }
                if (side)
                {
                    if (!north || !south || tiles==2 || DiveWorld.Y(at)%2==0) Post(g,art,32,9);
                    if (tiles==2 && !south) Post(g,art,32,end-49);
                    return;
                }
            }
            int width=tiles*Unit;
            int left=west ? 0 : 10,right=width-(east ? 0 : 10);
            Oval(g,Color.FromArgb(84,37,31,17),0,41,width,18);
            g.DrawImage(art,new Rectangle(left,18,right-left,30),new Rectangle(914,188,475,169),GraphicsUnit.Pixel);
            if (tiles==1 && (north || south)) Post(g,art,32,10);
            else
            {
                if (!west) Post(g,art,10,10);
                else if (tiles==2 || DiveWorld.X(at)%2==0 && east) Post(g,art,0,10);
                if (!east) Post(g,art,width-10,10);
            }
        }
    }
}
