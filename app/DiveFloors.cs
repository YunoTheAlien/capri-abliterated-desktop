using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace CapriDesktop
{
    internal sealed partial class DiveSession
    {
        // The old sheets mirrored the same knot across each join. Make a small
        // library of individual boards so grain can run across build cells.
        private readonly Dictionary<int,Bitmap> floorParts=new Dictionary<int,Bitmap>();

        private static Bitmap BoardArt(int id,int width,int height,bool warm)
        {
            var rng=new Random(5017+id*157);
            int tint=rng.Next(-9,10);
            int red=(warm ? 159 : 118)+tint, green=(warm ? 85 : 88)+tint+rng.Next(-3,4);
            int blue=(warm ? 43 : 63)+tint/2+rng.Next(-3,4);
            double phase=rng.NextDouble()*6.28, bow=rng.NextDouble()*1.9-.95;
            double scale=1.35+rng.NextDouble()*1.1;
            int[] pixels=new int[width*height];
            double[] fibres=new double[height*4+40];
            for (int i=0;i<fibres.Length;i++) fibres[i]=rng.Next(-11,12);
            for (int x=0;x<width;x++)
            {
                double t=(double)x/width;
                double bend=bow*Math.Sin(t*5+phase)+.28*Math.Sin(x*.068+phase);
                double tone=3*Math.Sin(t*8+phase)+1.7*Math.Sin(x*.151+phase);
                for (int y=0;y<height;y++)
                {
                    double lane=y+bend+.66*Math.Sin(.041*x+.44*y+phase);
                    double pos=16+lane*3;
                    int i=(int)pos;
                    double fibre=fibres[i]+(fibres[i+1]-fibres[i])*(pos-i);
                    double grain=Math.Sin(lane*scale+.27*Math.Sin(.12*x+y));
                    double value=tone+.64*fibre+grain*4.4+2.8*Math.Sin(lane*.89+phase)+rng.Next(-3,4);
                    // A narrow bevel and contact line belong to the plank, never the grid.
                    if (y==0) value=value*.3-44;
                    else if (y==1) value+=14;
                    else if (y==height-1) value-=10;
                    if (x==0) value=value*.46-30;
                    else if (x==1) value+=9;
                    else if (x==width-1) value-=8;
                    int r=red+(int)value, g=green+(int)(value*.85), b=blue+(int)(value*.60);
                    pixels[y*width+x]=unchecked((int)0xff000000) | r<<16 | Math.Max(0,g)<<8 | Math.Max(0,b);
                }
            }
            Bitmap board=new Bitmap(width,height,PixelFormat.Format32bppPArgb);
            BitmapData data=board.LockBits(new Rectangle(0,0,width,height),ImageLockMode.WriteOnly,board.PixelFormat);
            try { Marshal.Copy(pixels,0,data.Scan0,pixels.Length); }
            finally { board.UnlockBits(data); }
            return board;
        }

        // Take one tile at a time from inside the original material. Discard
        // the atlas dividers and choose the face independently of its neighbours.
        private Bitmap TileArt(string kind,int variant,int size)
        {
            Bitmap sheet=Picture(kind);
            if (sheet==null) return null;
            int across=kind=="floor-sterile-tile" ? 10 : 8;
            int col=variant%4,row=variant/4;
            int x=col*sheet.Width/across+2,y=row*sheet.Height/across+2;
            var tile=new Bitmap(size,size,PixelFormat.Format32bppPArgb);
            using (Graphics g=Graphics.FromImage(tile))
            {
                g.PixelOffsetMode=PixelOffsetMode.Half;
                g.InterpolationMode=InterpolationMode.HighQualityBilinear;
                g.DrawImage(sheet,new Rectangle(0,0,size,size),new Rectangle(x,y,sheet.Width/across-4,sheet.Height/across-4),GraphicsUnit.Pixel);
                if (kind=="floor-steel-tile") Box(g,Color.FromArgb(134,155,155,153),0,0,size,size);
                Color line=Color.FromArgb(90,26,19,21);
                Box(g,line,0,0,size,1);
                Box(g,line,0,1,1,size-1);
                Box(g,Color.FromArgb(27,255,246,224),1,1,size-1,1);
            }
            return tile;
        }

        // Sample floors in map pixels so adjacent tiles and previews line up as the room grows.
        private void StoneFloor(Graphics g,bool slabs,int u,int v,Rectangle dest)
        {
            int key=slabs ? -2 : -1;
            Bitmap sample;
            if (!floorParts.TryGetValue(key,out sample))
            {
                int[] relief=slabs ? CutStones(30,24) : Paving();
                sample=new Bitmap(PavingSize,PavingSize,PixelFormat.Format32bppArgb);
                var bits=sample.LockBits(new Rectangle(Point.Empty,sample.Size),ImageLockMode.WriteOnly,sample.PixelFormat);
                int[] row=new int[PavingSize];
                try
                {
                    for(int y=0;y<PavingSize;y++)
                    {
                        for(int x=0;x<PavingSize;x++)
                        {
                            int rock=relief[y*PavingSize+x];
                            int tone=(rock>>16)+(DiveWorld.Scatter(x,y,34)&15)-8+(Noise(x,y,2)-128)/10;
                            int r=tone+(slabs ? 0 : 7),green=tone-3,blue=tone-(slabs ? 5 : 13)-(rock&7);
                            row[x]=unchecked((int)0xff000000)|(r<<16)|(green<<8)|blue;
                        }
                        Marshal.Copy(row,0,IntPtr.Add(bits.Scan0,y*bits.Stride),row.Length);
                    }
                }
                finally { sample.UnlockBits(bits); }
                floorParts.Add(key,sample);
            }
            using (var texture=new TextureBrush(sample,WrapMode.Tile))
            {
                texture.TranslateTransform(dest.X-u,dest.Y-v);
                g.FillRectangle(texture,dest);
            }
        }

        // One filtered copy per material. Map coordinates choose the source
        // phase, so partial redraws and adjoining build cells share the grain.
        private Bitmap KyotoTile(string sheet,int panel,int key,int size)
        {
            Bitmap tile;
            if (floorParts.TryGetValue(key,out tile)) return tile;
            Bitmap art=Picture(sheet);
            if (art==null || art.Width!=1536 || art.Height!=1024) return null;
            tile=new Bitmap(size,size,PixelFormat.Format32bppPArgb);
            try
            {
                using (Graphics brush=Graphics.FromImage(tile))
                {
                    brush.PixelOffsetMode=PixelOffsetMode.Half;
                    brush.InterpolationMode=InterpolationMode.HighQualityBicubic;
                    Rectangle sample=new Rectangle(panel%3*512+3,panel/3*512+3,506,506);
                    if (sheet=="kyoto-surfaces" && panel<2)
                    {
                        // Offset the end grain and nails on each course. Use
                        // the painted joints rather than the placement grid.
                        int[] cuts=panel==0 ? new[]{1,51,103,155,207,259,312,365,418,469,511} :
                            new[]{1,51,101,151,200,249,301,354,405,461,511};
                        for (int i=0;i<10;i++)
                        {
                            int y=i*size/10,h=(i+1)*size/10-y;
                            int shift=(i*97)%size;
                            for (int x=shift-size;x<size;x+=size)
                                brush.DrawImage(art,new Rectangle(x,y,size,h),
                                    new Rectangle(sample.X,cuts[i],sample.Width,cuts[i+1]-cuts[i]),GraphicsUnit.Pixel);
                        }
                    }
                    else brush.DrawImage(art,new Rectangle(0,0,size,size),sample,GraphicsUnit.Pixel);
                }
                floorParts.Add(key,tile);
                return tile;
            }
            catch { tile.Dispose(); throw; }
        }

        private bool KyotoFloor(Graphics g,string kind,int u,int v,Rectangle dest)
        {
            int panel;
            switch (kind)
            {
                case "wood-planks": panel=0; break;
                case "floor-wood-floor": panel=1; break;
                case "floor-slate-tile": panel=2; break;
                case "floor-sterile-tile": panel=3; break;
                case "floor-steel-tile": panel=4; break;
                case "flagstone": panel=5; break;
                default: return false;
            }
            int period=panel==4 ? Unit*2 : Unit*4;
            Bitmap tile=KyotoTile("kyoto-surfaces",panel,-100-panel,period);
            if (tile==null) return false;
            using (var brush=new TextureBrush(tile,WrapMode.Tile))
            {
                brush.TranslateTransform(dest.X-u,dest.Y-v);
                g.FillRectangle(brush,dest);
            }
            return true;
        }

        private bool KyotoPanel(Graphics g,int x,int y,int lift,bool window)
        {
            int panel=window ? 2 : floor==1 || floor==9 ? 5 :
                floor==7 || floor==19 ? 1 :
                floor==10 || floor==11 || floor==20 ? 3 :
                floor==2 || floor==8 || floor==18 ? 4 : 0;
            if (!window && panel>=3 && panel<=4 && (x/Unit)%3!=1) panel=0;
            Bitmap art=KyotoTile("kyoto-machiya",panel,-110-panel,128);
            if (art==null) return false;
            g.DrawImage(art,new Rectangle(x,y-lift,Unit,Unit+lift));
            return true;
        }

        private bool KyotoRug(Graphics g,Rectangle box,int panel)
        {
            Bitmap rug=KyotoTile("kyoto-rugs",panel,-120-panel,192);
            if (rug==null) return false;
            g.DrawImage(rug,box);
            return true;
        }

        private static readonly Rectangle[] KyotoShelves={
            new Rectangle(40,31,448,460),new Rectangle(531,32,472,458),new Rectangle(1063,19,430,471),
            new Rectangle(68,539,400,461),new Rectangle(636,529,263,473),new Rectangle(1138,527,271,475)
        };

        // The base stays on the occupied row. Use the existing headroom
        // check so a moved cabinet never covers a hanging or another fitting.
        private bool KyotoStorage(Graphics g,string kind,int at,Rectangle box,int width,int height,int turn)
        {
            int panel=kind=="neoni-low-bookshelf" ? 0 : kind=="neoni-grocery-pantry-shelf" ? 1 :
                kind=="neoni-medical-cabinet" ? 2 : kind=="neoni-parts-shelf" ? 3 :
                kind==DiveWorld.Pantry ? 4 : kind=="neoni-starter-refrigerator" ? 5 : -1;
            if (panel<0 || (turn&1)!=0 || height!=1) return false;
            Bitmap art=Picture("kyoto-cabinetry");
            if (art==null || art.Width!=1536 || art.Height!=1024) return false;
            bool front=World.S.Edges.ContainsKey(2*(at+100)) || World.Kind(at+100)=="wall";
            int max=box.Height+(!front && Headroom(at,width) ? box.Height*7/8 : 0);
            Rectangle source=KyotoShelves[panel];
            int h=Math.Min(max,box.Width*source.Height/source.Width);
            int w=Math.Min(box.Width,h*source.Width/source.Height+box.Width/5);
            Rectangle target=new Rectangle(box.X+(box.Width-w)/2,box.Bottom-h,w,h);
            var state=g.Save();
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            if (turn==2)
            {
                g.TranslateTransform(target.Left+target.Right,0);
                g.ScaleTransform(-1,1);
            }
            g.DrawImage(art,target,source,GraphicsUnit.Pixel);
            g.Restore(state);
            return true;
        }

        // The preview's material atlas supplies colour. The native road masks,
        // river profile, seasonal canopy and cave lighting still own geometry.
        private Bitmap KyotoGround(int material)
        {
            return KyotoTile("kyoto-terrain",material,-130-material,256);
        }

        private readonly Dictionary<int,int[]> groundSamples=new Dictionary<int,int[]>();
        private int[] KyotoSamples(int material)
        {
            int[] samples;
            if (groundSamples.TryGetValue(material,out samples)) return samples;
            Bitmap sheet=KyotoGround(material);
            if (sheet==null) return null;
            samples=new int[256*256];
            var data=sheet.LockBits(new Rectangle(Point.Empty,sheet.Size),ImageLockMode.ReadOnly,sheet.PixelFormat);
            try { Marshal.Copy(data.Scan0,samples,0,samples.Length); }
            finally { sheet.UnlockBits(data); }
            groundSamples.Add(material,samples);
            return samples;
        }

        // Draw into the coast's existing sand strip. Leave the arrival path,
        // two pier lanes, ferry and fishing edges at their saved positions.
        private void KyotoShore(Graphics g,int cell)
        {
            Bitmap strip;
            if (!floorParts.TryGetValue(-140,out strip))
            {
                Bitmap sand=KyotoGround(5);
                if (sand==null) return;
                strip=new Bitmap(30*Unit,6*Unit,PixelFormat.Format32bppPArgb);
                using (var layer=Graphics.FromImage(strip))
                {
                    layer.TranslateTransform(-Unit,-3*Unit);
                    DrawBeachStrip(layer,sand);
                }
                floorParts.Add(-140,strip);
            }
            g.DrawImage(strip,cell,3*cell,30*cell,6*cell);
        }

        private void DrawBeachStrip(Graphics g,Bitmap sand)
        {
            var state=g.Save();
            using (var ink=new ImageAttributes())
            {
                var fade=new ColorMatrix();
                fade.Matrix33=.42f;
                ink.SetColorMatrix(fade);
                for (int x=2;x<=29;x++)
                {
                    int top=(x>=5 && x<=26 ? 5 : 6)*Unit;
                    for (int y=top;y<9*Unit;y+=Unit)
                    {
                        if ((x==15 || x==16) && y>=8*Unit) continue;
                        g.DrawImage(sand,new Rectangle(x*Unit,y,Unit,Unit),
                            x%4*Unit,y%256,Unit,Unit,GraphicsUnit.Pixel,ink);
                    }
                }
            }
            foreach (int x in new[]{4,10,19,26}) KyotoGarden(g,2,x*Unit,5*Unit+8,Unit*3/2);
            foreach (int x in new[]{14,17}) KyotoGarden(g,3,x*Unit+Unit/2,5*Unit,Unit*2/3);
            g.Restore(state);
        }

        private static readonly Rectangle[] ShopCuts={
            new Rectangle(0,0,507,482),new Rectangle(509,0,518,482),new Rectangle(1028,23,508,459),
            new Rectangle(0,539,506,463),new Rectangle(508,509,514,493),new Rectangle(1025,509,511,493)
        };
        private static readonly int[] ShopLintels={345,368,372,875,866,864};
        private static readonly int[] ShopSills={459,459,459,976,976,976};

        private bool ShopFacade(Graphics g,int index,int room,Rectangle face)
        {
            // Keep the dedicated clinic, mill and civic silhouettes. Reserve
            // room beneath each split curtain for the full standing sprite.
            int panel=index==0 ? 0 : index==1 ? 4 : index==2 ? 3 : index==3 ? 1 :
                index==5 ? 2 : index==6 && room>=12 && room<16 ? room-12 : -1;
            if (panel<0) return false;
            Bitmap art=SnowSheet("kyoto-facades");
            if (art==null || art.Width!=1536 || art.Height!=1024) return false;
            DoorScale(g,art,ShopCuts[panel],ShopLintels[panel],ShopSills[panel],12,face);
            return true;
        }

        private static readonly Rectangle[] GardenCuts={
            new Rectangle(0,0,388,363),new Rectangle(394,0,377,363),new Rectangle(774,72,373,274),
            new Rectangle(1236,0,208,354),new Rectangle(18,411,355,270),new Rectangle(398,376,361,311),
            new Rectangle(788,389,337,294),new Rectangle(1234,355,212,343),new Rectangle(0,704,378,305),
            new Rectangle(398,707,354,301),new Rectangle(816,736,269,239),new Rectangle(1152,700,384,324)
        };

        private bool KyotoGarden(Graphics g,int panel,int x,int bottom,int width)
        {
            Bitmap art=Picture("kyoto-furnishings");
            if (art==null || art.Width!=1536 || art.Height!=1024) return false;
            Rectangle src=GardenCuts[panel];
            int height=width*src.Height/src.Width;
            g.DrawImage(art,new Rectangle(x-width/2,bottom-height,width,height),src,GraphicsUnit.Pixel);
            return true;
        }

        // Indexed by the in-game clockwise turn, starting with a south-facing
        // front. Several sheets put the right-facing profile in column two.
        private static readonly Rectangle[,] FurnitureViews={
            { Cut(34,40,353,330),Cut(1045,31,1173,331),Cut(643,45,964,330),Cut(429,31,559,331) },
            { Cut(49,368,335,655),Cut(1030,365,1178,656),Cut(663,368,944,655),Cut(420,365,572,656) },
            { Cut(26,690,358,919),Cut(1040,689,1186,920),Cut(640,690,968,919),Cut(419,689,566,920) },
            { Cut(73,948,312,1234),Cut(1036,948,1182,1234),Cut(684,948,920,1234),Cut(419,948,566,1234) },
            { Cut(18,63,370,289),Cut(1026,43,1163,298),Cut(631,63,981,289),Cut(430,43,568,298) },
            { Cut(74,365,315,613),Cut(1021,366,1166,613),Cut(680,366,914,613),Cut(423,365,568,613) },
            { Cut(27,706,362,872),Cut(1021,695,1171,878),Cut(633,706,968,872),Cut(422,695,573,878) },
            { Cut(25,944,326,1229),Cut(361,945,583,1228),Cut(642,982,940,1227),Cut(1003,945,1225,1228) },
            { Cut(85,28,239,296),Cut(1011,28,1178,296),Cut(702,28,867,296),Cut(390,28,558,296) },
            { Cut(13,371,310,597),Cut(1006,371,1173,597),Cut(633,371,937,597),Cut(396,371,564,597) },
            { Cut(53,639,268,923),Cut(1024,639,1167,923),Cut(678,639,893,923),Cut(403,639,545,923) },
            { Cut(9,953,315,1246),Cut(1025,953,1170,1246),Cut(625,953,942,1246),Cut(398,953,543,1246) },
            { Cut(17,58,310,278),Cut(1024,42,1169,278),Cut(633,58,933,278),Cut(397,42,543,278) },
            { Cut(9,380,307,591),Cut(1026,370,1166,591),Cut(633,380,935,591),Cut(402,370,542,591) },
            { Cut(77,636,237,920),Cut(1034,636,1161,920),Cut(703,636,864,920),Cut(406,636,547,920) },
            { Cut(29,951,285,1248),Cut(1033,951,1163,1248),Cut(652,951,912,1248),Cut(404,951,534,1248) },
            { Cut(14,105,312,279),Cut(425,65,544,279),Cut(634,106,939,278),Cut(1033,65,1152,279) },
            { Cut(3,384,320,597),Cut(415,372,543,596),Cut(630,385,940,596),Cut(1028,372,1157,596) },
            { Cut(13,673,309,910),Cut(403,673,536,910),Cut(641,673,928,909),Cut(1032,673,1166,910) },
            { Cut(88,981,237,1227),Cut(402,978,526,1227),Cut(714,982,862,1227),Cut(1041,978,1169,1227) },
            { Cut(7,53,380,297),Cut(427,50,587,297),Cut(638,53,1014,297),Cut(1063,50,1224,297) },
            { Cut(11,370,378,592),Cut(430,365,580,593),Cut(641,371,1012,593),Cut(1068,365,1217,593) },
            { Cut(8,651,373,890),Cut(426,651,592,891),Cut(639,657,1010,891),Cut(1044,651,1216,891) },
            { Cut(14,948,357,1233),Cut(432,948,588,1230),Cut(660,948,1003,1228),Cut(1051,948,1209,1231) },
            { Cut(50,38,284,290),Cut(414,42,542,292),Cut(675,53,911,290),Cut(1039,41,1167,292) },
            { Cut(55,355,277,601),Cut(407,364,552,601),Cut(683,356,901,601),Cut(1029,364,1175,601) },
            { Cut(65,654,266,925),Cut(1031,656,1167,924),Cut(692,656,891,924),Cut(412,654,547,924) },
            { Cut(31,1005,299,1217),Cut(1007,1001,1194,1217),Cut(659,1021,923,1217),Cut(384,1001,568,1217) },
            { Cut(47,40,308,279),Cut(396,38,573,279),Cut(659,41,917,277),Cut(1007,39,1173,279) },
            { Cut(85,330,272,618),Cut(1031,331,1168,617),Cut(692,337,879,617),Cut(408,330,547,617) },
            { Cut(83,675,274,909),Cut(403,675,545,909),Cut(692,675,882,910),Cut(1026,676,1169,910) },
            { Cut(32,980,323,1211),Cut(401,981,556,1211),Cut(640,979,931,1211),Cut(1013,980,1169,1211) },
            { Cut(29,52,362,348),Cut(432,29,548,348),Cut(641,53,978,348),Cut(1055,29,1174,348) },
            { Cut(66,389,325,670),Cut(432,387,563,670),Cut(689,390,945,669),Cut(1053,388,1180,668) },
            { Cut(34,713,354,907),Cut(427,708,569,909),Cut(650,713,972,907),Cut(1054,711,1196,909) },
            { Cut(99,952,274,1227),Cut(410,947,540,1226),Cut(762,949,872,1226),Cut(1060,949,1191,1227) },
            { Cut(38,31,346,311),Cut(1057,31,1182,311),Cut(661,31,966,310),Cut(436,31,561,311) },
            { Cut(36,342,348,621),Cut(1063,343,1177,620),Cut(661,342,966,620),Cut(441,343,556,620) },
            { Cut(35,655,348,915),Cut(1062,655,1182,915),Cut(662,655,966,915),Cut(436,655,555,914) },
            { Cut(39,954,345,1230),Cut(1065,955,1182,1230),Cut(663,954,963,1230),Cut(437,954,554,1230) },
            { Cut(25,50,305,283),Cut(375,51,565,283),Cut(649,49,931,283),Cut(1004,51,1192,283) },
            { Cut(11,390,319,576),Cut(381,388,560,576),Cut(633,391,945,576),Cut(1009,388,1189,576) },
            { Cut(59,645,268,929),Cut(1015,649,1191,925),Cut(686,654,883,929),Cut(377,648,555,925) },
            { Cut(34,974,286,1222),Cut(373,975,560,1222),Cut(657,975,921,1222),Cut(1009,974,1203,1222) },
            { Cut(35,55,347,260),Cut(424,51,558,260),Cut(645,56,958,259),Cut(1035,51,1168,260) },
            { Cut(37,327,338,537),Cut(404,327,569,532),Cut(648,327,950,535),Cut(1025,327,1189,535) },
            { Cut(97,588,295,973),Cut(438,588,533,973),Cut(697,588,893,972),Cut(1058,588,1152,973) },
            { Cut(65,1020,308,1204),Cut(421,1021,550,1204),Cut(679,1020,921,1204),Cut(1036,1019,1167,1204) },
        };

        private static Rectangle Cut(int x,int y,int right,int bottom)
        {
            return Rectangle.FromLTRB(x,y,right,bottom);
        }

        private static readonly string[] KyotoFurniture={
            "kyoto-angles","kyoto-lounge","kyoto-utility","kyoto-work",
            "kyoto-seating","kyoto-service","kyoto-sleep","kyoto-extras","kyoto-tech","kyoto-shop",
            "kyoto-living","kyoto-field"
        };
        private static int FurnitureRow(string kind)
        {
            switch (kind)
            {
                case "neoni-low-bookshelf": return 0;
                case "neoni-starter-stove": return 1;
                case "neoni-bedside-table": return 2;
                case "neoni-washing-machine": return 3;
                case "neoni-three-seat-sofa": case "neoni-corner-sofa": return 4;
                case "neoni-armchair": return 5;
                case "neoni-coffee-table": return 6;
                case "neoni-queen-bed": return 7;
                case "neoni-toilet": return 8;
                case "neoni-bathtub": return 9;
                case "neoni-bathroom-vanity": return 10;
                case "neoni-sink-counter": return 11;
                case DiveWorld.Desk: return 12;
                case DiveWorld.CounterTile: case "neoni-straight-counter": case "neoni-corner-counter": return 13;
                case "neoni-starter-refrigerator": return 14;
                case DiveWorld.Pantry: return 15;
                case "neoni-public-bench": return 16;
                case Booth: return 17;
                case "neoni-waiting-room-chairs": return 18;
                case "neoni-dining-chair": return 19;
                case TeaCounter: return 20;
                case "neoni-clinic-reception": return 21;
                case "work-table": case "neoni-craft-workbench": case "neoni-repair-workbench": return 22;
                case "fueled-smithy": return 23;
                case "neoni-single-bed": return 24;
                case "neoni-clinic-examination-bed": return 25;
                case "neoni-clothes-dryer": return 26;
                case "neoni-shower-tray": return 27;
                case "neoni-laundry-basket": return 28;
                case "neoni-kitchen-bin": return 29;
                case "neoni-bathroom-bin": return 30;
                case DiveWorld.Chest: return 31;
                case "neoni-television-north": case "neoni-television-east":
                case "neoni-television-south": case "neoni-television-west": return 32;
                case "neoni-3d-printer": return 33;
                case "neoni-soldering-station": return 34;
                case DiveWorld.Lamp: return 35;
                case "neoni-grocery-produce-display": return 36;
                case "neoni-grocery-pantry-shelf": return 37;
                case "neoni-parts-shelf": return 38;
                case "neoni-medical-cabinet": return 39;
                case DiveWorld.OfficeChair: return 42;
                case "neoni-trailing-houseplant": return 43;
                case "neoni-porch-planter": case "neoni-streetside-planter": return 44;
                case "neoni-fire-pit": return 45;
                case "neoni-streetlight": return 46;
                case "neoni-parcel": return 47;
                default: return -1;
            }
        }

        // The horizontal seam separates the top from the vertical face.
        // A longer footprint extends the top, never the legs or oven door.
        private static readonly int[] TopEdge={116,459,767,1026,0,0,811,0,0,497,759,1101,149,461,694,1017,
            0,0,0,0,146,445,778,0,0,0,706,0,0,0,0,0,0,0,0,0,97,406,710,1008};
        private static readonly int[] SideEdge={134,468,767,1026,0,0,817,0,0,499,759,1101,149,459,694,1017,
            0,0,0,0,146,445,778,0,0,0,706,0,0,0,0,0,0,0,0,0,97,406,710,1008};

        private static void ProjectFurniture(Graphics g,Bitmap art,int row,int turn,Rectangle box,int cell)
        {
            Rectangle src=FurnitureViews[row,turn];
            // The face is independent of the footprint depth.
            int seam=row<TopEdge.Length ? ((turn&1)==0 ? TopEdge : SideEdge)[row] : 0;
            if (seam==0 || cell==0 || box.Height<8)
            {
                g.DrawImage(art,box,src,GraphicsUnit.Pixel);
                return;
            }
            int rise=row==0 || row==14 || row==15 || row>=36 ? 84 : row==6 ? 22 : row==2 ? 31 : 40;
            int front=Math.Min(box.Height*3/4,Math.Max(1,cell*rise/Unit));
            int top=box.Height-front;
            // The faucet projects above the slab. The rim stays on the
            // same line as the stove and adjacent drawers.
            if (row==11 || row==10)
            {
                int extra=cell*(row==11 ? 19 : 13)/Unit;
                box.Y-=extra;
                top+=extra;
            }
            g.DrawImage(art,new Rectangle(box.Left,box.Top,box.Width,top),
                Rectangle.FromLTRB(src.Left,src.Top,src.Right,seam),GraphicsUnit.Pixel);
            g.DrawImage(art,new Rectangle(box.Left,box.Top+top,box.Width,front),
                Rectangle.FromLTRB(src.Left,seam,src.Right,src.Bottom),GraphicsUnit.Pixel);
        }

        private bool KyotoDisplay(Graphics g,int x,int y,bool counter)
        {
            if (floor<7 || floor>11) return false;
            if (!counter)
            {
                Bitmap stock=Picture("kyoto-shop");
                if (stock==null || stock.Width!=1254 || stock.Height!=1254) return false;
                int rack=floor==11 ? 39 : floor==9 ? 38 : floor==8 ? 37 : 36;
                g.DrawImage(stock,new Rectangle(x,y-46,2*Unit,Unit+46),FurnitureViews[rack,0],GraphicsUnit.Pixel);
                g.DrawImage(stock,new Rectangle(x+2*Unit,y-46,2*Unit,Unit+46),FurnitureViews[floor==7 ? 37 : rack,0],GraphicsUnit.Pixel);
                return true;
            }
            Bitmap service=Picture("kyoto-service");
            if (service==null || service.Width!=1254 || service.Height!=1254) return false;
            int row=floor==9 ? 22 : floor==11 ? 21 : 20;
            ProjectFurniture(g,service,row,0,new Rectangle(x,y-10,3*Unit,Unit+10),Unit);
            if (row!=22)
            {
                string[] goods=floor==7 ? new[]{"neoni-bread-basket","neoni-fruit-bowl","neoni-honey-jar"} :
                    floor==8 ? new[]{"neoni-teapot",DiveWorld.Biscuits,"neoni-cake-stand"} :
                    floor==10 ? new[]{DiveWorld.DeskPlant,"neoni-fruit-bowl",DiveWorld.DeskPlant} :
                    new[]{DiveWorld.Reading,"neoni-mortar",DiveWorld.DeskPlant};
                for (int i=0;i<3;i++)
                    TablePicture(g,goods[i],new Rectangle(x+i*Unit+4,y-25,56,56),0);
            }
            return true;
        }

        private static int JoinGroup(string kind)
        {
            if (kind==DiveWorld.CounterTile || kind=="neoni-corner-counter" || kind=="neoni-straight-counter") return 1;
            if (DiveWorld.Sofa(kind)) return 2;
            if (kind=="neoni-public-bench") return 3;
            if (kind==Booth) return 4;
            if (kind==TeaCounter || kind=="neoni-clinic-reception") return 5;
            if (kind=="neoni-craft-workbench" || kind=="neoni-repair-workbench" || kind=="work-table") return 6;
            return 0;
        }

        // The inside of the L is empty. Only edge neighbours can supply a
        // joint. The piece currently being moved cannot join its own ghost.
        private bool BenchLink(int tile,int step,int group,int moving)
        {
            int q=tile+step,anchor=World.At(q);
            return group!=0 && anchor!=0 && anchor!=moving && !World.CornerApproach(q) && JoinGroup(World.Kind(q))==group &&
                !World.S.Edges.ContainsKey(DiveWorld.Edge(tile,q));
        }

        private void KitchenRun(Graphics g,Bitmap art,string kind,Rectangle box,int at,int turn,int cell,int moving,Size size)
        {
            // A return continues the stone all the way to the next tile.
            // Draw drawers only where the slab has an exposed leading edge.
            bool corner=kind=="neoni-corner-counter";
            int elbowX=turn==1 || turn==2 ? 1 : 0, elbowY=turn>=2 ? 1 : 0;
            int face=cell*40/Unit;
            for (int y=0;y<size.Height;y++)
                for (int x=0;x<size.Width;x++)
                {
                    if (corner && x!=elbowX && y!=elbowY) continue;
                    int p=at+x+y*100;
                    int left=box.X+box.Width*x/size.Width, right=box.X+box.Width*(x+1)/size.Width;
                    int top=box.Y+y*cell,bottom=box.Bottom-(size.Height-1-y)*cell;
                    bool continues=y+1<size.Height && (!corner || x==elbowX);
                    if (!continues && y==size.Height-1) continues=BenchLink(p,100,1,moving);
                    int edge=continues ? top+cell : bottom-face;
                    Rectangle slab=Rectangle.FromLTRB(left,top,right,edge);
                    g.DrawImage(art,slab,Cut(52,388,265,424),GraphicsUnit.Pixel);
                    if (continues) continue;
                    int facing=corner ? (y==elbowY ? ((turn&1)==0 ? turn : (turn+3)&3) :
                        ((turn&1)==0 ? (turn+3)&3 : turn)) : turn;
                    Rectangle source=FurnitureViews[13,facing];
                    if ((facing&1)==0)
                    {
                        source.X+=source.Width/3;
                        source.Width/=3;
                    }
                    int seam=facing%2==0 ? 455 : 453;
                    g.DrawImage(art,Rectangle.FromLTRB(left,edge,right,bottom),
                        Rectangle.FromLTRB(source.Left,seam,source.Right,source.Bottom),GraphicsUnit.Pixel);
                }
        }

        private void Sectional(Graphics g,Bitmap art,Rectangle box,int at,int turn,int moving)
        {
            bool west=turn==0 || turn==3, north=turn<2;
            int x=west ? box.Left : box.Left+box.Width/2;
            int y=north ? box.Top : box.Top+box.Height/2;
            int run=at+(north ? 0 : 100),elbow=run+(west ? 0 : 1);
            int dy=north ? 100 : -100;
            bool extend=BenchLink(elbow+dy,dy,2,moving);
            bool left=west || BenchLink(run,-1,2,moving);
            bool right=!west || BenchLink(run+1,1,2,moving);
            Rectangle across=FurnitureViews[4,north ? 0 : 2];
            // Remove the middle cushion and clip armrests at both joints.
            int width=across.Width/3;
            int cut=across.Width/10;
            Rectangle start=new Rectangle(across.Left+(left ? cut : 0),across.Y,width-(left ? cut : 0),across.Height);
            Rectangle end=new Rectangle(across.Right-width,across.Y,width-(right ? cut : 0),across.Height);
            Rectangle side=FurnitureViews[4,west ? 3 : 1];
            int overlap=box.Height/5;
            int depth=box.Height/2;
            int legWidth=west ? box.Width/2 : box.Right-x;
            if (!north)
            {
                side.Y+=extend ? 36 : 6;
                side.Height=side.Height/2;
                g.DrawImage(art,new Rectangle(x,box.Top,legWidth,depth+overlap),side,GraphicsUnit.Pixel);
            }
            g.DrawImage(art,new Rectangle(box.X,y,box.Width/2,depth),start,GraphicsUnit.Pixel);
            g.DrawImage(art,new Rectangle(box.X+box.Width/2,y,box.Width-box.Width/2,depth),end,GraphicsUnit.Pixel);
            if (north)
            {
                int bottom=side.Bottom-(extend ? 87 : 0);
                side.Y+=side.Height/3;
                side.Height=bottom-side.Y;
                g.DrawImage(art,Rectangle.FromLTRB(x,y+depth-overlap,x+legWidth,box.Bottom),side,GraphicsUnit.Pixel);
            }
        }

        private void JoinedSeat(Graphics g,Bitmap art,int row,Rectangle box,int turn,int tile,int moving,int group,int span)
        {
            bool vertical=(turn&1)!=0;
            int step=vertical ? 100 : 1;
            int last=tile+(span-1)*step;
            bool first=BenchLink(tile,-step,group,moving),end=BenchLink(last,step,group,moving);
            Rectangle src=FurnitureViews[row,turn];
            int length=vertical ? src.Height : src.Width;
            int trim=length*(row==4 ? 11 : row==5 ? 17 : vertical ? 18 : 8)/100;
            int a=first ? trim : 0,b=end ? trim : 0;
            if (vertical && (row==16 || row==17))
            {
                // Cut through the projecting backrest to the slats.
                if (first) a=length*(row==16 ? 32 : 44)/100;
                if (end) b=length*34/100;
            }
            if (vertical) { src.Y+=a; src.Height-=a+b; }
            else { src.X+=a; src.Width-=a+b; }
            g.DrawImage(art,box,src,GraphicsUnit.Pixel);
            // Let a perpendicular branch meet the seat cushion, above the
            // legs. Keep the join inside the occupied pair of squares.
            if (vertical) return;
            for(int i=0;i<span;i++)
            {
                int p=tile+i;
                if (!BenchLink(p,100,group,moving) || (World.Turn(World.At(p+100))&1)==0) continue;
                int l=box.X+i*box.Width/span,r=box.X+(i+1)*box.Width/span;
                int y=box.Bottom-box.Height/3;
                Rectangle seat=FurnitureViews[row,turn];
                int level=row==17 ? 60 : row==16 ? 42 : 50;
                seat=new Rectangle(seat.X+seat.Width/3,seat.Y+seat.Height*level/100,seat.Width/3,seat.Height/9);
                g.DrawImage(art,Rectangle.FromLTRB(l,y,r,box.Bottom),seat,GraphicsUnit.Pixel);
            }
        }

        private bool KyotoPiece(Graphics g,string kind,Rectangle box,int turn,int at,int moving,int cell)
        {
            int row=FurnitureRow(kind);
            if (row<0) return false;
            Bitmap art=Picture(KyotoFurniture[row/4]);
            if (art==null || art.Width!=1254 || art.Height!=1254) return false;
            turn&=3;
            if (row==16) turn=(DiveWorld.BenchFacing(turn)+2)%4;
            if (row==42) turn=(turn+2)%4;
            if (row==32) turn=kind.EndsWith("south") ? 0 : kind.EndsWith("west") ? 1 : kind.EndsWith("north") ? 2 : 3;
            var state=g.Save();
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode=PixelOffsetMode.Half;
            try
            {
                if (cell==0)
                {
                    Rectangle frame=FurnitureViews[row,turn];
                    int width=Math.Min(box.Width,Math.Max(1,box.Height*frame.Width/frame.Height));
                    int height=Math.Min(box.Height,Math.Max(1,width*frame.Height/frame.Width));
                    g.DrawImage(art,new Rectangle(box.X+(box.Width-width)/2,box.Bottom-height,width,height),frame,GraphicsUnit.Pixel);
                    return true;
                }
                Size size=World.Foot(kind,row==32 ? 0 : turn);
                if (row==0 || row==14 || row==15 || (row>=36 && row<=39))
                {
                    // Keep freestanding stock racks level across aisles.
                    bool rack=row>=36 && row<=38;
                    int extra=!rack && Headroom(at,size.Width) ? cell*(row==0 ? 56 : 48)/Unit : 0;
                    box.Y-=extra;
                    box.Height+=extra;
                }
                else if (row==6 || row==2)
                {
                    int inset=cell/7;
                    box.Y+=inset;
                    box.Height-=inset;
                }
                else if (row==8 && (turn&1)==0) box.Inflate(-cell/8,0);
                else if (row==19 || row==29 || row==30 || row==35) box.Inflate(-cell/6,0);
                else if (row==28 || row==31 || row==34) box.Inflate(0,-cell/10);
                else if (row==42 || row==47) box.Inflate(-cell/9,0);
                else if (row==46) { box.Y-=cell; box.Height+=cell; }
                else if (row==32)
                {
                    if ((turn&1)!=0) box.Inflate(-cell/6,0);
                    else if (Headroom(at,2)) { box.Y-=cell/2; box.Height+=cell/2; }
                }
                if (row==13)
                {
                    KitchenRun(g,art,kind,box,at,turn,cell,moving,size);
                    return true;
                }
                if (kind=="neoni-corner-sofa")
                {
                    Sectional(g,art,box,at,turn,moving);
                    return true;
                }
                if (row==4 || row==5 || row==16 || row==17)
                {
                    JoinedSeat(g,art,row,box,turn,at,moving,JoinGroup(kind),Math.Max(size.Width,size.Height));
                    return true;
                }
                if (row==12 || row==20 || row==21 || row==22)
                {
                    // Clip the end trim only where the adjacent unit joins.
                    bool side=(turn&1)!=0;
                    int step=side ? 100 : 1;
                    int last=at+step*((side ? size.Height : size.Width)-1);
                    int trim=cell*(row==12 ? 3 : 10)/Unit;
                    int group=JoinGroup(kind);
                    int before=World.Joined(at,-step,turn,kind,moving) || BenchLink(at,-step,group,moving) ? trim : 0;
                    int after=World.Joined(last,step,turn,kind,moving) || BenchLink(last,step,group,moving) ? trim : 0;
                    if (before+after>0)
                    {
                        g.SetClip(box,CombineMode.Intersect);
                        if (side) { box.Y-=before; box.Height+=before+after; }
                        else { box.X-=before; box.Width+=before+after; }
                    }
                }
                ProjectFurniture(g,art,row,turn,box,cell);
                return true;
            }
            finally { g.Restore(state); }
        }

        internal bool FloorSurface(Graphics g,string kind,int u,int v,Rectangle dest)
        {
            if (KyotoFloor(g,kind,u,v,dest)) return true;
            int material;
            switch (kind)
            {
                case "cobblestone": case "flagstone":
                    StoneFloor(g,kind=="flagstone",u,v,dest);
                    return true;
                case "wood-planks": material=0; break;
                case "floor-wood-floor": material=1; break;
                case "floor-slate-tile": material=2; break;
                case "floor-steel-tile": material=3; break;
                case "floor-sterile-tile": material=4; break;
                default: return false;
            }
            bool wood=material<2;
            int height=material==0 ? 19 : material==1 ? 15 : material==4 ? 20 : 24;
            int right=u+dest.Width, bottom=v+dest.Height;
            for (int row=v/height;row*height<bottom;row++)
            {
                int top=row*height;
                int y=Math.Max(v,top),h=Math.Min(bottom,top+height)-y;
                int col=wood ? 0 : u/height;
                int left=wood ? -(DiveWorld.Scatter(row,material,105)%210) : col*height;
                while (left<right)
                {
                    int variant=DiveWorld.Scatter(col++,row,278+material)%(wood ? 64 : 16);
                    int key=material*64+variant;
                    int width=wood ? 158+DiveWorld.Scatter(variant,material,73)%132 : height;
                    if (left+width>u)
                    {
                        Bitmap part;
                        if (!floorParts.TryGetValue(key,out part))
                        {
                            part=wood ? BoardArt(key,width,height,material==1) : TileArt(kind,variant,height);
                            if (part==null) return false;
                            floorParts.Add(key,part);
                        }
                        int x=Math.Max(u,left),w=Math.Min(right,left+width)-x;
                        g.DrawImage(part,new Rectangle(dest.X+x-u,dest.Y+y-v,w,h),
                            new Rectangle(x-left,y-top,w,h),GraphicsUnit.Pixel);
                    }
                    left+=width;
                }
            }
            return true;
        }
    }
}
