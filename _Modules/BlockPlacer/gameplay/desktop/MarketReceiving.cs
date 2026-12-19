namespace BlockPlacer.Workshop;

internal sealed partial class KyotoKitchen
{
    void Receiving(){
        StockShelf(71218,218,154,0);
        // Refrigerated stock stands next to the wash bench. Doors face the packer.
        Anchor("cold-store:71222",2446,0,151);
        B(73,0,69,1195,84,622,stone);
        B(0,84,0,1341,1926,730,0x66706c);
        foreach(int a in new[]{15,678}){
            B(a,176,730,645,1779,69,0x9caaa4,2);
            B(a+55,354,799,535,1434,8,0x344a47);
            for(int j=0;j<5;j++){
                B(a+72,380+j*278,807,498,18,7,steel);
                for(int i=0;i<4;i++)B(a+86+i*122,398+j*278,807,103,160,5,Tone(j%2==0?teal:leaf,3*i));
            }
            B(a+(a==15?596:23),976,799,27,627,53,iron);
        }
        for(int i=0;i<28;i++)B(46+i*45,103,730,24,48,7,ink);
        Anchor("produce-wash",3802,0,167);
        B(31,0,79,2676,87,591,soot);
        B(5,87,0,2728,762,698,0x838b84);
        for(int j=0;j<4;j++){
            B(13+j*677,116,698,661,713,31,0xa6aba1);
            B(72+j*677,743,729,215,26,31,iron);
        }
        B(0,849,0,2738,51,724,0xbac1b9);
        B(2,900,0,2734,216,45,steel);
        B(209,900,126,865,9,520,iron);
        B(248,909,159,787,3,454,0x657876);
        B(597,912,370,79,4,79,ink,2);
        B(617,900,61,51,397,48,steel);
        B(617,1297,61,51,44,354,steel);
        B(621,1232,365,43,65,47,steel);
        for(int j=0;j<12;j++)B(1147+j*54,900,124,22,9,523,steel);
        B(1948,900,133,713,35,484,honey,2);
        B(1991,935,320,316,12,79,steel);B(2307,935,336,223,22,46,walnut);
        // Packing shelf against the partition, deliveries pass to its right.
        Anchor("parcel:71318",411,0,3317,2);
        for(int i=0;i<5;i++){
            int x=-3046+i*615;
            B(x,0,31,604,112,694,bark);
            for(int j=0;j<2+i%2;j++){
                int y=112+384*j;
                B(x+25,y,39,552,384,614,Tone(0xad7943,i*5));
                B(x+251,y+9,653,64,375,5,honey);
                B(x+54,y+144,653,146,151,4,ivory);
                for(int r=0;r<4;r++)B(x+73,y+166+r*31,657,random.Next(48,96),11,3,soot);
            }
        }
        Anchor("parcel:71717",195,0,8505);
        for(int i=0;i<2;i++){
            B(i*606,0,0,592,461,534,0x96603b);
            B(i*606+235,461,4,105,7,526,honey);
            B(i*606+53,239,534,160,146,9,ivory);
        }
    }
}
