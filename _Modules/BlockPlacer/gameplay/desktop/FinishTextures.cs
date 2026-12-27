using BlockPlacer.Gameplay;

namespace BlockPlacer.Workshop;

internal static partial class ExplorerModel
{
    // One hand-drawn cut pattern per material, tinted with the plot palette.
    static readonly Dictionary<uint,char> surfaces=ColonyBlocks.TimberColours().ToDictionary(x=>x.Colour,x=>x.Material);
    static readonly string[] grain=[
        "...+++.....--...", "-----.....+.....", ".-....++........", "...........----.",
        "..---...........", ".....---..++....", "++......--....++", "...+++.....+++..",
        "......-------...", "----.....--..---", "....++++...--...", ".++....+........",
        ".....--...++....", "--...........---", "...++++....--...", ".......--......."
    ];
    static readonly string[] stone=[
        "..+++......---..", ".....+....--....", ".--...........++", "--.......+++....",
        "...+++..++.....-", "..........--....", "......--...---..", "..----..........",
        "....--........++", "++......++......", "..++.....++++...", ".....---........",
        ".....--.......--", "...+......---...", "++++...++.......", "......+++....--."
    ];
    // Large bricks pattern, the same courses and joints as the Stonecutter's large bricks, for masonry and fieldstone.
    static readonly string[] bricks=[
        "7899998798999625","6799876787997737","7776566898688638","8788786777647737",
        "9765776687865839","8876787786888819","8765777397677226","3313452332333354",
        "7986784498559998","6686440786566566","5588661856767545","7685861855567866",
        "5567552677676687","6567651779886666","6665631667875667","3113333421020044"
    ];
    static float FinishTone(uint colour,int x,int y,int axis){
        char material=surfaces.GetValueOrDefault(colour,colour switch{
            0xcb562e or 0xa54228=>'I',0x958f83=>'A',0x77756b=>'B',0x86827a=>'S',0x65645f=>'C',0x45646b=>'L',0x587635=>'O',_=>' '
        });
        static float Mark(char c)=>c=='-'?-.09f:c=='+'?.075f:0;
        float fleck=Mark(stone[y][x]);
        if(Carvings.Relief(colour) is {} carving){
            bool Raised(int i,int j)=>carving.Mask[15-(j&15)][i&15]=='#';
            bool face=Raised(x,y);
            float edge=face?(!Raised(x-1,y)||!Raised(x,y-1)?.13f:0):
                (Raised(x-1,y)||Raised(x,y-1)?-.14f:0);
            return (face?1.06f:.70f)+fleck+edge;
        }
        int seam=y%4;
        switch(material){
            case 'D':case 'E':case 'G':
                if(material=='D' && axis!=1)(x,y)=(y,x);
                float fibre=Mark(grain[y][x]);
                if(material=='D')return 1+fibre*1.35f+(y is 4 or 13?-.08f:0);
                return 1+fibre+(y%4==0?-.19f:y%4==1?.065f:0)+(y/4==2?.04f:0);
            case 'F':
                int ring=Math.Min(Math.Min(x,15-x),Math.Min(y,15-y));
                return 1+fleck*.55f+(ring is 1 or 4 or 7?-.16f:0);
            case 'I':case 'J':case 'K':
                int u=(x+y/4*4)%8;
                return 1+fleck*.75f+(seam==0?-.26f:seam==1?.09f:u==0?-.16f:0);
            case 'B':case 'S':return .7f+(bricks[y][x]-'0')*.05f;
            case 'A':case 'C':return 1+fleck+(y==0 || x==0?-.14f:y==1?.045f:0);
            case 'H':return 1+fleck*.45f;
            case 'L':return x+y is 11 or 12 or 16?1.24f:.96f;
            case 'O':return 1+fleck*2;
            default:return 1+fleck*.4f;
        }
    }
}
