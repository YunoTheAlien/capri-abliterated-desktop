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
    static float FinishTone(uint colour,int x,int y,int axis){
        char material=surfaces.GetValueOrDefault(colour,colour switch{
            0x958f83=>'A',0x77756b=>'B',0x65645f=>'C',0x45646b=>'L',0x587635=>'O',_=>' '
        });
        static float Mark(char c)=>c=='-'?-.09f:c=='+'?.075f:0;
        float fleck=Mark(stone[y][x]);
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
            case 'A':case 'C':return 1+fleck+(y==0 || x==0?-.14f:y==1?.045f:0);
            case 'B':return 1+fleck*1.25f+(y is 0 or 8 || (x+(y/8)*7)%16==0?-.21f:0);
            case 'H':return 1+fleck*.45f;
            case 'L':return x+y is 11 or 12 or 16?1.24f:.96f;
            case 'O':return 1+fleck*2;
            default:return 1+fleck*.4f;
        }
    }
}
