namespace NeoniWorld;

sealed partial class Window {
    readonly Strip inspector=new();
    bool EditingFace=>Cam.Town&&place==District.CherryView;
    Looks look=new();
    readonly Stack<Looks> previous=[],later=[];
    Looks? originLook;
    int tab,feature=-1,vertical=-1,angle;
    float mirror;
    string notice="";
    string Personal=>testDir??folder;
    string FacePath=>Path.Combine(Personal,"cherry.json");
    void LoadPersonal(){
        try{if(File.Exists(FacePath))look=Looks.Decode(File.ReadAllText(FacePath));}
        catch(Exception){notice="Could not open face settings";}
    }
    void FaceFile(bool save){
        FinishEdit();
        try{
            if(save){
                var saved=look.Copy();saved.Before=false;LocalDesign.Write(FacePath,saved);
                notice="Look saved on this computer";
            }else{
                var copy=Looks.Decode(File.ReadAllText(FacePath));
                Remember();look=copy;notice="Saved look restored";
            }
        }catch(Exception){notice=save?"Could not save this look":"No readable look saved";}
        Redraw();
    }
    void Remember(){previous.Push(look.Copy());later.Clear();look.Before=false;notice="";}
    void StepLook(bool back){
        FinishEdit();
        var stack=back?previous:later;
        if(!stack.TryPop(out Looks? m))return;
        (back?later:previous).Push(look);look=m;notice="";Redraw();
    }
    void PortraitView(int view){
        angle=view;
        Cam.Angle=view switch {1=>.62f,2=>PI*.5f,3=>.18f,_=>0};
        Cam.Elevation=view==3?.115f:.025f;
        Cam.Span=view==3?2.54f:.536f;
        float stature=look.Before?0:.119f*look.Values[23];
        Cam.At=view==3?new(13,1.08f+.5f*stature,37.7f):Scene.AtMarket(new(0,1.515f+stature,.01f));
        Cam.Set(canvas.Width,canvas.Height);
        Redraw(false);
    }
    void SwitchTab(int i){
        FinishEdit();tab=i;notice="";
        if(i==3)PortraitView(3);
        else if(i==2)PortraitView(1);
        else if(angle==3||i==0||i==1)PortraitView(0);
        Redraw(false);
    }
    void ShapeBar(Strip b,Graphics g,float w){
        string[] names=["Front","¾ view","Profile","Full body"];
        for(int i=0;i<4;i++){int j=i;Button(b,g,18+i*91,15,86,names[i],()=>PortraitView(j),angle==i);}
        Button(b,g,394,15,121,look.Hair?"Hide hair":"Show hair",()=>{Remember();look.Hair=!look.Hair;Redraw();});
        Button(b,g,523,15,122,fins?"Fin + tail    On":"Fin + tail    Off",()=>{fins=!fins;Redraw();});
        if(Scene.HasOriginal)Button(b,g,w-528,15,121,look.Before?"Back to edit":"Compare 279",()=>{
            look.Before=!look.Before;PortraitView(angle<0?0:angle);Redraw();
        },look.Before);
        Button(b,g,w-400,15,81,"Undo",()=>StepLook(true));
        Button(b,g,w-313,15,81,"Redo",()=>StepLook(false));
        Button(b,g,w-222,15,82,"Load",()=>FaceFile(false));
        Button(b,g,w-134,15,115,"Save look",()=>FaceFile(true),true);
    }
    void ApplyOutline(int i){
        FinishEdit();Remember();look.Outline(i);
        notice=Looks.Outlines[i]+"   ·   Drag to refine";Redraw();
    }
    float FirstRow=>tab==0?192:121;
    float RowSize=>Min(74,(inspector.Height/inspector.ScaleBy-FirstRow-117)/6);
    void DrawInspector(Strip b,Graphics g,float w){
        g.Clear(Paper);float h=b.Height/b.ScaleBy;
        Label(g,"CHERRY    /    CHARACTER",new(22,12,w-34,19),11,Sub,true,true);
        Label(g,look.Before?"Earlier model":"Shape and style",new(21,32,w-36,36),23,Pine,true,true);
        for(int i=0;i<Looks.Groups.Length;i++){
            int j=i;
            Button(b,g,15+i*(w-30)/5,80,(w-30)/5-2,Looks.Groups[i],()=>SwitchTab(j),i==tab,32,true);
        }
        if(tab==0)for(int i=0;i<Looks.Outlines.Length;i++){
            int j=i;
            Button(b,g,15+i%3*(w-30)/3,120+i/3*33,(w-30)/3-3,Looks.Outlines[i],()=>ApplyOutline(j),false,29);
        }
        for(int i=0;i<6;i++){
            int ix=i+tab*6;
            float y=FirstRow+i*RowSize,v=look.Values[ix],x=25+(w-50)*(v+1)*.5f;
            Label(g,Looks.Features[ix],new(23,y,w-110,24),14,ix==feature||ix==vertical?Rust:Pine,true,true);
            Label(g,Round(v*100).ToString("+0;-0;0"),new(w-79,y,66,24),13,Sub,true);
            float bar=y+Min(38,RowSize-8);
            Fill(g,new(25,bar-2,w-50,5),Color.FromArgb(219,219,204),2);
            Fill(g,new(Min(x,w/2),bar-2,Max(.2f,Abs(x-w/2)),5),Mint,2);
            using var brush=new SolidBrush(look.Before?Sub:ix==feature?Rust:Pine);
            g.FillEllipse(brush,x-7,bar-7,14,14);
            b.Hit(new(12,bar-11,w-24,22),()=>{feature=ix;vertical=-1;originLook=look.Copy();});
        }
        float bottom=Max(FirstRow+6*RowSize,h-115);
        Button(b,g,18,bottom,125,"Reset group",()=>{Remember();Array.Clear(look.Values,tab*6,6);PortraitView(angle<0?0:angle);Redraw();});
        Button(b,g,151,bottom,w-170,"Reset all",()=>{Remember();look=new();PortraitView(angle<0?0:angle);Redraw();});
        Label(g,notice.Length>0?notice:look.Before?"Showing the original 279 model":"Drag eyes, nose, lips, cheeks or chin",new(19,bottom+44,w-36,23),13,Sub,true,true);
        Label(g,"Right drag to turn   ·   Wheel to zoom",new(19,bottom+68,w-35,24),13,Sub,false,true);
    }
    void DragInspector(float x,float y){
        if(feature<0||originLook==null||vertical>=0)return;
        SetValue(feature,(x-25)/(inspector.Width/inspector.ScaleBy-50)*2-1);
        if(feature==23&&angle>=0)PortraitView(angle);
        Redraw();
    }
    void SetValue(int n,float value){
        look.Before=false;notice="";
        look.Values[n]=Math.Clamp(value,-1,1);
    }
    void FinishEdit(){
        if(originLook!=null&&!look.Values.SequenceEqual(originLook.Values)){
            previous.Push(originLook);later.Clear();
        }
        originLook=null;feature=vertical=-1;
    }
    void StartSculpt(Point mouse){
        FinishEdit();
        float best=Min(86,Cam.Height/Cam.Span*.043f);
        void Hit(float x,float y,float z,int tag,int side,int up,float sign=1){
            var v=Scene.AtMarket(look.Apply(new V(x,y+.047f,z),tag));
            var m=Cam.Screen(v);
            float dist=P.Distance(new(mouse.X,mouse.Y),new(m.X,m.Y));
            if(dist>=best)return;
            best=dist;feature=side;vertical=up;mirror=sign;
        }
        if(Cos(Cam.Angle)<-.3f)return;
        float facing=Sin(Cam.Angle);
        foreach(int j in new[]{-1,1}){
            if(j*facing<-.48f)continue;
            Hit(j*.048f,1.427f,.098f,3,6,7,j);
            Hit(j*.071f,1.432f,.091f,3,8,9,j);
            Hit(j*.053f,1.465f,.099f,4,0,10,j);
            Hit(j*.072f,1.395f,.084f,6,1,1,j);
            Hit(j*.068f,1.356f,.05f,6,2,3,j);
            Hit(j*.024f,1.369f,.099f,5,15,17,j);
            if(angle==3){
                Hit(j*.213f,.71f,0,0,21,21,j);
                Hit(j*.134f,.98f,0,0,20,20,j);
                Hit(j*.16f,1.203f,0,0,18,18,j);
            }
        }
        Hit(0,1.401f,.119f,6,Abs(facing)>.42f?14:12,13,Abs(facing)>.42f?-Sign(facing):1);
        Hit(0,1.364f,.102f,5,15,16);
        Hit(0,1.317f,.087f,6,4,3);
        if(feature<0)return;
        originLook=look.Copy();tab=feature/6;notice=Looks.Features[feature]+"   /   "+Looks.Features[vertical];Redraw(false);
    }
    void Sculpt(Point at){
        if(originLook==null||feature<0||vertical<0)return;
        float factor=1f/Max(52,Cam.Height*.105f);
        float dx=(at.X-origin.X)*mirror*factor,dy=(origin.Y-at.Y)*factor;
        if(vertical is 3 or 13)dy=-dy;
        SetValue(feature,originLook.Values[feature]+dx);
        if(vertical!=feature)SetValue(vertical,originLook.Values[vertical]+dy);
        notice=Looks.Features[feature]+"   /   "+Looks.Features[vertical];Redraw();
    }
    bool ShapeKey(KeyEventArgs e){
        switch(e.KeyCode){
            case Keys.F5:FaceFile(true);break;
            case Keys.F9:FaceFile(false);break;
            case Keys.Z when e.Control:StepLook(true);break;
            case Keys.Y when e.Control:StepLook(false);break;
            case Keys.S when e.Control:FaceFile(true);break;
            case Keys.H:Remember();look.Hair=!look.Hair;Redraw();break;
            default:return false;
        }
        return true;
    }
}
