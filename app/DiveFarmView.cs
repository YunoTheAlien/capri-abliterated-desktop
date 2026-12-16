using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal sealed partial class DiveSession
    {
        // Shared pixel silhouettes with separate coat, bib, saddle and muzzle colours.
        private readonly Bitmap[,] pets=new Bitmap[3,2];
        private static readonly string[] Cat={
            "          #      #",
            "         #a#    #a#",
            "         #ap####pa#",
            "        #aaaaaabaaa#",
            "  ##    #bbaaaabaaab#",
            " #ba#   #aawkaaaakw#",
            " #a#   ##aagkawwkgwa#",
            " #a#  #aa#awwppwwa#",
            " #b###baaa#wwwwww#",
            "  #baabaaaa#crrc#",
            "   #aabaabbawwyw#",
            "   #aaaaabbbaww#",
            "   #babbbbabbb#",
            "    #bb##bb##b#",
            "    #ww##ww##w#",
            "     ##  ##  #"
        };
        private static readonly string[] Shepherd={
            "          ##      ##",
            "         #ba#    #ab#",
            "         #bpa####apb#",
            "         #bpaabbabpb#",
            "          #aabbbbaa#",
            "         #aaabbabaaa#",
            "         #awkbabakw#",
            "     #####aakbbbbka#",
            "    #bbbbbb#abkkba#",
            "   #abkkkkbb#bppb#",
            "  #aabbkkbbbacrrc#",
            " #ab#abbbbaaawyw#",
            "#ab# #aaaaaaaww#",
            "#b#  #aa#baabaa#",
            " #   #ab##ab##a#",
            "     #ww##ww##ww#",
            "      ##  ##  ##"
        };
        private Bitmap Pet(int type,int frame)
        {
            if (pets[type,frame]!=null) return pets[type,frame];
            string[] rows=type<2 ? Cat : Shepherd;
            int[] colors={0x291c27,0x454153,0x272635,0xfff3d8,0x151420,0xf59986,0x8ddd83,0xf9be49,0xc75339,0x568f93,0x794957};
            if (type==1) { colors[1]=0xf09a44; colors[2]=0xad512b; }
            if (type==2) { colors[1]=0xd99750; colors[2]=0x473133; }
            Bitmap image=new Bitmap(24,20);
            for (int y=0;y<rows.Length;y++)
                for (int x=0;x<rows[y].Length;x++)
                {
                    int ink="#abwkpgyrch".IndexOf(rows[y][x]);
                    if (ink<0) continue;
                    int lift=frame==1 && y>=rows.Length-3 && (x<8 || x>=13) ? 1 : 0;
                    image.SetPixel(x,19-rows.Length+y-lift,Color.FromArgb(colors[ink] | unchecked((int)0xff000000)));
                }
            return pets[type,frame]=image;
        }

        private static readonly Rectangle[] BarnArt={
            Rectangle.FromLTRB(4,9,758,677),Rectangle.FromLTRB(763,15,1536,589),
            Rectangle.FromLTRB(57,702,717,991),Rectangle.FromLTRB(803,632,1484,992)
        };

        private bool PasturePiece(Graphics g,string kind,Rectangle box,int turn,bool icon)
        {
            int id,height;
            switch (kind)
            {
                case DiveWorld.Coop: id=0; height=DoorHeight*3; break;
                case "neoni-henhouse-closed": id=0; height=Unit*2; break;
                case DiveWorld.Byre: id=1; height=DoorHeight*3+16; break;
                case DiveWorld.Hay: id=2; height=Unit-12; break;
                case DiveWorld.WaterTub: id=3; height=Unit-20; break;
                case DiveWorld.FarmGate: id=4; height=Unit; break;
                default: return false;
            }
            Bitmap art=Picture(id==4 ? "crossings" : "pasture");
            if (art==null) return false;
            Size size=World.Foot(kind,turn);
            int width=size.Width*Unit;
            if ((turn&1)!=0 && id<=2) height=size.Height*Unit+(id==2 ? 0 : 24);
            float scale=box.Width/(float)(icon ? Math.Max(width,height) : width);
            var saved=g.Save();
            g.TranslateTransform(box.X+box.Width/2f,icon ? box.Y+(box.Height+height*scale)/2f : box.Bottom);
            g.ScaleTransform(scale,scale);
            g.PixelOffsetMode=PixelOffsetMode.Half;
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            if (id==4)
            {
                // The spring gate leaves a full traversable tile between posts.
                g.TranslateTransform(0,-32);
                if ((turn&1)!=0) g.RotateTransform(90);
                g.DrawImage(art,new Rectangle(-32,-23,64,46),new Rectangle(914,190,475,43),GraphicsUnit.Pixel);
                for(int y=-19;y<=19;y+=9) Box(g,Color.FromArgb(145,55,34,17),-31,y,62,2);
                if (icon) g.DrawImage(art,new Rectangle(-29,-8,58,16),new Rectangle(914,188,475,169),GraphicsUnit.Pixel);
                Post(g,art,-29,-23);
                Post(g,art,29,-23);
            }
            else
            {
                if (!icon) Oval(g,Color.FromArgb(85,37,29,12),-width/2,-height/4-(id==3 ? 10 : 0),width,height/4+2);
                if (turn==2) g.ScaleTransform(-1,1);
                int lift=id==3 ? 10 : id==2 && (turn&1)==0 ? 5 : 0;
                if (id==2 && (turn&1)!=0)
                {
                    g.TranslateTransform(0,-height/2);
                    g.RotateTransform(90);
                    g.DrawImage(art,new Rectangle(-height/2,-width/2,height,width),BarnArt[id],GraphicsUnit.Pixel);
                }
                else g.DrawImage(art,new Rectangle(-width/2,-height-(icon ? 0 : lift),width,height),BarnArt[id],GraphicsUnit.Pixel);
            }
            g.Restore(saved);
            return true;
        }

        // Each row contains a standing, stepping and grazing pose. Keep the
        // centre of the body over the same patch of ground as the head dips.
        private static readonly Rectangle[] HerdArt={
            new Rectangle(76,13,396,316),new Rectangle(546,12,409,338),new Rectangle(1062,15,390,362),
            new Rectangle(102,373,345,287),new Rectangle(594,380,351,294),new Rectangle(1103,381,331,313),
            new Rectangle(131,696,275,266),new Rectangle(629,696,274,288),new Rectangle(1129,696,263,310),
            new Rectangle(98,9,298,314),new Rectangle(589,12,305,315),new Rectangle(1086,11,302,312),
            new Rectangle(87,345,331,312),new Rectangle(576,345,343,324),new Rectangle(1077,352,337,318),
            new Rectangle(109,692,297,304),new Rectangle(612,689,296,316),new Rectangle(1099,694,294,322)
        };

        private static int AnimalHeight(int type,int width)
        {
            return width*(type==DiveWorld.Rooster ? 10 : type==DiveWorld.Hen ? 9 : 8)/10;
        }

        // The herd uses large source sheets. Keep the finished poses at
        // walking and panel sizes so a camera pan only moves the sprites.
        private readonly Dictionary<int,Bitmap> herdPoses=new Dictionary<int,Bitmap>();

        private void ClearHerd()
        {
            foreach (var pose in herdPoses.Values) pose.Dispose();
            herdPoses.Clear();
        }

        internal void PetIcon(Graphics g,int type,int x,int feet,int width,int frame,bool left,int coat=0)
        {
            if (type>=3)
            {
                int row=type==DiveWorld.Rooster ? 3 : type==DiveWorld.Hen ? 2 : type-3+(coat==1 ? 4 : 0);
                int h=AnimalHeight(type,width);
                if (h<1) return;
                int index=row*3+frame;
                int key=width*36+index*2+(left ? 1 : 0);
                Bitmap pose;
                if (!herdPoses.TryGetValue(key,out pose))
                {
                    Bitmap art=Picture(row>=3 ? "flock" : "livestock");
                    if (art==null) return;
                    if (herdPoses.Count>=108) ClearHerd();
                    pose=new Bitmap(width,h,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                    using (var paint=Graphics.FromImage(pose))
                    {
                        paint.PixelOffsetMode=PixelOffsetMode.Half;
                        paint.InterpolationMode=InterpolationMode.HighQualityBicubic;
                        if (left) { paint.TranslateTransform(width,0); paint.ScaleTransform(-1,1); }
                        paint.DrawImage(art,new Rectangle(0,0,width,h),HerdArt[index],GraphicsUnit.Pixel);
                    }
                    herdPoses.Add(key,pose);
                }
                g.DrawImageUnscaled(pose,x-(left ? width-width/2 : width/2),feet-h);
                return;
            }
            GraphicsState state=g.Save();
            g.PixelOffsetMode=PixelOffsetMode.Half;
            g.TranslateTransform(x,feet);
            if (left) g.ScaleTransform(-1,1);
            g.InterpolationMode=InterpolationMode.NearestNeighbor;
            g.DrawImage(Pet(type,frame),new Rectangle(-width/2,-width*5/6,width,width*5/6));
            g.Restore(state);
        }

        // Weather is a live pass. Drops are anchored to world coordinates so
        // panning or zooming the camera doesn't drag a screen of rain along.
        private void Weather(Graphics g,Rectangle visible,int cell,int tick)
        {
            if (visible.IsEmpty || (floor!=0 && floor!=3) || World.Cloud==0) return;
            int cloud=World.Cloud;
            Box(g,Color.FromArgb(cloud*3/5,24,42,68),visible.X*cell,visible.Y*cell,visible.Width*cell,visible.Height*cell);
            if (!World.Raining) return;
            using (Pen mist=new Pen(Color.FromArgb(82,187,221,244),Math.Max(1,cell/70f)))
            using (Pen rain=new Pen(Color.FromArgb(145,211,238,255),Math.Max(1,cell/55f)))
            {
                for(int y=visible.Top;y<visible.Bottom;y++)
                    for(int x=visible.Left;x<visible.Right;x++)
                    {
                        int p=DiveWorld.Cell(floor,x,y);
                        if (World.Covered(p)) continue;
                        int hash=DiveWorld.Scatter(x,y,395);
                        int phase=(int)((uint)(tick+hash)%23);
                        float u=(x+.12f+((hash>>9)%75)/100f)*cell;
                        float v=(y+.24f+((hash>>3)%65)/100f)*cell;
                        if (phase<13)
                        {
                            float length=cell*(.14f+(hash%16)*.01f);
                            float fall=(phase-12)*cell*.15f;
                            if (floor==0 && (World.Covered(p-100) || World.Covered(p-200))) continue;
                            g.DrawLine((hash&1)==0 ? mist : rain,u-fall*.22f+length*.22f,v+fall-length,u-fall*.22f,v+fall);
                        }
                        else if (phase<19 && World.At(p)==0)
                        {
                            float r=(phase-12)*cell*.019f;
                            g.DrawEllipse(mist,u-r,v-r*.4f,r*2,r*.8f);
                        }
                    }
            }
        }

        // The leaf swings clear for either traveller. This is drawn after the
        // cached floor, so passing through a gate never invalidates the garden.
        private void PastureGates(Graphics g,Rectangle visible,int cell,bool compact)
        {
            Bitmap timber=Picture("crossings");
            if (timber==null) return;
            Point player=Shift(World.S.Player,World.Previous,cell);
            Point her=HerShift(cell);
            for(int y=visible.Top;y<visible.Bottom;y++)
                for(int x=visible.Left;x<visible.Right;x++)
                {
                    int p=DiveWorld.Cell(0,x,y);
                    if (World.Kind(p)!=DiveWorld.FarmGate) continue;
                    float distance=3;
                    if ((!compact || Opened) && World.Level==0)
                        distance=GateDistance(World.S.Player,player,x,y,cell);
                    if (DiveWorld.Z(World.S.Her)==0)
                        distance=Math.Min(distance,GateDistance(World.S.Her,her,x,y,cell));
                    var state=g.Save();
                    g.TranslateTransform((x+.5f)*cell,(y+.5f)*cell);
                    g.ScaleTransform(cell/(float)Unit,cell/(float)Unit);
                    if ((World.Turn(p)&1)!=0) g.RotateTransform(90);
                    g.TranslateTransform(-28,0);
                    g.RotateTransform(-88*Math.Max(0,Math.Min(1,(2-distance)*1.35f)));
                    g.DrawImage(timber,new Rectangle(0,-9,56,18),new Rectangle(914,188,475,169),GraphicsUnit.Pixel);
                    Box(g,Color.FromArgb(225,87,52,28),47,-10,6,21);
                    Box(g,Color.FromArgb(255,235,177,82),47,-6,6,5);
                    g.Restore(state);
                }
        }

        private static float GateDistance(int at,Point shift,int x,int y,int cell)
        {
            return Math.Abs(DiveWorld.X(at)+shift.X/(float)cell-x)+Math.Abs(DiveWorld.Y(at)+shift.Y/(float)cell-y);
        }

        private static int AnimalWidth(int type,int cell)
        {
            return cell*(type<2 ? 80 : type==2 ? 110 : type==3 ? 109 : type==4 ? 86 : type==5 ? 43 : 60)/100;
        }

        internal void AnimalPreview(Graphics g,int type,int coat,int x,int y,int cell)
        {
            int width=AnimalWidth(type,cell);
            PetIcon(g,type,x+cell/2,y+cell-(type>=3 ? (cell-AnimalHeight(type,width))/2 : 0),width,0,false,coat);
        }

        private void Farm(Graphics g,int cell,int tick,bool compact)
        {
            RectangleF clip=g.VisibleClipBounds;
            foreach (var a in World.Life.Animals)
            {
                int x=(DiveWorld.X(a.At)*2+1)*cell/2, y=(DiveWorld.Y(a.At)+1)*cell;
                int width=AnimalWidth(a.Type,cell);
                if (a.Type>=3) y-=(cell-AnimalHeight(a.Type,width))/2;
                if (a.Motion>0)
                {
                    int pixels=(int)Math.Round(cell*(a.Motion-World.LifeFraction)/9);
                    x+=(DiveWorld.X(a.From)-DiveWorld.X(a.At))*pixels;
                    y+=(DiveWorld.Y(a.From)-DiveWorld.Y(a.At))*pixels;
                }
                if (x+width<clip.Left || x-width>clip.Right || y+1<clip.Top || y-cell*2-20>clip.Bottom) continue;
                Oval(g,Color.FromArgb(90,Neon.Ground),x-width/3,y-cell/6,width*2/3,cell/6);
                bool happy=a.Loved>World.Life.Clock;
                int bob=(int)(Math.Abs(Math.Sin((tick+a.At)*.22))*(a.Motion>0 || happy ? cell/10 : cell/42));
                int pose=a.Motion>0 ? a.Motion/3%2 : a.Type>=3 && !happy && ((tick/9+a.Home)%11+11)%11<4 ? 2 : 0;
                PetIcon(g,a.Type,x,y-bob,width,pose,a.Left,a.Coat);
                if (happy && !compact) Label(g,"♥",Neon.Rose,x-19,y-AnimalHeight(a.Type,width)-20,38,18,15);
            }
        }
    }

    internal sealed partial class Companion
    {
        internal sealed partial class DiveWindow
        {
            private bool household;
            private int adopting=-1;

            private void LifeBar(Graphics g)
            {
                if (building || Busy) return;
                int y=TopBar+8;
                string label=adopting>=0 ? "Place "+DiveWorld.Breeds[adopting]+"    /    Esc cancel" :
                    "P   "+Brain.HerName+"    "+world.Life.Health+" HP    •    "+world.Activity;
                PanelAt(g,Color.FromArgb(218,Neon.Deep),12,y,306,31);
                TextAt(g,label,Neon.Cyan,18,y,294,31,14);
                if (world.Level==0 || world.Level==3)
                {
                    PanelAt(g,Color.FromArgb(218,Neon.Deep),322,y,125,31);
                    TextAt(g,"Day "+world.Life.Day+"   "+world.Sky,world.Raining ? Neon.Cyan : Neon.Amber,322,y,125,31,14);
                }
            }

            private void Household(Graphics g)
            {
                DiveLife life=world.Life;
                TextAt(g,Brain.HerName+"    /    Day "+life.Day,Neon.Cyan,-292,-164,360,32,22,false);
                TextAt(g,life.Health+"/10 HP    •    "+DiveWorld.Areas[DiveWorld.Z(s.Her)]+"    •    "+world.Activity,
                    Neon.White,-292,-128,410,26,15,false);
                PanelAt(g,Neon.Hover,127,-154,165,44);
                TextAt(g,life.Follow ? "C    Return home" : life.Health<10 ? "Healing at home" : "C    Follow me",
                    Neon.Cyan,127,-154,165,44,16);
                TextAt(g,"Home animals    /    "+s.Coins+" coins",Neon.Amber,-292,-93,584,25,16,false);
                for (int i=0;i<DiveWorld.Breeds.Length;i++)
                {
                    int x=-292+i*84, n=world.Owned(i);
                    bool full=n>=(i<3 ? 1 : 4);
                    PanelAt(g,Neon.Deep,x,-62,80,122);
                    session.PetIcon(g,i,x+40,-2,i==5 ? 41 : i==6 ? 54 : 66,0,false,world.NextCoat(i));
                    TextAt(g,i==2 ? "Shepherd" : DiveWorld.Breeds[i],Neon.White,x,0,80,25,13);
                    PanelAt(g,Neon.Hover,x+3,27,74,27);
                    TextAt(g,full ? "At home" : i<3 ? "Adopt" : "4 coins",full ? Neon.SheetDim : Neon.Cyan,x+3,27,74,27,14);
                }
                TextAt(g,"Eggs "+life.Eggs+"      Milk "+life.Milk+"      Wool "+life.Wool,
                    Neon.White,-292,68,230,35,15,false);
                int ready=world.ProduceReady;
                PanelAt(g,Neon.Hover,-56,68,174,35);
                TextAt(g,"F   Collect all ("+ready+")",ready>0 ? Neon.Cyan : Neon.SheetDim,-56,68,174,35,15);
                PanelAt(g,Neon.Hover,127,68,165,35);
                TextAt(g,"Sell    +"+world.FarmValue+" coins",Neon.Amber,127,68,165,35);
                TextAt(g,"Click an animal to feed it. Collect here or at the coop or shelter.",
                    Neon.White,-292,108,584,24,15,false);
                TextAt(g,"At home she waters, feeds, makes boards and plays.    P   Close",Neon.Cyan,-292,134,584,26,15,false);
            }

            private void FarmClick(int x,int y)
            {
                if (x>=127 && x<292 && y>=-154 && y< -110) { RequestCompany(); return; }
                if (x>=-56 && x<118 && y>=68 && y<103)
                {
                    if (world.ProduceReady>0) { world.CollectFarm(); SaveTown(); }
                    return;
                }
                if (x>=127 && x<292 && y>=68 && y<103)
                {
                    world.SellFarm(); household=false; ShowMessage(); SaveTown(); return;
                }
                if (y< -62 || y>=60 || x< -292 || x>=292) return;
                int type=(x+292)/84;
                household=false;
                if (world.Level!=0) { Notice("Return to Neoni House to settle an animal"); return; }
                if (world.Owned(type)>=(type<3 ? 1 : 4)) { Notice("Already settled in"); return; }
                if (type>=3 && s.Coins<4) { Notice("Need four coins"); return; }
                adopting=type;
                Notice(type<3 ? "Click an empty square at home" : "Click grass in your garden");
            }

            private void RequestCompany()
            {
                household=false;
                world.AskFollow(!world.Life.Follow);
                ShowMessage();
                SaveTown();
            }
        }
    }
}
