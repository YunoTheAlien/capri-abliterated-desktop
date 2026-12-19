namespace BlockPlacer.Workshop;

internal sealed partial class KyotoKitchen
{
    void Carpentry(){
        Anchor("planing:191217",1040,0,1070);
        // A heavy planing beam on through-tenoned trestles. The working edge faces south.
        foreach(int x in new[]{221,2440}){
            B(x,0,0,217,104,758,bark);
            foreach(int z in new[]{76,540})B(x+34,104,z,149,531,142,walnut);
            B(x-15,635,16,247,89,727,elm);
            foreach(int z in new[]{87,552})B(x+50,717,z,116,47,119,walnut);
        }
        B(165,190,557,2558,127,102,cedar);
        B(0,724,0,2954,139,758,elm);
        B(0,724,758,2954,139,37,honey);
        for(int i=0;i<21;i++){
            B(i*134+61,790,795,38,38,4,bark,2);
            B(random.Next(12,1974),862,17+35*i,random.Next(173,891),3,4,Tone(elm,random.Next(-29,14)));
        }
        B(201,863,365,96,55,301,walnut);
        B(297,863,404,2423,46,208,pinewood);
        for(int i=0;i<6;i++)B(327+i*250,908,421+32*i,random.Next(357,985),3,5,elm);
        // Kanna and a ribbon of shavings coming off the plane.
        B(1654,909,436,293,84,133,cedar,2);
        B(1784,993,443,26,84,117,iron);
        B(1810,993,457,34,52,87,steel);
        for(int i=0;i<7;i++)B(1753-31*i,1001+12*i,483,31,13,61,ivory);
        for(int j=0;j<6;j++){
            int x=596+j*146;
            B(x,863,129,107,78,91,bark);
            B(x+12,941,135,83,49,77,Tone(steel,j*3));
        }
        // Face clamp, sliding bar and guide rods.
        foreach(int x in new[]{480,790})B(x,751,795,37,39,56,iron);
        B(421,679,851,464,172,36,walnut);
        B(602,724,887,91,92,29,iron,2);
        B(635,586,916,26,303,13,steel,2);
        // Tall hardware store in the middle bay, made to fit the two adjoining tops.
        Anchor("fittings:191220",4000,0,1090);
        B(30,0,12,940,120,563,dark);
        B(0,120,0,995,2020,604,walnut);
        B(0,2140,0,1000,60,648,elm);
        foreach(int x in new[]{24,508}){
            B(x,1041,604,463,1071,31,cedar);
            B(x+28,1078,635,407,993,11,0x74462d);
            for(int i=0;i<8;i++)B(x+44+i*47,1095,646,12,950,7,elm);
            B(x+(x==24?398:29),1410,642,32,183,43,brass);
            for(int j=0;j<5;j++){
                int y=153+175*j;
                B(x,y,604,463,164,35,Tone(cedar,random.Next(-17,8)));
                B(x+151,y+67,639,171,46,19,iron);
                B(x+170,y+52,658,134,19,24,brass);
            }
        }
        // Boards are separated with stickers. The brackets face into the room.
        Anchor("boards:191317",1090,0,4950,1);
        foreach(int x in new[]{155,1280,2405}){
            B(x,0,10,103,1750,121,bark);
            B(x-31,0,131,165,113,495,walnut);
            for(int j=0;j<4;j++)B(x+6,203+j*385,131,91,73,475,iron);
        }
        for(int j=0;j<4;j++)for(int i=0;i<3;i++){
            int y=276+j*385+i*84;
            uint c=new[]{pinewood,cedar,elm,walnut}[j];
            B(39+i*9,y,159,2734-i*65,61,411,Tone(c,random.Next(-12,14)));
            foreach(int x in new[]{171,1297,2422})B(x,y+61,165,62,23,385,honey);
        }
        Anchor("offcuts:191617",1120,0,5230);
        B(0,0,0,660,81,591,bark);
        foreach(int x in new[]{0,619})B(x,81,0,41,562,591,walnut);
        foreach(int z in new[]{4,548})for(int i=0;i<4;i++)
            B(41,81+139*i,z,578,123,39,Tone(cedar,-9*i));
        for(int i=0;i<8;i++)for(int j=0;j<3;j++)
            B(60+i*65,81,71+j*151,56,random.Next(651,1397),116,Tone(elm,random.Next(-43,34)));
    }

    void FineJoinery(){
        Anchor("lattice:191418",2030,0,3040);
        // Woven sitting mat, edged in indigo. A low work board leaves room to kneel.
        B(0,0,0,1935,14,1870,0xb59e63);
        foreach(int x in new[]{0,1860})B(x,14,0,75,3,1870,indigo);
        for(int j=0;j<52;j++)B(75,13,13+35*j,1785,3,4,0xccb175);
        B(110,14,481,583,95,642,teal,2);
        B(161,109,531,482,15,540,0x426969,2);
        foreach(int z in new[]{209,1414})B(781,14,z,978,294,156,walnut);
        B(747,308,104,1046,85,1608,Tone(elm,8));
        // Fitting a paper screen. A rail remains loose with its paired tenons exposed.
        foreach(int z in new[]{187,1532})B(909,393,z,701,52,71,cedar);
        foreach(int x in new[]{909,1562})B(x,393,258,48,52,1274,elm);
        for(int i=0;i<5;i++)B(1047+i*105,393,258,15,24,1274,pinewood);
        for(int i=0;i<10;i++)B(957,417,307+i*127,605,21,16,pinewood);
        B(1670,393,292,55,42,1193,elm);
        foreach(int z in new[]{235,1485})B(1682,398,z,26,23,57,pinewood);
        // Chisels on a leather roll, with handles towards the cushion.
        B(144,14,1254,469,16,479,mulberry);
        for(int i=0;i<5;i++){
            int x=181+i*83;
            B(x,30,1312,45,44,157,walnut,2);
            B(x+6,30,1469,33,35,31,brass);
            B(x+8,30,1500,29,18,174,steel);
        }
        B(187,14,104,288,36,235,iron,2);
        B(304,50,188,39,707,41,brass);
        B(343,715,191,503,42,37,iron);
        B(776,637,133,143,78,162,teal,2);
        B(743,587,107,213,50,212,teal,2);
        B(770,572,138,160,15,153,0xffdd89);
    }
    void SampleChest(){
        // Show the finished work facing into the shop, along the south wall.
        Anchor("display:191721",6980,0,6960,2);
        B(36,0,44,1580,116,524,bark);
        B(0,116,0,1650,649,614,walnut);
        B(-10,765,-13,1670,75,648,elm);
        for(int j=0;j<2;j++)for(int i=0;i<4;i++){
            int a=31+400*i,y=147+302*j;
            B(a,y,614,387,284,33,Tone(mulberry,random.Next(-8,12)));
            B(a+147,y+121,647,127,58,23,ink);
            B(a+167,y+101,670,92,31,13,brass);
        }
        foreach(int x in new[]{129,616}){
            B(x,840,167,387,244,291,cedar);
            B(x-8,1084,161,403,30,303,pinewood);
            foreach(int a in new[]{0,358})B(x+a,840,458,29,244,6,walnut);
            B(x+161,1005,458,65,78,13,brass);
        }
        B(1180,840,134,441,33,351,indigo);
        B(1290,873,295,247,77,66,honey);
        B(1266,950,288,284,95,83,walnut);
        B(1317,1045,301,44,77,59,pinewood);
        B(1436,1045,301,44,77,59,pinewood);
        Anchor("maple:191523",7485,0,4520);
        B(-178,0,-173,356,97,346,bark,2);
        for(int j=0;j<5;j++)B(-187-j*12,97+j*73,-182-j*12,374+j*24,73,364+j*24,Tone(teal,j*6),2);
        B(-210,462,-210,420,31,420,dark,2);
        B(-43,493,-35,86,1008,70,bark,2);
        foreach(var (x,z,y) in new[]{(-229,72,816),(168,-128,944),(-117,-155,1086),(193,146,1183),(-181,91,1325),(65,-49,1464)}){
            B(Math.Min(0,x),y,-8,Math.Abs(x),33,27,walnut);
            B(x-17,y+19,Math.Min(0,z)-13,34,41,Math.Abs(z)+25,bark);
            B(x-176,y+60,z-121,352,77,242,0x883221,2);
            for(int j=0;j<4;j++)for(int k=0;k<3;k++){
                int a=x-172+j*87,b=z-133+k*89;
                int h=random.Next(44,109);
                B(a,y+137,b,85,h,87,Tone(0xbd4921,random.Next(-26,26)),2);
                B(a+11,y+137+h,b+6,66,29,62,Tone(0xe0742f,random.Next(-29,14)),2);
            }
        }
    }
}
