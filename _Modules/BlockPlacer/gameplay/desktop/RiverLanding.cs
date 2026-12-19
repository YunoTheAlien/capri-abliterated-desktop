namespace BlockPlacer.Workshop;

internal sealed partial class KyotoKitchen
{
    // Walk out to the east at both river landings. The long axis of a
    // moored boat follows the current. Water level is 460 mm below the deck.
    internal static KyotoKitchen RiverPiers(){
        var kit=Blank();
        kit.FishingPier(33535,0);
        kit.FishingPier(35134,19000);
        kit.Rowboat(1920,4066,0x27546e);
        kit.Rowboat(4180,4066,0x316276);
        kit.Rowboat(4130,15066,0x805138);
        kit.Anchor("lines");
        foreach(int a in new[]{1920,4180}){
            kit.B(a-12,-66,4080,24,222,24,iron,2);
            kit.B(a-9,133,3612,18,19,476,0xc99f68);
        }
        kit.B(4119,-75,18841,22,232,22,iron,2);
        kit.B(4121,134,18852,18,18,628,0xc99f68);
        return kit;
    }
    void FishingPier(int key,int z){
        Anchor("dock:"+key,0,0,z);
        foreach(int s in new[]{368,1581,2312,3496})
            B(0,-235,s,6992,172,133,bark);
        for(int j=0;j<36;j++){
            int a=7000*j/36,b=7000*(j+1)/36;
            uint c=Tone(key==33535?0xa17c58u:0x897057u,random.Next(-12,13));
            B(a+2,-63,0,b-a-4,63,4000,c);
            foreach(int u in new[]{88,3702})B(a+62,-1,u,14,3,17,iron);
            for(int i=0;i<4;i++)B(a+random.Next(43,151),-1,448+i*738+random.Next(124),7,2,random.Next(97,515),Tone(c,17));
        }
        foreach(int s in new[]{147,3853})foreach(int a in new[]{388,3160,6492}){
            B(a-124,-838,s-120,248,1320,240,bark,2);
            B(a-134,402,s-133,268,99,266,iron,2);
            for(int i=0;i<3;i++)B(a-132,144+37*i,s-131,264,34,262,Tone(0xbc9a68,i*6),2);
        }
        foreach(int s in new[]{37,3874}){
            B(10,-7,s,6978,96,89,0x435854);
            for(int i=0;i<4;i++)B(824+1550*i,89,s+12,611,6,67,honey);
        }
        // Cast from the clear end. Cleats stay on the mooring side only.
        foreach(int a in new[]{1807,4012}){
            int v=key==33535?3554:402;
            B(a,0,v,248,42,135,iron);
            B(a+93,42,v+42,61,101,51,steel);
            B(a-21,143,v+35,290,42,68,iron,2);
        }
    }
    void Rowboat(int x,int z,uint paint){
        Anchor("skiff",x,0,z);
        int[] widths=[503,565,618,672,717,750,762,762,749,724,693,652,595,520,423,316,207,96];
        const int pitch=212;
        for(int i=0;i<widths.Length;i++){
            int w=widths[i],v=i*pitch;
            int rise=i>12?(i-12)*22:i<3?(3-i)*12:0;
            B(-w+32,-633,v,w*2-64,113,pitch,0x363e42);
            B(-w+69,-520,v+1,2*w-138,112,pitch-2,Tone(0x958571,i%4*4));
            if(w>414 && i>0)foreach(int k in new[]{-242,211})B(k,-408,v+2,31,21,pitch-4,walnut);
            foreach(int side in new[]{-1,1}){
                int a=side==1?w-69:-w;
                B(a,-520,v,69,384+rise,pitch,Tone(paint,i%5*3));
                B(a-8,-136+rise,v,85,47,pitch,Tone(0xbf955f,i%3*6));
                B(a-1,-348,v+2,71,23,pitch-4,cream);
                if(i>0 && widths[i-1]!=w){
                    int d=Math.Abs(w-widths[i-1]),h=Math.Max(w,widths[i-1]);
                    B(side>0?h-d-32:-h+4,-518,v-6,d+28,359,12,paint);
                }
            }
            if(i is 2 or 7 or 12){
                B(-w+69,-286,v,2*w-138,59,211,cedar);
                B(-w+76,-227,v+5,2*w-152,14,201,honey);
            }
        }
        B(-434,-408,0,868,287,43,paint);
        B(-430,-121,3,860,59,51,honey);
        B(-27,-408,3752,54,343,64,walnut);
        foreach(int side in new[]{-1,1}){
            int a=side*334;
            B(a-23,-213,515,46,46,2263,0xb49a71,2);
            B(a-79,-211,2778,158,41,393,0x927455,2);
            B(a-29,-216,929,58,54,157,iron,2);
            B(a-28,-216,517,56,54,133,walnut,2);
        }
    }
}
