using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Media3D;
using System.Numerics;
using Quaternion=System.Numerics.Quaternion;
using BlockPlacer.Gameplay;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Workshop;

sealed partial class LandView
{
    // The grip is the origin. Local +Y follows the handle and -X faces the work.
    internal sealed record ToolShape(Model3D Body,Model3D? Jaw,Vector3 Tip);
    static readonly Dictionary<Tile,ToolShape> toolShapes=[];
    static readonly Dictionary<Tile,Model3D> edgesByMetal=[];
    internal static Model3D MetalEdge(Tile head){
        if(edgesByMetal.TryGetValue(head,out var model))return model;
        var b=new Batch();b.ForgedEdge(head);
        return edgesByMetal[head]=b.Build().Terrain;
    }
    sealed partial class Batch
    {
        public void ForgedEdge(Tile head){
            var (dark,face,bevel,edge)=head switch{
                CopperPickHead=>("#6B3223","#BF663A","#E89B59","#FFD395"),
                IronAxeHead=>("#525E72","#9FAEBD","#CBD9E6","#EEF7FE"),
                RunedPickHead or RunedAxeHead=>("#212139","#46416A","#857AB3","!6BFFF3"),
                _=>("#293341","#4F6576","#869AAB","#D9EEF2")
            };
            if(head is IronAxeHead or SteelAxeHead or RunedAxeHead){
                C(dark,4,19,0,3,5,4);
                C(bevel,6,19,0,1,5,4);
                C(face,-4.5,18,0,4,6,4);
                C(face,-8,14,0,3,10,4);
                C(edge,-10.25,14,0,1.5,10,4);
                C(bevel,-6.75,24,0,8.5,1,4);
                C(dark,-4.5,17,0,4,1,4);
            }else PickArms(dark,face,bevel,edge,false);
            C(dark,0,18,0,5,7,5.4);C(face,0,19,0,5.4,5,5.8);
            C(bevel,0,24,0,5.6,1,6);
            foreach(int s in new[]{-1,1}){
                C(dark,0,20,s*2.94,2.4,2.4,.4,roll:45);
                C(edge,0,20.45,s*3.2,1.5,1.5,.4,roll:45);
            }
        }

        // Same square section through the bend, with a light striking cap.
        public void PickArms(string dark,string face,string bevel,string edge,bool iron){
            foreach(int s in new[]{-1,1}){
                C(dark,s*5,19,0,5,1,4);
                C(face,s*5,20,0,5,4,4);
                C(bevel,s*5,24,0,5,1,4);
                C(face,s*9,17,0,3,5,4);
                C(bevel,s*9,22,0,3,1,4);
                double width=iron?4:3;
                C(face,s*(10.5+width/2),16,0,width,4,4);
                C(edge,s*(10.5+width/2),14,0,width,2,4);
            }
        }
    }
    static readonly Dictionary<string,ToolShape> implements=[];
    // These belong to the surface. They never enter inventory or take a slot.
    internal static ToolShape StationImplement(string name){
        if(name=="Forge hammer")return Tool(SmithHammer);
        if(name=="Mallet")return Tool(BuilderHammer);
        if(implements.TryGetValue(name,out var tool))return tool;
        var b=new Batch();
        if(name is "Saw" or "File"){
            bool saw=name=="Saw";
            b.C("#603322",0,-5,0,3.2,12,3.4);
            for(int i=0;i<5;i++)b.C("#AA6339",0,-4+i*2,0,3.6,1.65,3.7);
            // Sink the tang into a pinned ferrule. Keep the working edge clear.
            b.C("#3C231B",0,-5.4,0,3.7,1,3.85);
            b.C("#6E442C",0,5.3,0,4.1,1.2,4.1);
            b.C("#DAB062",0,6,0,4,1.5,4);
            b.C("#765239",0,6.25,0,1.15,1.05,4.25);
            b.C("#F6CE7B",0,6.43,0,.79,.69,4.4);
            b.C("#576474",0,7,0,saw?5:3,18,1.2);
            b.C("#BAC9D2",0,8,.61,saw?4.8:2.8,17,.18);
            if(saw){
                b.C("#394654",2.18,7.35,0,.95,17.65,1.66);
                foreach(double y in new[]{8.1,9.9})b.C("#C8934D",.9,y,0,.94,.94,1.78);
            }
            for(int i=0;i<13;i++)
                if(saw)b.C("#DCE1DF",-2.6,8+i*1.3,0,1.15,1.15,1.15,roll:45);
                else{
                    b.C("#576673",0,8+i*1.3,0,2.9,.32,1.64,roll:14);
                    b.C("#8795A2",0,8+i*1.3,0,2.86,.22,1.69,roll:-22);
                }
            return implements[name]=new(b.Build().Terrain,null,new(0,25f/32,0));
        }
        if(name=="Hammerstone"){
            b.Nodule(0,0,0,5.6,15,5.1,7,true);
            return implements[name]=new(b.Build().Terrain,null,new(0,15f/32,0));
        }
        if(name is "Pebble" or "Shaping stone"){
            b.C("#685E55",0,0,0,9,12,9);
            b.C("#897F72",0,10,0,11,7,10);
            b.C("#A3998C",0,17,0,8,2,7);
        }else{
            b.C("#885334",0,-4,0,4,17,4);
            b.C("#D8B86D",0,11,0,4.7,2,4.7);
            if(name=="Pestle"){
                b.C("#9B8471",0,13,0,5,6,5);b.C("#827466",0,19,0,8,5,8);
            }else if(name=="Wedge"){
                b.C("#898B94",0,13,0,7,9,4);b.C("#C7C9D2",0,22,0,7,2,1);
            }else{
                b.C("#898B94",0,13,0,2,10,2);
                if(name=="Poker")b.C("#B75A2E",-2,21,0,5,2,2);
                else b.C("#DCCDB9",0,23,0,1,2,1);
            }
        }
        return implements[name]=new(b.Build().Terrain,null,new(0,22f/32,0));
    }
    internal static bool IsTool(Tile t)=>ExplorerState.IsTongs(t) || t is Torch or ChestTrolley or BuilderHammer or SmithHammer or FishingRod or Pick or IronPick or Shovel or Hoe or Spear or WateringCan or Hatchet or Clippers or SolderIron or IronChisel or StoneChisel or IronSword or MatterSpewer;
    internal static ToolShape Tool(Tile kind,bool unbound=false,Tile head=Air,SwordHilt hilt=default){
        if(kind==Torch){
            var flame=new Model3DGroup{
                Children={LitDesign(ColonyBlocks.Shape(Torch),LampHue+LampReach)},
                Transform=new TranslateTransform3D(-.5,-.2,-.5)
            };
            flame.Freeze();
            return new(flame,null,new(0,.8f,0));
        }
        if(kind==ChestTrolley)return TrolleyModel(head==Chest);
        if(kind==MatterSpewer)return new(Weapon(kind),null,new(-1,9f/32,0));
        if(kind==IronSword){
            var height=head switch{CopperBlade=>27,SteelBlade or RunedBlade=>32,_=>29};
            return new(Weapon(head==Air?IronBlade:head,hilt),null,new(0,height/32f,0));
        }
        if(kind==Spear){
            var point=head is CopperPoint or IronPoint or SteelPoint or RunedPoint?head:FlintPoint;
            if(!toolShapes.TryGetValue(point,out var pole))toolShapes[point]=pole=Pole(point);
            return pole;
        }
        if(kind is Hoe or WateringCan){
            var form=kind==WateringCan?WateringCan:head is CopperHoeHead or IronHoeHead?head:FlintHoeHead;
            if(!toolShapes.TryGetValue(form,out var garden))toolShapes[form]=garden=FarmTool(form);
            return garden;
        }
        if(kind==Shovel){
            var blade=head is CopperShovelHead or SteelShovelHead or RunedShovelHead?head:IronShovelHead;
            if(!toolShapes.TryGetValue(blade,out var fitted))toolShapes[blade]=fitted=Spade(blade);
            return fitted;
        }
        bool upgrade=head is CopperPickHead or SteelPickHead or RunedPickHead or IronAxeHead or SteelAxeHead or RunedAxeHead;
        var key=upgrade?head:kind;
        if(!unbound && toolShapes.TryGetValue(key,out var found))return found;
        var b=new Batch();
        const string wood="#915027",grain="#C48346",end="#E2A45E",dark="#42251B",
            leather="#64341F",hide="#9C5831",flax="#DFAC66",rope="#AE713A";
        if(ExplorerState.IsTongs(kind))return toolShapes[kind]=ForgeTongs(ExplorerState.LoadOf(kind));
        if(kind==FishingRod)return toolShapes[kind]=AnglingRod();
        if(kind==SolderIron)return toolShapes[kind]=SolderingTool();
        if(kind==SmithHammer)return toolShapes[kind]=SmithingTool();
        if(kind==BuilderHammer)return toolShapes[kind]=BuilderMallet();
        bool metal=kind==IronPick;
        string stone=metal?"#9FAEBD":"#716B64",edge=metal?"#E8F3FB":"#AAA299",
            shade=metal?"#525E72":"#484441",ridge=metal?"#CBD9E6":"#8C857B";
        if(kind is IronChisel or StoneChisel){
            if(kind==StoneChisel){
                b.C(wood,0,-6,0,4,18,4);
                b.C("#57525A",0,10,0,5,6,4);
                b.C("#918F93",0,16,0,5,2,3);
                b.C("#B9B4A8",0,18,0,5,1,3);
                b.C("#877568",.4,8,0,5.75,1.1,4.63,roll:28);
                for(int i=0;i<4;i++)b.C(flax,0,7+i,0,5.4,.7,4.4);
                return toolShapes[kind]=new(b.Build().Terrain,null,new(0,19f/32,0));
            }
            b.C("#6D717F",0,10,0,2.8,12,2.8);
            {
                // Leave the corners off the wrap and ferrule. The tang runs
                // through a pinned collar and the striking cap flares out.
                void Grip(string tone,double y,double h,double width){
                    b.C(tone,0,y,0,width,h,width*.65);
                    b.C(tone,0,y+.01,0,width*.65,h-.02,width);
                }
                Grip(dark,-6,14,3.6);
                for(int i=0;i<6;i++)Grip(i%2==0?leather:hide,-5+i*2,1.85,i is 0 or 5?4.55:4);
                Grip("#454C53",-6.6,1.5,4.95);
                Grip("#A9A18E",-6.9,.42,4.3);
                Grip("#986433",7.1,.95,4.75);
                Grip("#BDC3C7",8,2,4.45);
                b.C("#D19542",0,8.4,0,1.15,1.15,4.8);
                b.C("#A7B5BD",0,10,.9,1.55,8.4,1.35);
                b.C("#909DA1",0,18,0,4.5,6,2.75);
                b.C("#EAF1ED",0,24,0,4.5,2,2.75);
            }
            return toolShapes[kind]=new(b.Build().Terrain,null,new(0,26f/32,0));
        }
        if(kind==Clippers)return toolShapes[kind]=GardenClippers();
        b.C(wood,0,-6,0,3.75,31,3.4);
        b.C(grain,.65,3,1.7,.66,18,.24);
        b.C("#71391F",-1.81,4,-.3,.31,14,1.74);
        b.C(end,0,24.5,0,3.8,.8,3.45);
        b.C(dark,0,-6,0,4.2,10.6,4);
        for(int i=0;i<6;i++){
            b.C(i%2==0?leather:hide,0,-5.6+i*1.65,0,4.55,1.45,4.15);
        }
        b.C(rope,0,-6.4,0,4.66,1.05,4.22);
        b.C(flax,0,4,0,4.45,.9,4);
        if(!unbound && kind!=Hatchet)for(int i=0;i<3;i++){
            b.C(i==1?rope:flax,0,14.7+i*1.26,0,4.8+.25*i,1.09,4.46+.24*i);
        }
        Vector3 tip;
        if(upgrade){
            b.ForgedEdge(head);
            tip=kind==Hatchet?new(-11f/32,19f/32,0):new(-13f/32,15f/32,0);
            return toolShapes[key]=new(b.Build().Terrain,null,tip);
        }
        if(kind is Hatchet or Pick){
            b.HaftedHead(kind);
            tip=kind==Hatchet?new(-11f/32,19f/32,0):new(-13f/32,15f/32,0);
        }else{
            b.PickArms(shade,stone,ridge,edge,true);
            tip=new(-13.8f/32,15f/32,0);
        }
        if(unbound)return new(b.Build().Terrain,null,tip);
        if(kind==Hatchet){
            // Leave the flint heel visible. Two diagonal strands cross the
            // socket and meet a narrow hitch immediately below it.
            foreach(int side in new[]{-1,1}){
                b.C(rope,0,19.85,side*2.61,5.36,.52,.44,roll:42);
                b.C(flax,0,19.84,side*2.94,5.36,.48,.41,roll:-42);
                b.C(rope,side*1.92,18.36,0,.46,.5,5.64);
                b.C(flax,side*1.92,21.8,0,.46,.45,5.95);
            }
            b.C(rope,0,17.22,0,4.33,.58,4.08);
            b.C(flax,.82,17.06,2,.85,.88,.45,roll:28);
            return toolShapes[kind]=new(b.Build().Terrain,null,tip);
        }
        b.C(metal?shade:dark,0,18.3,0,5.5,6.2,5.65);
        if(metal){
            b.C(stone,0,19,0,5.8,5,5.8);
            b.C(edge,0,23.6,0,5.8,.83,6);
            b.C("#A46B33",0,20,2.96,2,2,.6);
            b.C(flax,0,20.45,3.22,1.14,1.14,.41);
        }else for(int i=0;i<5;i++){
            b.C(i%2==0?flax:rope,0,18.6+i*1.22,0,5.88,1.12,5.98);
            b.C("#BE8246",-2.2+i,18.6+i*1.1,3.03,1.12,1.6,.48);
        }
        return toolShapes[kind]=new(b.Build().Terrain,null,tip);
    }

    // Build in contact, then open around the same pin the swing closes.
    // Resting previews and both cameras share these two frozen halves.
    internal static Matrix3D ClipperTurn(int side,float closure)=>
        Drawing.Matrix(Matrix4x4.CreateRotationZ(side*.32f*closure,new(0,10.5f/32,0)));

    static ToolShape GardenClippers(){
        Model3D Half(int side){
            var b=new Batch();
            void Part(string colour,double x,double y,double z,double w,double h,double d)=>
                b.C(colour,side*x,y,side*z,w,h,d);
            // Flat inner faces slide past each other. Only the outer spine
            // steps in towards the short, square cutting point.
            Part("#E3F1EC",.22,11,.48,.64,10,.92);
            Part("#8090A3",1.4,11,.48,1.72,8,.92);
            Part("#394458",2.53,12,.48,.54,5,.92);
            Part("#BCD1DA",1.05,19,.48,1.02,1,.92);
            Part("#BDCADA",.76,20,.48,.44,1,.92);
            Part("#AABCC7",1.15,13,.99,.55,5,.1);
            // The opposite handle travels with the blade, not its neighbour.
            Part("#303746",-2.12,2,.67,1.95,7.7,1.28);
            Part("#9FAFBA",-1.66,3,1.36,.78,5.8,.1);
            Part("#46251E",-2.36,-4,0,3.38,7.5,3.1);
            for(int j=0;j<3;j++){
                Part("#95512E",-2.36,-3.2+j*2,0,3.68,1.64,3.38);
                Part("#CA8247",-2.36,-2+j*2,0,3.72,.44,3.42);
            }
            Part("#352228",-2.36,-4.65,0,3.84,1.2,3.56);
            Part("#B47337",-2.36,2.9,0,3.84,.96,3.55);
            Part("#FFDC85",-2.36,3.86,0,3.52,.38,3.22);
            Part("#354151",0,8,.74,5,5,1.46);
            Part("#899AAA",0,8.48,1.6,4.04,4.04,.32);
            Part("#814020",0,8.94,1.97,3.12,3.12,.44);
            Part("#E39B38",0,9.27,2.34,2.46,2.46,.34);
            Part("#FFE49D",0,9.9,2.61,1.2,1.2,.23);
            var open=new Model3DGroup{Transform=new MatrixTransform3D(ClipperTurn(side,-1)),Children={b.Build().Terrain}};
            open.Freeze();
            return open;
        }
        return new(Half(-1),Half(1),new(0,21f/32,0));
    }

    static ToolShape AnglingRod(bool casting=false){
        var b=new Batch();
        const string oak="#92532C",brass="#E6A23F",sun="#FFE19B",steel="#455E78",line="#F1D7A0";
        b.C("#48271E",0,-7,0,3.5,12,3.5);
        for(int i=0;i<5;i++)b.C(i%2==0?oak:"#BA7740",0,-6+i*2,0,3.9,1.6,3.9);
        b.C(oak,0,5,0,2.2,21,2.2);
        b.C("#E6A85D",-.55,5,0,.65,21,2.35);
        foreach(int y in new[]{-7,4,11,18,25}){
            double w=y<5?4.5:3;
            b.C(brass,0,y,0,w,1,w);
            b.C(sun,0,y+.65,0,w+.1,.35,w+.1);
        }
        // Spool and crank on the right of the shaft, clear of the float.
        b.C(steel,2.5,5,0,4,2,2);
        b.C("#233341",5,2,0,5.5,6,3.5);
        b.C(brass,5,2.5,0,5,5,4);
        b.C(steel,5,3.25,0,3.5,3.5,4.5);
        b.C("#BBD4DE",5,4,0,2,2,5);
        b.C(brass,7,4.5,2.6,4,1,1);
        b.C(oak,9,4,3,1.6,2,2.5);
        b.C(brass,1.75,25,0,1,1,1);
        if(casting)return new(b.Build().Terrain,null,new(1.75f/32,25.5f/32,0));
        b.C(line,5,23.25,0,6.71,.5,.5,roll:-26.565);
        b.C(line,8,20,0,.5,2,.5);
        b.C("#AD2421",8,19,0,2,1,2);
        b.C("#F04C32",8,17,0,3.5,2,3.5);
        b.C("#FFF0CC",8,15,0,3.5,2,3.5);
        b.C(steel,8,11,0,.75,4,.75);
        b.C(steel,6.5,10.5,0,3.75,.75,.75);
        b.C("#B4CED9",5,11,0,.75,1,.75);
        return new(b.Build().Terrain,null,new(0,26f/32,0));
    }

    static ToolShape SolderingTool(){
        var b=new Batch();
        b.C("#49261C",0,-6,0,4,14,4);
        for(int i=0;i<6;i++)b.C(i%2==0?"#A95828":"#C57B37",0,-5+i*2,0,4.6,1.7,4.6);
        b.C("#42546B",0,-6,0,5,1.5,5);
        b.C("#263343",0,7,0,6,2,6);
        b.C("#E7AE53",0,9,0,5,1,5);
        b.C("#8096A6",0,10,0,3.5,11,3.5);
        for(int i=0;i<3;i++)b.C("#2B3B4B",0,12+i*2,0,1.5,1,3.6);
        b.C("#463945",0,21,0,4,1,4);
        b.C("#E17A3C",0,22,0,2,3,2);
        b.C("#FFD595",0,25,0,2,1,2);
        return new(b.Build().Terrain,null,new(0,26f/32,0));
    }

    static ToolShape ForgeTongs(Tile load){
        var b=new Batch();
        bool loaded=load!=Air;
        // Work along the handles from the pivot. Turn the same assembly
        // horizontal for carrying, so both jaws seat below the bowl rim.
        void Bar(string colour,double x,double y,double z,double w,double h,double d,double angle=0){
            if(loaded)b.C(colour,x,z-d/2,-y,w,d,h,yaw:angle);
            else b.C(colour,x,y-h/2,z,w,h,d,roll:angle);
        }
        const string dark="#293440",steel="#647E90",rim="#B8CDDB",brass="#E5A24A";
        foreach(int s in new[]{-1,1}){
            void Arm(string tone,double offset,double size,double length){
                double a=s*20*Math.PI/180;
                Bar(tone,-Math.Sin(a)*offset,11+Math.Cos(a)*offset,s*.8,size,length,size,20*s);
            }
            Arm(steel,-5,1.6,22);
            Arm("#5B3021",-11,2.7,9);
            for(int j=0;j<4;j++)Arm(j==0?brass:"#AB5D32",-14+j*2,3,1.5);
            Arm(brass,-6.6,3,1.2);
            Bar(steel,s*5.25,16,0,7.5,2,3.2);
            Bar(dark,s*8.5,loaded?25:20.5,0,2,loaded?18:9,3.5);
            Bar(rim,s*8.5,16,0,2.5,2,4);
            Bar(steel,s*8.75,loaded?26:22,0,2.5,5,4.5);
            Bar(rim,s*6.5,loaded?34.5:25,0,6,2,3.5);
        }
        Bar(dark,0,11,0,4,4,3.5);
        Bar(brass,0,11,0,3,3,4);
        Bar("#FFE6A8",0,11,0,1.5,1.5,4.5);
        if(loaded)b.CastArt(load,0,-6,-26,true);
        return new(b.Build().Terrain,null,loaded?new(0,10f/32,-26f/32):new(0,25f/32,0));
    }

    // Match the timber head and steel hoops of the pack icon. Keep both
    // striking faces flush at x = ±10, including the station's mallet.
    static readonly ToolShape?[] trolleys=new ToolShape?[2];
    internal static ToolShape TrolleyModel(bool loaded){
        int index=loaded?1:0;
        if(trolleys[index] is {} ready)return ready;
        var b=new Batch();
        const string paint="#CF551F",edge="#F69A36",shadow="#843823",iron="#42475B",
            steel="#7E91A6",rim="#B9D1D0",tyre="#252332",leather="#41282A";
        // The toe extends away from the operator. Leave the axle behind the load.
        b.C(iron,0,0,-9,28,1.5,21);
        b.C(steel,0,1.5,-9,28,.5,21);
        b.C(rim,0,.6,-19.8,28,1.4,.6);
        for(int i=-2;i<=2;i++)b.C(iron,i*5,2,-10,.7,.2,12);
        b.C(iron,0,4,4,29,2,2);
        foreach(int y in new[]{6,15,24,33}){
            b.C(shadow,0,y,0,17,3,1.8);
            b.C(paint,0,y+.65,0,17,1.85,2);
            b.C(edge,0,y+2.5,0,17,.5,2.2);
        }
        foreach(int s in new[]{-1,1}){
            int x=s*10;
            b.C(paint,x,2,0,3,39,3);
            b.C(edge,x+s*1.25,2,0,.7,38.95,3.1);
            b.C(shadow,x,2,2,3.4,6,6);
            b.C(steel,x,39,3,3,3,9);
            b.C(edge,x,38,0,3.2,2,3.2);
            b.C(leather,x,38.5,10,4,4,8);
            for(int i=0;i<4;i++)b.C("#724137",x,38.4,7+i*1.8,4.2,4.2,.8);
            b.C(iron,x,38.25,14,4.5,4.5,1);
            foreach(int y in new[]{7,16,25,34})b.C(rim,x,y,0,1.2,1.2,3.5);
            // Stepped rubber tread, independent faces and a capped bronze hub.
            for(int i=-4;i<=4;i++){
                int span=Math.Abs(i) switch{4=>4,3=>7,_=>9};
                b.C(tyre,s*14,4+i,4,4,1,span);
            }
            b.C(steel,s*14,2,4,4.5,5,5);
            b.C(iron,s*14,2.5,4,5,4,4);
            b.C(edge,s*14,3,4,5.5,3,3);
            b.C(rim,s*14,4,4,6,1,1);
        }
        var model=new Model3DGroup{Children={b.Build().Terrain}};
        if(loaded){
            var chest=stock.Value[StockName(Chest)!];
            var box=chest.Bounds;
            double zoom=.82/box.SizeX;
            var m=Matrix3D.Identity;
            m.Translate(new(-box.X-box.SizeX*.5,-box.Y,-box.Z));
            m.Rotate(new(new(0,1,0),180));
            m.Scale(new(zoom,zoom,zoom));m.Translate(new(0,2.2/32,-1.6/32));
            model.Children.Add(new Model3DGroup{Children={chest},Transform=new MatrixTransform3D(m)});
        }
        model.Freeze();
        return trolleys[index]=new(model,null,new(0,0,-.62f));
    }

    static ToolShape BuilderMallet(){
        var b=new Batch();
        const string oak="#A35D2C",end="#E5A152",grain="#FFCD7E",walnut="#69361C",dark="#40211B",
            gold="#ED9D2D",glint="#FFE295",iron="#45566C",steel="#7BA2BC",shine="#D7EDF8";
        b.C(oak,0,-6,0,4,22,4);
        b.C(walnut,0,-4,0,4.5,10,4.5);
        for(int i=0;i<4;i++)b.C(i%2==0?oak:end,0,-4+i*2.5,0,4.75,1.7,4.75);
        foreach(int y in new[]{-6,6,13}){
            b.C(gold,0,y,0,5.5,2,5.5);
            b.C(glint,0,y+1.5,0,5.6,.5,5.6);
        }
        b.C(dark,0,15,0,6,1,6);
        b.C(walnut,0,16,0,20,4,9);
        b.C(oak,0,20,0,20,4,9);
        b.C(end,0,24,0,20,2,9);
        foreach(int s in new[]{-1,1}){
            b.C(iron,s*6,15.5,0,3,4,10);
            b.C(steel,s*6,19.5,0,3,5,10);
            b.C(shine,s*6,24.5,0,3,2,10);
            b.C(dark,0,18,s*4.75,6,6,.5);
            b.C(gold,0,19,s*5.25,4,4,.5);
            b.C(glint,0,20.5,s*5.6,2,2,.2);
            b.C(grain,-1,24.5,s*4.55,6,.75,.1);
            b.C(dark,2,17,s*4.55,4,.5,.1);
            b.C(grain,-1,8,s*2.05,1,5,.1);
        }
        return new(b.Build().Terrain,null,new(-10f/32,21f/32,0));
    }

    internal static FrameworkElement ToolIcon(Tile tile,int size,Tile head=Air,SwordHilt hilt=default){
        if(InventoryPixels.Items.Contains(tile))
            return InventoryPixels.Icon(tile,size,head,hilt);
        var shape=Tool(tile,head:head);
        if(ExplorerState.LoadOf(tile)!=Air)return Framed(shape.Body,size,new(3,3,3));
        var viewport=new Viewport3D{Width=size,Height=size,IsHitTestVisible=false};
        viewport.Camera=new OrthographicCamera(new(0,0,3),new(0,0,-1),new(0,1,0),tile==Clippers?.88:1.28);
        Light(viewport);
        var turn=Matrix4x4.CreateTranslation(0,tile==Clippers?-.24f:-.34f,0)*
            Matrix4x4.CreateRotationY(-.48f)*Matrix4x4.CreateRotationX(.24f)*Matrix4x4.CreateRotationZ(-.73f);
        var group=new ModelVisual3D{Content=shape.Body,Transform=Drawing.Transform(turn)};
        if(shape.Jaw!=null)group.Children.Add(new ModelVisual3D{Content=shape.Jaw});
        viewport.Children.Add(group);
        return viewport;
    }
}
