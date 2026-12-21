using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal sealed partial class DiveSession
    {
        // Roof limits are in the source sheets, before perspective, mirroring
        // and door scaling. Leave facades, gables and open chimneys clear.
        private Bitmap SnowSheet(string key)
        {
            Bitmap art=Picture(key),snow;
            if (art==null || World.GrowingSeason!=3 || (floor!=0 && floor!=3)) return art;
            string name="winter/"+key;
            if (pictures.TryGetValue(name,out snow)) return snow;
            snow=art.Clone(new Rectangle(Point.Empty,art.Size),System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            try
            {
                switch(key)
                {
                    case "kyoto-facades":
                        int[] ridges={116,231,150,641,635,756};
                        for (int i=0;i<ridges.Length;i++) SnowBand(snow,ShopCuts[i],ridges[i],key,i);
                        break;
                    case Trades:
                    case Homes:
                        int[] eaves=key==Trades ? new[]{240,193,235,750,727,740} : new[]{225,228,220,725,728,727};
                        for (int i=0;i<eaves.Length;i++) SnowBand(snow,CottagePanel(i),eaves[i],key,i);
                        break;
                    case "cottages":
                        for (int i=0;i<CottageEaves.Length;i++)
                            SnowBand(snow,CottagePanel(i),CottageEaves[i],key,i);
                        break;
                    case "shopfronts":
                    case "rooftops":
                        int[] ends={391,408,391,848,857,857};
                        for (int i=0;i<ends.Length;i++) SnowBand(snow,Rooftops[i],ends[i],key,i);
                        break;
                    case "pasture":
                        for (int i=0;i<2;i++) SnowBand(snow,BarnArt[i],417,key,i);
                        break;
                    case "orchard":
                        SnowBand(snow,Orchard[0],299,key,0);
                        SnowBand(snow,Orchard[1],190,key,1);
                        break;
                    case "handcart":
                        // The open end of the canopy changes sides with the shafts.
                        SnowBand(snow,Rectangle.FromLTRB(69,152,302,313),313,key,0);
                        SnowBand(snow,Rectangle.FromLTRB(840,49,1041,230),230,key,1);
                        SnowBand(snow,Rectangle.FromLTRB(338,781,559,940),940,key,2);
                        SnowBand(snow,Rectangle.FromLTRB(841,955,1037,1163),1163,key,3);
                        break;
                    case "waterworks":
                        SnowBand(snow,Rectangle.FromLTRB(705,36,1184,364),356,key,0);
                        SnowBand(snow,Rectangle.FromLTRB(783,396,1146,456),450,key,0);
                        SnowBand(snow,Waterworks[1],935,key,1);
                        SnowBand(snow,Waterworks[2],287,key,2);
                        SnowBand(snow,Rectangle.FromLTRB(657,640,1099,901),880,key,3);
                        break;
                    case "adit":
                        SnowBand(snow,new Rectangle(Point.Empty,snow.Size),snow.Height*28/100,key,0);
                        break;
                    case "banks":
                        foreach (int i in new[] {0,2})
                            SnowBand(snow,BankSprites[i],BankSprites[i].Top+BankSprites[i].Height*2/3,key,i);
                        break;
                    case "field":
                        SnowBand(snow,new Rectangle(310,0,310,313),187,key,0);
                        break;
                }
                pictures.Add(name,snow);
                return snow;
            }
            catch { snow.Dispose(); throw; }
        }

        private static unsafe void SnowBand(Bitmap image,Rectangle area,int eave,string key,int index)
        {
            area=Rectangle.Intersect(area,new Rectangle(Point.Empty,image.Size));
            if (area.Width<=0 || area.Height<=0) return;
            var data=image.LockBits(area,System.Drawing.Imaging.ImageLockMode.ReadWrite,image.PixelFormat);
            bool rock=key=="banks" || key=="field" || key=="adit";
            bool glass=key=="orchard" && index==0;
            try
            {
                for(int x=area.Left;x<area.Right;x++)
                {
                    int top=-1;
                    for(int y=area.Top;y<Math.Min(area.Bottom,eave);y++)
                    {
                        byte* px=(byte*)data.Scan0+(y-area.Top)*data.Stride+4*(x-area.Left);
                        if (px[3]<115) continue;
                        if (top<0) top=y;
                        if (key==Trades && index==5 && x>=1391 && x<1461 && y<654) continue;
                        if (key==Homes && index==1 && x>=628 && x<906 && y>=72 && y<120) continue;
                        if (key=="cottages")
                        {
                            // The recessed gable, loft and vent stay under cover.
                            if (index==0 && y<248 && y>176+Math.Abs(x-263)*3/4) continue;
                            if (index==3 && y<753 && y>668+Math.Abs(x-264)) continue;
                            if (index==4 && y>=602 && y<660 && x>=708 && x<829) continue;
                        }
                        if (key=="shopfronts")
                        {
                            // Leave the shop dormers, vent and chimney mouth open.
                            if (index==0 && y<306 && y>244+Math.Min(Math.Abs(x-158),Math.Abs(x-356))*2/3) continue;
                            if (index==4 && y<766 && y>705+Math.Abs(x-754)*2/3) continue;
                            if (index==2 && x>=1361 && x<1418 && y<248) continue;
                        }
                        if (key=="rooftops" || key=="shopfronts")
                        {
                            if (index==2 && x>=1363 && x<1418 && y>=130 && y<237) continue;
                            if (index==1 && y<312 && y>223+Math.Abs(x-767)/2) continue;
                            if (index==5 && y<769 && y>686+Math.Abs(x-1266)/2) continue;
                            if (index==4 && y>778 && y<806) continue;
                        }
                        int light=(px[0]+2*px[1]+px[2])/4;
                        int fleck=DiveWorld.Scatter(x,y,102)&15;
                        int drift=Noise(x,y,6)-128+(Noise(x,y,4)-128)/2+fleck;
                        int mix=178+drift+Math.Min(45,light-90);
                        if (rock) mix=65+drift+light-100;
                        if (glass) mix-=95;
                        if (y-top<12+drift/14) mix=Math.Max(mix,225);
                        int snow=Math.Min(246,Math.Min(mix,(eave-y)*12+drift/2));
                        if (snow<=0) continue;
                        int value=Math.Min(229,148+light/3+fleck);
                        for (int c=0;c<3;c++)
                            px[c]=(byte)(px[c]+((value+22-11*c-px[c])*snow>>8));
                    }
                }
            }
            finally { image.UnlockBits(data); }
        }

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
            Bitmap art=id<=1 && !icon ? SnowSheet("pasture") : Picture(id==4 ? "crossings" : "pasture");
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

        private static readonly string[] PetSheets={"tuxedo","ginger","shepherd"};
        private static readonly Rectangle[] PetViews={
            new Rectangle(28,4,324,310),new Rectangle(116,318,154,336),new Rectangle(116,660,154,350)
        };

        // The shoulder stays at the same spot within a stride. Use a constant
        // crop per view so an extended paw never pushes the whole body up.
        private Bitmap PetPose(int type,int width,int row,int frame,bool left)
        {
            // Negative keys share the bounded herd cache without overlapping livestock.
            int key=~(width*72+type*24+row*8+frame*2+(left ? 1 : 0));
            Bitmap pose;
            if (herdPoses.TryGetValue(key,out pose)) return pose;
            Bitmap art=Picture(PetSheets[type]);
            if (art==null || art.Width!=1536 || art.Height!=1024) return null;
            var source=PetViews[row];
            source.X+=384*frame;
            int w=row==0 ? width : Math.Max(1,width/2);
            int h=Math.Max(1,row==0 ? width*5/6 : width);
            return CacheAnimal(key,art,source,w,h,left);
        }

        private Bitmap CacheAnimal(int key,Bitmap art,Rectangle source,int w,int h,bool left)
        {
            if (herdPoses.Count>=108) ClearHerd();
            var pose=new Bitmap(w,h,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            using (var paint=Graphics.FromImage(pose))
            {
                paint.PixelOffsetMode=PixelOffsetMode.Half;
                paint.InterpolationMode=InterpolationMode.HighQualityBicubic;
                if (left) { paint.TranslateTransform(w,0); paint.ScaleTransform(-1,1); }
                paint.DrawImage(art,new Rectangle(0,0,w,h),source,GraphicsUnit.Pixel);
            }
            herdPoses.Add(key,pose);
            return pose;
        }

        internal void PetIcon(Graphics g,int type,int x,int feet,int width,int frame,bool left,int coat=0,int rowView=0)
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
                    pose=CacheAnimal(key,art,HerdArt[index],width,h,left);
                }
                g.DrawImageUnscaled(pose,x-(left ? width-width/2 : width/2),feet-h);
                return;
            }
            Bitmap pet=PetPose(type,width,rowView,frame,left);
            if (pet!=null)
            {
                g.DrawImageUnscaled(pet,x-pet.Width/2,feet-pet.Height);
                return;
            }
            GraphicsState state=g.Save();
            g.PixelOffsetMode=PixelOffsetMode.Half;
            g.TranslateTransform(x,feet);
            if (left) g.ScaleTransform(-1,1);
            g.InterpolationMode=InterpolationMode.NearestNeighbor;
            g.DrawImage(Pet(type,frame&1),new Rectangle(-width/2,-width*5/6,width,width*5/6));
            g.Restore(state);
        }

        // Grade the foliage once on the visible copy. The master terrain,
        // crop sprites, indoor floors and live actors keep their original art.
        private unsafe void SeasonGround(Bitmap block,int left,int top,int size,int season)
        {
            var data=block.LockBits(new Rectangle(Point.Empty,block.Size),System.Drawing.Imaging.ImageLockMode.ReadWrite,block.PixelFormat);
            try
            {
                for (int j=0;j<block.Height;j+=size)
                    for (int i=0;i<block.Width;i+=size)
                    {
                        int at=DiveWorld.Cell(floor,left+i/size,top+j/size);
                        if (World.Covered(at) || World.S.Floors.ContainsKey(at) || DiveWorld.CropTile(World.Kind(at))) continue;
                        for (int y=j;y<j+size;y++)
                        {
                            byte* pixel=(byte*)data.Scan0+y*data.Stride+i*4;
                            for (int x=0;x<size;x++,pixel+=4)
                            {
                                int r=pixel[2],g=pixel[1],b=pixel[0];
                                // Feather the transition to ochre paths, wood and riverbanks.
                                int mix=Math.Min(256,Math.Min((g-r+17)*9,(g-b-19)*7));
                                if (mix<=0 || pixel[3]!=255) continue;
                                int red,green,blue;
                                if (season==0) { red=r-6; green=g+16; blue=b+12; }
                                else if (season==1) { red=r-22; green=g+2; blue=b+19; }
                                else if (season==2) { red=g*5/4+12; green=g*7/8+4; blue=b*2/3+13; }
                                else { int frost=g*3/4; red=frost+107; green=frost+121; blue=frost+134; }
                                pixel[2]=(byte)(r+(((Math.Max(0,Math.Min(255,red))-r)*mix)>>8));
                                pixel[1]=(byte)(g+(((Math.Min(255,green)-g)*mix)>>8));
                                pixel[0]=(byte)(b+(((Math.Min(255,blue)-b)*mix)>>8));
                            }
                        }
                    }
            }
            finally { block.UnlockBits(data); }
        }

        private void Drift(Graphics g,Rectangle visible,int cell,int tick,int season)
        {
            bool snow=season==3;
            Color shade=snow ? Color.White : season==0 ? Color.LightPink : Color.DarkOrange;
            using (var flecks=new SolidBrush(Color.FromArgb(200,shade)))
                for (int y=visible.Top-1;y<visible.Bottom;y++)
                    for (int x=visible.Left;x<visible.Right;x++)
                    {
                        int hash=DiveWorld.Scatter(x,y,297);
                        if (!snow && hash%10!=0) continue;
                        float phase=((uint)(tick+hash)%120)/120f;
                        float u=x+.5f+.34f*(float)Math.Sin(phase*6.28+hash%6);
                        float v=y+phase*2;
                        if (floor==0 && World.Covered(DiveWorld.Cell(floor,x,(int)v))) continue;
                        float radius=Math.Max(1,cell*(snow ? .027f : .045f))*(float)Math.Sin(phase*Math.PI);
                        g.FillEllipse(flecks,u*cell,v*cell,radius*2,radius*(snow ? 2 : 1));
                    }
        }

        // Weather is a live pass. Drops are anchored to world coordinates so
        // panning or zooming the camera doesn't drag a screen of rain along.
        private void Weather(Graphics g,Rectangle visible,int cell,int tick)
        {
            if (visible.IsEmpty || (floor!=0 && floor!=3)) return;
            int cloud=World.Cloud;
            int season=World.GrowingSeason;
            if (World.Snowing || (cloud<25 && (season==0 || season==2))) Drift(g,visible,cell,tick,season);
            if (cloud==0) return;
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
            PetIcon(g,type,x+cell/2,y+cell-(cell-AnimalHeight(type,width))/2,width,0,false,coat);
        }

        // One nine-tick step has two footfalls, a passing pose and a settled finish.
        private static readonly int[] Stride={0,0,2,2,3,3,2,2,1,1};

        private void WalkingPet(Graphics g,DiveAnimal a,int x,int centre,int cell,int tick,bool compact)
        {
            int width=AnimalWidth(a.Type,cell);
            bool happy=a.Loved>World.Life.Clock;
            bool turn=happy && a.Motion==0 && a.Attention!=0 && a.Attention!=a.At;
            int step=turn ? a.Attention-a.At : a.At-a.From;
            int row=step==-100 ? 2 : step==100 ? 1 : 0;
            bool left=turn ? step<0 : a.Left;
            int h=row==0 ? width*5/6 : width;
            int feet=centre+h/2;
            // Project the contact patch along the paws, excluding the tail.
            var state=g.Save();
            g.TranslateTransform(x,centre+(row==2 ? -width/16 : width/8));
            g.RotateTransform(row==0 ? (left ? -38 : 38) : 90);
            Oval(g,Color.FromArgb(92,Neon.Ground),-width/3,-width/7,2*width/3,2*width/7);
            g.Restore(state);
            int lift=happy && a.Motion==0 ? (int)(Math.Abs(Math.Sin((tick+a.At)*.22))*cell/20) : 0;
            PetIcon(g,a.Type,x,feet-lift,width,Stride[a.Motion],row==0 && left,0,row);
            if (happy && !compact) Label(g,"♥",Neon.Rose,x-19,feet-h-20,38,18,15);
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
                if (a.Type<3)
                {
                    WalkingPet(g,a,x,y-cell/2,cell,tick,compact);
                    continue;
                }
                Oval(g,Color.FromArgb(90,Neon.Ground),x-width/3,y-cell/6,width*2/3,cell/6);
                bool happy=a.Loved>World.Life.Clock;
                int bob=(int)(Math.Abs(Math.Sin((tick+a.At)*.22))*(a.Motion>0 || happy ? cell/10 : cell/42));
                int pose=a.Motion>0 ? a.Motion/3%2 : !happy && ((tick/9+a.Home)%11+11)%11<4 ? 2 : 0;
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
                {
                    int hour=world.Life.Clock%750;
                    PanelAt(g,Color.FromArgb(218,Neon.Deep),322,y,268,31);
                    TextAt(g,"L   "+DiveWorld.TownTime(hour)+"   ·   "+world.SeasonName+"   Day "+world.Life.Day+"   "+world.Sky,world.Cloud>=80 ? Neon.Cyan : Neon.Amber,322,y,268,31,14);
                    if (world.Appointment!="")
                    {
                        PanelAt(g,Color.FromArgb(218,Neon.Deep),322,y+33,Math.Min(433,Body.Width-328),26);
                        TextAt(g,world.Appointment,Neon.Cyan,322,y+33,Math.Min(433,Body.Width-328),26,13);
                    }
                    if (world.MarketTonight && hour>=DiveWorld.MarketStart-100 && hour<DiveWorld.MarketEnd)
                    {
                        PanelAt(g,Color.FromArgb(218,Neon.Deep),594,y,262,31);
                        TextAt(g,"M   Night market   ·   "+world.MarketTime,Neon.Amber,594,y,262,31,14);
                    }
                }
            }

            private void TownCalendar(Graphics g)
            {
                int today=world.Life.Day;
                TextAt(g,"Lantern Lane    ·    "+DiveWorld.TownTime(world.Life.Clock),Neon.White,-302,-166,408,35,23,false);
#if CHECKS
                if (roster)
                {
                    PanelAt(g,Neon.Rule,45,-166,142,35);
                    TextAt(g,"L   Calendar",Neon.Cyan,45,-166,142,35,16);
                    for (int i=0;i<DiveWorld.Jobs.Length;i++)
                    {
                        int left=i/8*309-303,top=i%8*31-117;
                        if (i%2==0) PanelAt(g,Neon.Deep,left,top,297,31);
                        TextAt(g,DiveWorld.NamesInTown[i],Neon.White,left+5,top,67,31,14,false);
                        TextAt(g,DiveWorld.Jobs[i],Neon.Amber,left+72,top,110,31,14,false);
                        TextAt(g,world.RosterStatus(i),Neon.Cyan,left+181,top,114,31,13,false);
                    }
                    TextAt(g,"Tidebell Beach     /     South pier, face down at the end and press F",Neon.White,-302,133,604,32,15);
                    return;
                }
#endif
                TextAt(g,"L   Close",Neon.Cyan,184,-164,118,33,16);
                for(int d=0;d<8;d++)
                {
                    int day=today+d,season=(day-1)/2%4;
                    int x=-302+d%4*152,y=-116+d/4*91;
                    bool date=day==world.Life.MeetDay && world.Appointment!="";
                    PanelAt(g,d==0 ? Neon.Rule : Neon.Deep,x,y,145,84);
                    TextAt(g,(d==0 ? "Today  " : DiveWorld.Seasons[season]+"  ")+day,Neon.White,x,y+3,145,24,16);
                    TextAt(g,day%2==0 ? "Fireworks" : world.Pavilion!=0 ? DiveWorld.Festivals[season] : "Open evening",Neon.Amber,x,y+28,145,23,14);
                    TextAt(g,date ? "15:00  "+DiveWorld.NamesInTown[world.Life.MeetWho] : DiveWorld.TownTime(DiveWorld.MarketStart),date ? Neon.Cyan : Neon.Faint,x,y+54,145,22,14);
                }
                TextAt(g,world.Appointment!="" ? world.Appointment : "Talk to a neighbour and choose Y to make plans.",Neon.Cyan,-302,76,604,32,16);
                string news="Evenings    "+DiveWorld.TownTime(DiveWorld.MarketStart)+"–"+DiveWorld.TownTime(DiveWorld.MarketEnd)+"   ·   Town time pauses while you read.";
                TextAt(g,news,Neon.White,-302,117,604,32,15);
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
