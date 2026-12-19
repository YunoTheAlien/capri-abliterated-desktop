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
                C(dark,3.8,19,0,4,5,4);
                C(bevel,5.4,19,0,1.3,5,4.2);
                for(int i=0;i<8;i++){
                    double x=-2.7-i*1.1,bottom=19-i*.75,depth=4.8-.37*i;
                    C(i==7?edge:i>=5?bevel:face,x,bottom,0,1.1,24.5-bottom,depth);
                    C(bevel,x,24.5,0,1.1,.53,depth);
                    if(i<5)C(dark,x,bottom-.1,0,1.1,1.1,depth+.15);
                }
            }else foreach(int side in new[]{-1,1}){
                for(int i=0;i<11;i++){
                    double x=side*(3+i),y=20-Math.Floor(i*i*.055),d=4.8-i*.3;
                    C(dark,x,y-1,0,1,1,d);
                    C(i>8?edge:face,x,y,0,1,d,d+.2);
                    C(i>5?edge:bevel,x,y+d,0,1,.55,d+.2);
                }
            }
            C(dark,0,18,0,5,7,5.4);C(face,0,19,0,5.4,5,5.8);
            C(bevel,0,24,0,5.6,1,6);
            foreach(int s in new[]{-1,1}){
                C(dark,0,20,s*2.94,2.4,2.4,.4,roll:45);
                C(edge,0,20.45,s*3.2,1.5,1.5,.4,roll:45);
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
    internal static bool IsTool(Tile t)=>ExplorerState.IsTongs(t) || t is BuilderHammer or SmithHammer or FishingRod or Pick or IronPick or Hatchet or Clippers or SolderIron or IronChisel or StoneChisel or IronSword;
    internal static ToolShape Tool(Tile kind,bool unbound=false,Tile head=Air){
        bool upgrade=head is CopperPickHead or SteelPickHead or RunedPickHead or IronAxeHead or SteelAxeHead or RunedAxeHead;
        var key=upgrade?head:kind;
        if(!unbound && toolShapes.TryGetValue(key,out var found))return found;
        var b=new Batch();
        const string wood="#915027",grain="#C48346",end="#E2A45E",dark="#42251B",
            leather="#64341F",hide="#9C5831",flax="#DFAC66",rope="#AE713A",shadow="#372F33";
        if(ExplorerState.LoadOf(kind) is var load && load!=Air){
            // Hold the bowl at its waist. The handles cross behind the bowl.
            foreach(int s in new[]{-1,1}){
                b.C("#55606D",s*1.6,0,-8,2,2,19,yaw:s*22);
                b.C("#9D5930",s*4.4,-.5,-1,3,3,8,yaw:s*22);
                b.C("#ADB8BF",-s*5.5,0,-16,8,2,2);
                b.C("#526171",-s*8.5,-.5,-22,2,3,13);
                b.C("#909EAA",-s*8.5,-1,-27,2.1,4,7);
                b.C("#373E47",-s*6,0,-34,7,2,2);
            }
            b.C("#DFB36C",0,-1,-12,3,4,3);
            b.CastArt(load,0,-6,-26,true);
            return toolShapes[kind]=new(b.Build().Terrain,null,new(0,10f/32,-26f/32));
        }
        if(ExplorerState.IsTongs(kind)){
            foreach(int sign in new[]{-1,1}){
                b.C("#545E68",sign*2,0,0,2,19,2,roll:sign*22);
                b.C("#97A2AA",-sign*4,17,0,8,2,2);
                b.C("#404853",-sign*8,17,0,2,9,2);
                b.C("#B47B45",sign*4,-1,0,3,8,3,roll:sign*22);
            }
            b.C("#DBB261",0,12,0,3,3,4);
            return toolShapes[kind]=new(b.Build().Terrain,null,new(0,25f/32,0));
        }
        if(kind==SmithHammer)return toolShapes[kind]=SmithingTool();
        bool metal=kind==IronPick;
        if(kind==IronSword){
            b.SwordPart(IronSword);
            var model=new Model3DGroup{Children={b.Build().Terrain}};
            var pose=Matrix3D.Identity;
            pose.Rotate(new System.Windows.Media.Media3D.Quaternion(new Vector3D(1,0,0),90));
            pose.Rotate(new System.Windows.Media.Media3D.Quaternion(new Vector3D(0,0,1),90));
            pose.Translate(new(0,9d/32,0));model.Transform=new MatrixTransform3D(pose);
            return toolShapes[kind]=new(model,null,new(0,24f/32,0));
        }
        string stone=metal?"#9FAEBD":"#716B64",edge=metal?"#E8F3FB":"#AAA299",
            shade=metal?"#525E72":"#484441",ridge=metal?"#CBD9E6":"#8C857B";
        if(kind is SolderIron or IronChisel or StoneChisel){
            if(kind==StoneChisel){
                b.C(wood,0,-6,0,4,18,4);
                b.C("#57525A",0,10,0,5,6,4);
                // The stone overlaps the split haft. Small facets leave an uneven edge.
                b.C("#706B69",-.3,12.2,0,4.65,4.15,4.25,roll:7);
                b.C("#918F93",0,15.8,0,5,2.3,2.5);
                b.C("#B9B4A8",-.32,17.8,0,4.25,1.2,1.1);
                b.C("#877568",.4,8,0,5.75,1.1,4.63,roll:28);
                for(int i=0;i<4;i++)b.C(flax,0,7+i,0,5.4,.7,4.4);
                return toolShapes[kind]=new(b.Build().Terrain,null,new(0,19f/32,0));
            }
            b.C("#6D717F",0,10,0,2.8,12,2.8);
            if(kind==SolderIron){
                b.C(dark,0,-6,0,4,14,4);
                for(int i=0;i<6;i++)b.C(i%2==0?leather:hide,0,-5+i*2,0,4.4,1.8,4.4);
                b.C("#BDC3C7",0,8,0,5,2,5);
                b.C("#EE9048",0,22,0,1.25,4,1);
            }else{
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
                // Forged shoulders taper into the ground edge. Keep the tip at y=26.
                b.C("#909DA1",0,18,0,3.6,4.2,2.9);
                b.C("#A5B1B8",0,21,0,4.4,2.3,2.5);
                b.C("#B8C6C8",0,23,0,5.1,1.5,1.9);
                b.C("#CDD6DA",0,24.5,0,5.4,.9,1.25);
                b.C("#EAF1ED",0,25.4,0,5.4,.6,.55);
            }
            return toolShapes[kind]=new(b.Build().Terrain,null,new(0,26f/32,0));
        }
        if(kind==FishingRod){
            b.C(dark,0,-7,0,3.4,12,3.3);
            for(int i=0;i<5;i++)b.C(i%2==0?hide:leather,0,-6+i*2,0,3.65,1.7,3.6);
            b.C(wood,0,4,0,2.5,13,2.3);b.C(grain,0,17,0,1.7,9,1.7);
            foreach(int y in new[]{4,11,17,25})b.C(flax,0,y,0,3,1,2.8);
            b.C(shadow,-3,3,0,5,6,3);b.C("#D4A355",-3,4,1.6,4,4,1);
            b.C("#513326",-3,5,2.3,2,2,1);
            b.C(end,-4,25,0,8,.9,.9);b.C("#EDD7A5",-8,10,0,.48,16,.48);
            b.C("#CA3D1E",-8,8,0,3.6,3,3.6);b.C("#F3E4CB",-8,6,0,3.2,2,3.2);
            b.C(shadow,-8,4,0,.8,2,.8);
            return toolShapes[kind]=new(b.Build().Terrain,null,new(0,26f/32,0));
        }
        if(kind==Clippers){
            // Each blade and its opposite handle rotate together about the brass pin.
            Model3D Half(int side){
                var half=new Batch();
                half.C(shadow,-side*1.55,1,side*.62,2.2,11,1.16);
                half.C("#979CA1",-side*1.55,2,side*.62,1.66,10,1.3);
                for(int i=0;i<5;i++){
                    double x=side*(.64+.48*i);
                    half.C("#696365",x,11+2*i,side*.62,2.9-i*.34,2.1,1.22);
                    half.C("#D5D8D3",x-side*(1-i*.14),11+2*i,side*.62,.8,2.11,1.33);
                }
                half.C(leather,-side*2,-3,side*.62,3.9,6,2.4);
                half.C(dark,-side*2,-3.7,side*.62,4.15,1.3,2.6);
                half.C(hide,-side*2,1.7,side*.62,4.1,1.45,2.62);
                half.C(flax,-side*1.8,3,side*.62,3,.85,1.77);
                half.C("#838388",0,9,side*.62,4.4,3.3,1.4);
                half.C("#D19943",0,9.5,side*1.51,2.3,2.3,.74);
                return half.Build().Terrain;
            }
            return toolShapes[kind]=new(Half(-1),Half(1),new(0,20f/32,0));
        }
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
        if(kind==BuilderHammer){
            b.C(shade,0,17,0,16,7.5,6.4);
            b.C(stone,0,18,0,16.4,6.7,6.7);
            b.C(ridge,0,23.8,0,15.6,1.4,6.8);
            foreach(int sign in new[]{-1,1}){
                b.C(shadow,sign*7,16.5,0,2.6,8.7,7.4);
                b.C(ridge,sign*8.8,17,0,2,8,7.5);
                b.C(edge,sign*9.8,17.5,0,.75,7,6.5);
                b.C(rope,sign*4.2,16.7,0,1.35,8.4,7.1);
                b.C(flax,sign*4.2,24,0,1.48,1.4,7.35);
                b.C(dark,0,17,sign*3.5,6,8,1);
                b.C("#C39A4F",0,19,sign*4,3.5,3.5,.6);
            }
            return toolShapes[kind]=new(b.Build().Terrain,null,new(-10f/32,21f/32,0));
        }
        if(upgrade){
            b.ForgedEdge(head);
            tip=kind==Hatchet?new(-11f/32,19f/32,0):new(-13f/32,15f/32,0);
            return toolShapes[key]=new(b.Build().Terrain,null,tip);
        }
        if(kind is Hatchet or Pick){
            b.HaftedHead(kind);
            tip=kind==Hatchet?new(-11f/32,19f/32,0):new(-13f/32,15f/32,0);
        }else{
            b.C(shade,0,19,0,13,4.2,4.8);
            b.C(stone,0,20,0,13,4.3,4.89);
            foreach(int side in new[]{-1,1}){
                b.C(ridge,side*5,23,0,4,1.7,4.7);
                b.C(stone,side*8,18.8,0,4.6,4.6,4.1);
                b.C(ridge,side*8.2,21,0,4.3,1.8,4.3);
                b.C(shade,side*10.3,17.3,0,3.5,4,3.5);
                b.C(stone,side*10.6,18.4,0,3.2,2.9,3.85);
                b.C(edge,side*12,16.3,0,2.7,3.5,2.78);
                b.C(edge,side*13,14.7,0,2.3,2.3,2.1);
                if(metal)b.C("#EEF7FE",side*13.9,13.6,0,1.52,2.4,1.38);
            }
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

    internal static Viewport3D ToolIcon(Tile tile,int size,Tile head=Air){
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
