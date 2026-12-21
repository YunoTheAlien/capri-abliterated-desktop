using System.Numerics;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using BlockPlacer.Gameplay;
using BlockPlacer.Rendering;

namespace BlockPlacer.Workshop;

// The order is Valley.TownNames. Measurements are in the player's 256 units per block.
internal static class NeighbourModel
{
    internal record Outfit(uint Skin,uint Hair,uint Top,uint Trim,uint Legs,uint Boots,int Haircut,int Fit);
    static readonly Outfit[] street=[
        new(0xffcdac,0xffdac7,0xa4292e,0xffe6c6,0x44333b,0x982832,3,3), // Anna
        new(0xc8784c,0x422866,0x20243c,0x19c9e6,0xd58455,0x37334a,0,3),
        new(0xa8593a,0xffb345,0xc22b36,0xfab846,0x412c37,0x35252a,4,3),
        new(0xf4af7e,0xd95926,0x244932,0xffce42,0x743f2b,0x76462e,4,2),
        new(0xffcc9d,0xf9c782,0x9e1728,0xffe9cf,0x29232c,0xaf1c2a,2,2),
        new(0xe4a16d,0x493850,0xffeacb,0x32529c,0x253975,0x263552,0,0),
        new(0xffbd9f,0x9c2047,0xff2584,0x311a2c,0x2d2333,0x282033,0,2),
        new(0xffc7a2,0xf576ac,0xf0646a,0xffecc9,0xffe6cc,0xf0555d,1,3),
        new(0xffccac,0x2e2345,0x29a884,0xefffff,0x242e56,0x209672,0,1),
        new(0xe7a475,0x702d42,0x352636,0xec6b27,0xa4482b,0x633520,3,3),
        new(0xce774e,0x9e4325,0x9d1c28,0x2e1b28,0x342c3a,0x543429,0,0),
        new(0xffc28a,0x30345a,0xffc31c,0x2356c1,0x293755,0xf9bd29,3,3),
        new(0xffcfb2,0x24203d,0x212139,0x24dee4,0x282940,0x1895ac,1,2),
        new(0x9d5a39,0xded7df,0x302a3c,0xb17b3d,0x373341,0x55382e,0,0),
        new(0xe8a274,0xffe5d8,0xa4272a,0xffbb5f,0x362734,0x3c2b33,3,3),
        new(0xf2bd94,0x93aa83,0xd292b4,0x5b2548,0x452a40,0x553347,1,0)
    ];
    static readonly uint[] colours=[0xc63c50,0x2a9097,0xe68c2c,0x9652b7,0x3261b0,0x58ab75,0x963c26,0xfba2b0,
        0x392636,0xf9d09e,0x804d37,0xa02f67,0x6979cb,0x658047,0xedc642,0x203a52,0xbd7267,0x6a3441,0xead8ce,
        0xa2c8ce,0x624580,0x372d24,0x908176,0xd65522];
    static readonly uint[] skin=[0xffd5bb,0xfdb687,0xe89c68,0xb8724b,0x8e5037,0x693929];
    static readonly uint[] armour=[0xd2a675,0x905330,0xa5b7c8,0xf6c244,0x59dcd9];
    static uint Shade(uint c,float f){
        uint Channel(int n)=>(uint)Math.Min(255,((c>>n)&255)*f)<<n;
        return Channel(0)|Channel(8)|Channel(16);
    }
    internal static Outfit Style(int look){
        var outfit=street[look%16];
        if(look<Tenant.Generated)return outfit;
        int n=(look-Tenant.Generated)/16;
        int Next(int radix){int v=n%radix;n/=radix;return v;}
        uint hair=colours[Next(24)],top=colours[Next(24)],tone=skin[Next(6)];
        int cut=Next(5),fit=Next(4);
        return new(tone,hair,top,colours[(look%16+look/16%24+7)%24],Shade(colours[(look/13)%24],.61f),Shade(top,.7f),cut,fit);
    }
    static readonly Dictionary<(int,long,bool),GeometryModel3D> cache=[];
    // Roster rows and the map must not instantiate a 3D viewport for each name.
    internal static Image Marker(Tenant person,int size,int facing){
        var o=Style(person.Look);
        var pixels=new uint[18*32];
        void Rect(int x,int y,int w,int h,uint color){
            for(int j=y;j<y+h;j++)for(int i=x;i<x+w;i++)pixels[j*18+i]=color|0xff000000;
        }
        bool side=facing>=2;
        int centre=facing==2?7:facing==3?11:9;
        Rect(4,2,10,7+2*o.Haircut,o.Hair);Rect(6,1,6,2,o.Hair);
        if(facing!=1){
            Rect(centre-4,5,8,5,o.Skin);
            foreach(int s in new[]{-1,1})if(!side || s==(facing==2?-1:1))Rect(centre+s*2,6,1,2,0x231925);
        }
        Rect(5,10,8,9,person.Armour[1]>=0?armour[person.Armour[1]]:o.Top);
        Rect(5,16,8,1,o.Trim);
        foreach(int s in new[]{-1,1}){
            Rect(8+s*5,11,2,9,o.Skin);Rect(8+s*5,10,2,4,o.Top);
            Rect(7+s*2,18,4,10,o.Legs);Rect(7+s*2,27,4,4,o.Boots);
        }
        var source=BitmapSource.Create(18,32,96,96,PixelFormats.Bgra32,null,pixels,72);
        source.Freeze();var icon=new Image{Source=source,Width=size,Height=size,IsHitTestVisible=false};
        RenderOptions.SetBitmapScalingMode(icon,BitmapScalingMode.NearestNeighbor);return icon;
    }
    internal static long Gear(Tenant t){
        long code=t.Dye;
        foreach(int index in t.Armour)code=code*6+index+1;
        return code;
    }
    internal static GeometryModel3D Mesh(Tenant t,bool small=false){
        var key=(t.Look,Gear(t),small);
        if(cache.TryGetValue(key,out var model))return model;
        if(cache.Count>=36)cache.Remove(cache.Keys.First());
        return cache[key]=ExplorerModel.Bake(Parts(t),false,small:small)[""];
    }
    internal static List<Explorer.Box> Parts(Tenant t){
        int kind=t.Look%16;
        var o=Style(t.Look);
        var gear=t.Armour;
        uint Metal(int i,uint fallback)=>gear[i]<0?fallback:armour[gear[i]];
        uint hair=o.Hair,skinTone=o.Skin,trim=o.Trim;
        bool helm=gear[0]>=0,coat=gear[1]>=0;
        var hidden=new HashSet<string>{"drake_head","padded_tunic","trail_trousers","trail_boots"};
        string[] slots=["trail_helm","padded_tunic","trail_bracers","trail_gloves","trail_trousers","trail_boots","trail_pack","trail_scarf"];
        foreach(int slot in new[]{0,2,3,6,7})if(gear[slot]<0)hidden.Add(slots[slot]);
        if(kind is not (0 or 3 or 5 or 7 or 8 or 14))hidden.Add("fox_ears");
        if(kind is not (0 or 5 or 8 or 11 or 14))hidden.Add("fox_tail");
        var parts=new List<Explorer.Box>();
        foreach(var b in Explorer.Build(hidden)){
            uint c=b.Colour;
            float light=.48f+((c>>16)&255)/182f;
            if(b.Layer=="adventurer_hair")c=Shade(hair,light);
            else if(b.Layer=="fox_ears")c=c==0xf5ba93?skinTone:Shade(hair,light);
            else if(b.Layer=="fox_tail")c=Metal(9,c==0xfad097?0xffead5:kind==0?0xfd812b:hair);
            else if(b.Layer==""){
                if(b.Joint=="neck")c=c switch{0xf6b783=>skinTone,0xc28456 or 0xe49c6c=>Shade(skinTone,.81f),
                    0x482213=>Shade(hair,.58f),0x492518=>Shade(trim,.62f),_=>c};
                else if(b.Joint.EndsWith("Elbow") || b.Joint.EndsWith("Shoulder"))c=skinTone;
                else continue;
            }else if(Array.IndexOf(slots,b.Layer) is int index && index>=0 && index<6)
                c=Shade(Metal(index,c),light*.83f);
            parts.Add(b with{Colour=c});
        }
        var rig=Explorer.JointTransforms();
        void B(string bone,float x,float y,float z,float w,float h,float d,uint colour,float angle=0,BlockShape shape=BlockShape.Box){
            var pose=Matrix4x4.CreateRotationZ(angle*MathF.PI/180)*Matrix4x4.CreateTranslation(new Vector3(x,Explorer.Height-y,z)/Explorer.Units)
                *rig[bone];
            parts.Add(new(bone,"wardrobe",pose,new Vector3(w,h,d)/Explorer.Units,colour,shape));
        }
        const string head="neck",body="spine",hips="anchor";
        bool robe=kind is 0 or 7 or 14 or 15,open=kind is 5 or 10;
        uint top=t.Dye switch{1=>0xA96035,2=>0x9FA6B5,3=>0x617D3D,_=>Metal(1,o.Top)};
        uint bottom=Metal(4,o.Legs),shoes=Metal(5,o.Boots);
        B(body,0,151,0,88,56,48,coat?top:skinTone);
        B(body,0,186,0,78,40,47,top);
        B(body,0,212,0,70,37,44,coat || robe || kind is 1 or 12 or 13?Shade(top,.85f):skinTone);
        B(hips,0,240,0,88,40,57,bottom);
        B(hips,0,227,0,92,12,60,robe?trim:0x493139);
        B(hips,0,227,32,19,15,7,0xf0b657);
        B(hips,0,227,36,11,8,2,top);
        B(head,0,99,40,12,3,2,Shade(skinTone,.64f));
        for(int s=-1;s<=1;s+=2){
            string side=s>0?"left":"right",arm=side+"Shoulder",leg=side+"Hip",calf=side+"Knee";
            if(!helm){
                if(kind is 11 or 8){
                    B(head,s*59,38,7,30,34,41,hair,37*s);
                    B(head,s*73,56,5,26,38,36,Shade(hair,1.3f),14*s);
                    if(kind==11 && s==1)for(int i=0;i<4;i++)B(head,i*7,16+9*i,55,18,18,12,0xffead5,25);
                }
                if(o.Haircut!=0){
                    int len=o.Haircut switch{1=>55,2=>77,3=>129,_=>169};
                    for(int i=0;i<5;i++){
                        float x=s*(i*14+8+(o.Haircut==2?35:0));
                        B(head,x,84+len*.35f,-47-i%2*4,17,len-i*4,24,Shade(hair,.7f+.07f*i),-s*(4+i));
                        B(head,x+s*7,83+len*.8f-i*2,-51,13,22,18,Shade(hair,.93f),s*13);
                    }
                    B(head,s*47,86,33,12,53,18,hair,s*8);
                }
                if(kind is 6 or 15){
                    for(int i=0;i<4;i++)B(head,s*(43+6*i),21-i*10,8,16-i*3,15,14-i*2,Metal(8,0x71304e),s*15);
                }
                if(kind is 3 or 7 or 14 || o.Haircut==2){
                    for(int i=0;i<5;i++)B(head,49*s+10*MathF.Sin(i*1.257f),48+10*MathF.Cos(i*1.257f),41,9,10,9,trim);
                    B(head,49*s,48,46,9,9,6,0xfaa224);
                }
            }
            float depth=o.Fit*8+(coat?6:1);
            uint cloth=open && !coat?skinTone:top;
            B(body,19*s,164,23,39,44,13+depth,cloth,0,BlockShape.Chamfer);
            B(body,19*s,183,25,39,8,11+depth,Shade(top,.72f));
            B(body,32*s,145,26,10,43,9,top,12*s);
            if(coat || robe || kind is 1 or 4 or 6 or 11 or 12){
                B(body,19*s,165,31+depth/2,36,5,3,trim,16*s);
                B(body,19*s,177,31+depth/2,32,3,3,Shade(trim,.89f),16*s);
            }
            if(open || robe || kind is 9 or 11 or 13 || coat){
                B(body,36*s,164,17,17,77,32,top);
                B(body,31*s,142,36,11,45,6,trim,-19*s);
            }
            uint sleeve=coat?top:kind switch{1=>0xe3d6fd,3 or 4=>0xffe6ce,9=>0x414130,11=>trim,_=>top};
            if(coat || robe || kind is 1 or 3 or 4 or 9 or 10 or 11){
                int len=robe?78:kind==4?28:51;
                B(arm,s*59,159,0,40,len,48,sleeve);
                B(arm,s*59,155+len/2,0,43,8,51,trim);
                B(arm,s*59,162+len/2,0,42,6,50,Shade(sleeve,.62f));
            }
            if(gear[3]<0)for(int j=-1;j<=1;j++)B(side+"Elbow",s*59+j*9,292,9,8,12,18,skinTone);
            int length=robe?50:kind==5?63:kind==1?9:30;
            if(!coat){
                if(kind is 0 or 7 or 14){
                    for(int k=0;k<5;k++)B(hips,28*s+MathF.Sin(k*1.257f)*8,263+MathF.Cos(k*1.257f)*8,33,7,7,4,trim);
                    B(hips,s*28,263,36,6,6,3,0xffbf45);
                    B(body,s*14,201,27,42,6,5,trim,-31*s);
                }
                if(kind is 3 or 9 or 13){
                    B(hips,39*s,243,29,25,30,16,0x67371d);
                    B(hips,39*s,234,37,27,12,6,0x986539);
                    B(hips,39*s,239,41,7,7,4,0xe7b657);
                }
                if(kind is 2 or 4 or 6 or 14)for(int j=0;j<3;j++)
                    B(body,0,158+9*j,34+depth/2,18,3,3,trim,26*s);
                if(kind==13)B(body,3,173,39,14,106,5,0x583929,-38);
                if(kind==10)for(int j=0;j<3;j++)B(body,s*37,155+16*j,35,17,6,4,trim,s*38);
                if(kind is 5 or 11)for(int j=0;j<2;j++)B(leg,s*23,236+length+j*8,27,39,4,3,0xf5ebd7,s*7);
                if(kind is 0 or 1 or 3 or 9 or 15){
                    B(side+"Elbow",s*59,215,0,40,47,45,sleeve);
                    B(side+"Elbow",s*59,234,0,43,9,48,trim);
                }
            }
            bool tights=gear[4]>=0 || kind is 0 or 2 or 4 or 6 or 10 or 13 or 14 or 15;
            uint legColour=tights?kind is 0 or 14 && gear[4]<0?0x42303c:bottom:skinTone;
            B(leg,s*23,285,0,39,85,42,legColour);
            B(calf,s*23,370,0,34,98,37,kind==4 && gear[4]<0?skinTone:legColour);
            B(leg,s*23,249+length*.5f,0,44,length,51,robe?top:bottom);
            B(leg,s*23,249+length,0,45,6,52,trim);
            if(robe)B(hips,40*s,265,14,16,79,32,top,s*10);
            if(kind is 2 or 6 or 9)B(leg,s*23,295,0,41,7,44,trim);
            if(gear[4]>=0)B(calf,s*23,333,18,38,33,17,Shade(bottom,1.2f),0,BlockShape.Chamfer);
            int boot=gear[5]>=0?88:kind is 0 or 2 or 6 or 9 or 10 or 13?59:27;
            B(calf,s*23,422-boot*.5f,0,42,boot,48,shoes);
            B(calf,s*23,423-boot,0,45,7,51,Shade(shoes,1.25f));
            B(calf,s*23,424,11,44,32,68,shoes);
            B(calf,s*23,440,13,46,12,75,Shade(shoes,.55f));
            for(int i=0;i<3;i++)B(calf,s*23,413-7*i,25,23,3,5,trim,s*9);
            if(kind==15)for(int i=0;i<9;i++){
                B(body,s*(49+i*11),144-i*3,-36-i*4,14,51-i*4,10,Metal(10,0x77345b),s*(22-i*6));
                B(body,s*(49+i*11),119-i,-36-i*4,16,7,12,Metal(10,0xc979a9));
            }
        }
        if(kind is 1 or 2 or 3 or 7 or 9 or 12 or 15){
            for(int i=0;i<17;i++){
                float a=i*.19f,w=kind is 1 or 12?24:kind is 2 or 9?17:10;
                uint stripe=kind==9?0x867349u:kind==12?0x31304du:hair;
                B(hips,77*MathF.Sin(a*.67f),247+70*MathF.Sin(a),-34-i*6,w,w+5,16,
                    Metal(9,i%4<2 && kind is 2 or 9?0xffda8c:stripe),i*10);
            }
            if(kind is 1 or 12)foreach(int s in new[]{-1,1})B(hips,69+s*14,239,-136,18,39,13,Metal(9,0xc0c7f5),s*43);
        }
        return parts;
    }
}
