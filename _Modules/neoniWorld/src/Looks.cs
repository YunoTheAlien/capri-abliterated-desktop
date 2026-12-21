using System.Text.Json;
namespace NeoniWorld;

// All measurements are in the neutral mesh's metre space. Every edit starts from that mesh.
sealed class Looks {
    public static readonly string[] Groups=["Face","Eyes","Profile","Build","Hair"];
    public static readonly string[] Features=[
        "Face width","Cheeks","Jaw width","Chin length","Chin width","Face length",
        "Eye spacing","Eye height","Eye size","Eye tilt","Brow height","Iris size",
        "Nose width","Nose length","Nose depth","Mouth width","Mouth height","Smile",
        "Shoulders","Ribcage","Waist","Hips","Leg width","Stature",
        "Volume","Length","Fringe","Hair colour","Tip colour","Eye colour"];
    // Humanoit 1.1 outline parameters, mapped to this mesh's six local controls.
    // See THIRD-PARTY-NOTICES.txt. Omitted source controls have neutral values.
    public static readonly string[] Outlines=["Oval","Round","Square","Heart","Diamond","Long"];
    public void Outline(int index){
        (float round,float temple,float width,float taper,float flare,float slope)=index switch {
            0=>(26,15,15,52,-34,34),1=>(45,40,70,-26,20,58),2=>(0,30,10,-78,85,-62),
            3=>(35,76,46,83,-61,23),4=>(0,-58,86,52,-40,5),5=>(0,-30,-72,23,-32,-69),
            _=>throw new ArgumentOutOfRangeException(nameof(index))
        };
        Values[0]=width*.008f;Values[1]=temple*.008f;Values[2]=flare*.008f;
        Values[3]=-slope*.004f;Values[4]=-taper*.008f;Values[5]=-(round+slope*.5f)*.008f;
    }
    public float[] Values {get;set;}=new float[Features.Length];
    public bool Hair {get;set;}=true;
    public bool Before {get;set;}
    public Looks Copy()=>new(){Values=[..Values],Hair=Hair,Before=Before};
    public static Looks Decode(string json){
        var m=JsonSerializer.Deserialize<Looks>(json);
        if(m?.Values?.Length!=Features.Length||m.Values.Any(t=>!float.IsFinite(t)||Abs(t)>1))
            throw new InvalidDataException("Invalid face controls");
        m.Before=false;
        return m;
    }
    static float Falloff(float d,float radius){
        float x=Max(0,1-Abs(d)/radius);
        return x*x*(3-2*x);
    }
    public V Apply(V v,int tag,bool iris=false){
        if(Before)return v;
        float[] t=Values;
        float x=v.X,y=v.Y-.047f,z=v.Z,a=Abs(x),sign=Sign(x);
        float dx=0,dy=0,dz=0;
        if(tag==2){
            float vol=(t[24]>0?.115f:.04f)*t[24];
            dx=x*vol;
            dz=(z+.021f)*vol;
            dy=Max(0,1.52f-y)*t[25]*-.38f+Max(0,y-1.54f)*vol;
            if(z>.042f)dy+=t[26]*.025f*Falloff(y-1.46f,.125f)*Falloff(x,.165f);
        }else if(tag>=3){
            float face=Falloff(y-1.421f,.163f);
            float jaw=Falloff(y-1.358f,.075f);
            float chin=Falloff(y-1.314f,.066f);
            dx=x*(.104f*t[0]*face+.163f*t[2]*jaw+.25f*t[4]*chin);
            dy=(y-1.474f)*.1f*t[5]-.016f*t[3]*chin;
            if(tag!=7){
                float cheek=Falloff(a-.066f,.055f)*Falloff(y-1.397f,.049f)*Falloff(z-.065f,.085f);
                dx+=sign*t[1]*.011f*cheek;
                dz+=t[1]*.009f*cheek;
                float eye=tag is 3 or 8?1:Falloff(y-1.427f,.056f)*Falloff(z-.092f,.085f)*Math.Clamp((a-.006f)/.019f,0,1);
                dx+=sign*eye*(.011f*t[6]+(a-.048f)*(.23f*t[8]+(iris?.23f*t[11]:0)));
                dy+=eye*(.012f*t[7]+(y-1.427f)*(.39f*t[8]+(iris?.24f*t[11]:0))+(a-.048f)*.27f*t[9]);
                if(tag==4)dy+=.014f*t[10];
                if(tag is 5 or 6){
                    float nose=Falloff(x,.028f)*Falloff(y-1.398f,.042f)*Falloff(z-.113f,.048f);
                    dx+=x*.65f*t[12]*nose;
                    dy-=.009f*t[13]*nose;dz+=.018f*t[14]*nose;
                    float lip=tag==5?1:Falloff(y-1.366f,.028f)*Falloff(z-.093f,.043f)*Falloff(x,.062f);
                    dx+=x*.27f*t[15]*lip;
                    dy+=lip*(.008f*t[16]+.009f*t[17]*Min(1,a/.03f));
                    if(tag==5)dz+=.002f-.0038f*(a/.03f)*t[15];
                }
            }
        }else if(tag==0){
            float ax=Falloff(y-1.186f,.165f),rib=Falloff(y-1.113f,.147f),
                  waist=Falloff(y-.968f,.153f),hip=Falloff(y-.714f,.213f),leg=Falloff(y-.423f,.48f);
            float arm=Math.Clamp((a-.135f)/.06f,0,1)*Falloff(y-.99f,.5f);
            dx=x*(ax*.135f*t[18]+(rib*.102f*t[19]+waist*.19f*t[20]+hip*.12f*t[21])*(1-.63f*arm));
            dz=z*(rib*.2f*t[19]+waist*.144f*t[20]+hip*.109f*t[21])*(1-.66f*arm);
            dx+=(x-sign*.082f)*leg*.162f*t[22];
            dz+=z*leg*.17f*t[22];
        }
        // Length is added through the legs so that eyes, hair, fin and tail travel together.
        dy+=Math.Clamp((y-.09f)/.545f,0,1)*.119f*t[23];
        return v+new V(dx,dy,dz);
    }
    public int Tint(int c,int tag){
        if(Before||tag is not (2 or 8))return c;
        bool aqua=(c&255)>(c>>16)+65;
        float blend=tag==8?Values[29]:aqua?Values[28]:Values[27];
        if(blend==0||tag==8&&!aqua)return c;
        int target=tag==8?(blend>0?0xc37825:0x79a25f):aqua?(blend>0?0xff86ac:0x795bce):(blend>0?0x9c4337:0x172b3e);
        float shade=Math.Clamp(((c>>16)+(c>>8&255)+(c&255))/(aqua?390f:202f),.44f,1.42f);
        int Part(int n)=>(int)float.Lerp(c>>n&255,Min(255,(target>>n&255)*shade),Abs(blend))<<n;
        return Part(16)|Part(8)|Part(0);
    }
}

static class LocalDesign {
    public static void Write(string file,object value){
        string path=Path.GetDirectoryName(file)!;
        Directory.CreateDirectory(path);
        string temp=Path.Combine(path,Guid.NewGuid()+".tmp");
        File.WriteAllText(temp,JsonSerializer.Serialize(value));
        if(!File.Exists(file))File.Move(temp,file);
        else{
            string hist=Path.Combine(path,"history");
            Directory.CreateDirectory(hist);
            File.Replace(temp,file,Path.Combine(hist,Path.GetFileNameWithoutExtension(file)+"-"+Guid.NewGuid()+".json"));
        }
    }
}
