using BlockPlacer.Gameplay;

namespace BlockPlacer.Workshop;

sealed partial class LandView
{
    // Scratch space for one region. A mask contains only already exposed faces
    // on one plane. Consume it before the next region, keeping world cells intact.
    readonly BlockFaces blockFaces=new();
    sealed class BlockFaces
    {
        readonly Tile[] mask=new Tile[6*16*256];
        readonly bool[] touched=new bool[6*16];
        public void Add(Tile t,int face,int x,int y,int z){
            x&=15;y&=15;z&=15;
            int plane=face*16+(face<2?y:face<4?x:z);
            int row=face<2?z:y,col=face is 2 or 3?z:x;
            mask[plane*256+row*16+col]=t;
            touched[plane]=true;
        }
        public void Draw(Batch b,int x,int y,int z){
            for(int plane=0;plane<touched.Length;plane++){
                if(!touched[plane])continue;
                touched[plane]=false;
                var cells=mask.AsSpan(plane*256,256);
                int face=plane/16,slice=plane%16;
                for(int i=0;i<256;i++){
                    var t=cells[i];
                    if(t==Tile.Air)continue;
                    int u=i%16,v=i/16,w=1,h=1;
                    while(u+w<16 && cells[i+w]==t)w++;
                    while(v+h<16){
                        int row=i+h*16,k=0;
                        while(k<w && cells[row+k]==t)k++;
                        if(k<w)break;
                        h++;
                    }
                    for(int r=0;r<h;r++)cells.Slice(i+r*16,w).Clear();
                    string texture=Face(t,face);
                    if(face<2)b.Quad(texture,face,x+u,y+slice,z+v,w,1,h,true);
                    else if(face<4)b.Quad(texture,face,x+slice,y+v,z+u,1,h,w,true);
                    else b.Quad(texture,face,x+u,y+v,z+slice,w,h,1,true);
                }
            }
        }
    }
}
