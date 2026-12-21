namespace NeoniWorld;

partial class Scene {
    void Coop(bool grid,int colour){
        // Tile zero is the foot of the ramp. The plus-Z edge always faces the access tile.
        Box(.5f,.025f,-.5f,1.98f,.05f,1.98f,0xc1aa68,0,13);
        foreach(int s in Signs){
            Box(.5f+s*.786f,.28f,-1,.1f,.56f,.103f,Cedar);
            Box(.5f+s*.786f,.28f,-.458f,.1f,.56f,.103f,Cedar);
        }
        Box(.5f,.51f,-.83f,1.771f,.111f,1.07f,Cedar,0,Wood);
        Box(.5f,1.037f,-.86f,1.648f,1,.95f,colour,0,Wood);
        for(int i=0;i<9;i++){
            Box(.5f,.607f+.106f*i,-.37f,1.67f,.091f,.061f,Shade(colour,1.28f),0,Wood);
            foreach(int s in Signs)Box(.5f+s*.839f,.607f+.106f*i,-.86f,.04f,.091f,.98f,Shade(colour,1.21f));
        }
        for(int j=0;j<7;j++)Box(.5f,1.555f+.06f*j,-.86f,1.65f,.067f,.96f-j*.137f,Oak);
        foreach(int s in Signs){
            Local(.5f,1.741f,-.86f+s*.3f,0,()=>{
                Box(0,0,0,1.916f,.106f,.784f,Indigo,.014f);
                for(int i=-5;i<=5;i++)Box(i*.174f,.067f,0,.032f,.037f,.783f,Slate);
                Box(0,0,s*.381f,1.93f,.146f,.057f,White);
            },.565f*s);
            Box(s*.276f,.892f,-.31f,.066f,.719f,.072f,White);
            Box(.5f+s*.807f,1.024f,-.334f,.067f,1.004f,.064f,White);
        }
        Box(.5f,1.967f,-.86f,1.958f,.129f,.141f,Slate,.024f);
        Box(0,.866f,-.307f,.488f,.642f,.049f,Dark);
        Box(0,1.243f,-.305f,.662f,.08f,.106f,White);
        Box(.87f,1.05f,-.316f,.591f,.458f,.094f,White);
        Box(.87f,1.05f,-.261f,.496f,.36f,.04f,Glass);
        for(int j=-1;j<=1;j++)Box(.87f+.129f*j,1.05f,-.235f,.024f,.36f,.032f,White);
        Local(0,.315f,.067f,0,()=>{
            Box(0,0,0,.58f,.057f,.926f,Oak,0,Wood);
            for(int j=-2;j<=2;j++)Box(0,.05f,j*.169f,.567f,.043f,.058f,Honey);
        },.55f);
        Pot(.96f,.06f,.125f,.214f,.097f,Iron,.252f,12);
        Pot(.96f,.157f,.125f,.229f,.029f,0xe0b44d,.206f,12);
        if(grid)Box(0,.08f,1,.955f,.018f,.955f,0x68d9c5);
    }
    void Crops(int seed){
        Box(.5f,.106f,-1,1.92f,.198f,2.9f,0x6a4836,0,13);
        foreach(int s in Signs){
            Box(.5f+s*.93f,.173f,-1,.088f,.32f,2.94f,Oak,.014f,Wood);
            Box(.5f,.173f,-1+s*1.435f,1.916f,.32f,.087f,Oak,.014f,Wood);
            foreach(int j in Signs)Box(.5f+s*.918f,.21f,-1+j*1.409f,.127f,.405f,.138f,Walnut);
        }
        for(int i=0;i<3;i++)for(int j=0;j<5;j++){
            float x=.5f+(i-1)*.551f,z=-1+(j-2)*.52f;
            Ball(x,.212f,z,.246f,.101f,.274f,0x896045,6);
            bool roots=(seed+i)%2==0;
            if(roots)Ball(x,.31f,z,.123f,.12f,.121f,0xe87931,7);
            for(int k=0;k<4;k++){
                float a=k*1.57f+.38f*j;
                Tube(new(x,.29f,z),new(x+.166f*Sin(a),.45f+Noise(seed+i*5+j)*.159f,z+.166f*Cos(a)),.088f,k%2==0?0x5d9245:0x8db550,.013f,5);
            }
            if(!roots)Ball(x,.43f,z,.14f,.127f,.146f,0xaac661,7);
        }
    }
}
