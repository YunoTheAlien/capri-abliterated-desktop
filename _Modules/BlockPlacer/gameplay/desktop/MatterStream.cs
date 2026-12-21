using System.Windows.Media;
using System.Windows.Media.Media3D;
using BlockPlacer.Gameplay;
using V=System.Numerics.Vector3;
using static System.MathF;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    int pulse;
    float streamTime;
    V contactPoint;
    void BeamAtBlock(Contact hit){
        if(Walker.Trace(Land,out float range)!=hit){ClearTarget();return;}
        contactPoint=Walker.Eye()+Walker.Direction()*Max(.06f,range-.035f);
        TerrainView.Stream(ExternalMuzzle,toolHand.Tip,contactPoint,streamTime);
    }
    void PulseAt(V at){
        contactPoint=at;pulse=260;
        TerrainView.Stream(ExternalMuzzle,toolHand.Tip,at,streamTime);
    }
    void AdvanceStream(int ms){
        if(Walker.Held()!=Tile.MatterSpewer){StopStream();return;}
        streamTime=(streamTime+ms*.001f)%100;
        if(pulse<=0)return;
        pulse=Math.Max(0,pulse-ms);
        if(pulse==0)StopStream();
        else TerrainView.Stream(ExternalMuzzle,toolHand.Tip,contactPoint,streamTime,pulse/260f);
    }
    void StopStream(){pulse=0;field?.ClearStream();}
}

sealed partial class LandView
{
    // The hand uses a separate 90 degree lens. Reproject the animated nozzle
    // onto the terrain lens so the strands meet it at any aspect ratio.
    readonly ModelVisual3D stream=new();
    ModelVisual3D? partnerStream;
    internal bool StreamingMatter=>stream.Content!=null;
    internal void ClearStream(){if(StreamingMatter)stream.Content=null;}
    internal bool PartnerStreaming=>partnerStream?.Content!=null;
    internal void ClearPartnerStream(){if(PartnerStreaming)partnerStream!.Content=null;}
    static Material InkBeam(byte r,byte g,byte b){
        var ink=new MaterialGroup{Children={new DiffuseMaterial(Brushes.Black),
            new EmissiveMaterial(new SolidColorBrush(Color.FromRgb(r,g,b)))}};
        ink.Freeze();return ink;
    }
    static readonly Material[] inks=[InkBeam(12,172,205),InkBeam(235,255,211),InkBeam(255,107,83),
        InkBeam(173,106,255),InkBeam(89,255,215),InkBeam(255,222,106)];
    internal void Stream(V? muzzle,V tip,V end,float time,float remaining=1,bool partner=false){
        if(partner && partnerStream==null){
            partnerStream=new();
            View.Children.Add(partnerStream);
        }
        var effect=partner?partnerStream!:stream;
        var eye=CameraEye;
        var forward=CameraDirection;
        var right=V.Normalize(V.Cross(forward,V.UnitY));
        var up=V.Cross(right,forward);
        float zoom=Tan((float)camera.FieldOfView*PI/360);
        float far=V.Dot(end-eye,forward);
        if(far<.04f){effect.Content=null;return;}
        var start=muzzle??
            eye+Min(.53f,far*.72f)*(forward+zoom*(right*tip.X+up*tip.Y)/Max(.1f,-tip.Z));
        float near=Max(.04f,V.Dot(start-eye,forward));
        var group=new Model3DGroup();
        // Equal projected spacing keeps the coils legible near both ends.
        V Knot(float t,int strand){
            float u=t*near/(far*(1-t)+near*t);
            float depth=near+(far-near)*u;
            float a=t*16+time*10;
            float b=t*27+time*14+Sin(t*11+time*7)*1.6f;
            float x=.012f*Sin(a)+.008f*Cos(b),y=.019f*Cos(a+.8f);
            if(strand>=2){
                float phase=strand*2.1f+b*(strand==3?-.82f:1);
                float bend=.035f+.021f*Sin(a+strand);
                x+=bend*Cos(phase);y+=bend*Sin(phase*1.13f);
            }
            return V.Lerp(start,end,u)+(right*x+up*y)*(depth*Sin(PI*t));
        }
        for(int layer=0;layer<inks.Length;layer++){
            var points=new Point3DCollection();
            var indices=new Int32Collection();
            void Quad(V a,V b,V c,V d){
                int i=points.Count;
                points.Add(new(a.X,a.Y,a.Z));points.Add(new(b.X,b.Y,b.Z));
                points.Add(new(c.X,c.Y,c.Z));points.Add(new(d.X,d.Y,d.Z));
                indices.Add(i);indices.Add(i+1);indices.Add(i+2);
                indices.Add(i);indices.Add(i+2);indices.Add(i+3);
            }
            if(layer<4){
                float width=layer switch{0=>.007f,1=>.0033f,_=>.0023f};
                V lastA=default,lastB=default;
                for(int i=0;i<=64;i++){
                    float t=remaining*i/64;
                    var at=Knot(t,layer);
                    var tangent=Knot(t+.003f,layer)-Knot(t-.003f,layer);
                    var n=V.Cross(forward,tangent);
                    float depth=V.Dot(at-eye,forward);
                    var edge=n*(width*depth/Max(.00001f,n.Length()));
                    if(layer==1)at-=forward*(.001f*depth);
                    if(i>0)Quad(lastA,lastB,at+edge,at-edge);
                    lastA=at-edge;lastB=at+edge;
                }
            }else{
                for(int i=0;i<9;i++){
                    float t=1-((time*(layer==4?1.24f:.91f)+i*.127f)%1);
                    if(t>remaining)continue;
                    var at=Knot(t,2+i%2);
                    float s=(.004f+.005f*(i%3))*V.Dot(at-eye,forward);
                    var u=right*s;var v=up*s;
                    Quad(at-u,at+v,at+u,at-v);
                }
            }
            if(points.Count==0)continue;
            var mesh=new MeshGeometry3D{Positions=points,TriangleIndices=indices};
            group.Children.Add(new GeometryModel3D(mesh,inks[layer]){BackMaterial=inks[layer]});
        }
        group.Freeze();effect.Content=group;
    }
}
