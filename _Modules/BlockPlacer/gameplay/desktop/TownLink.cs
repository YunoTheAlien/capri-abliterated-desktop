using System.IO;
using System.Text;

namespace BlockPlacer.Workshop;

internal sealed partial class TownLife
{
    // The host owns the wallet and materials. A checkpoint may be older than
    // the last purchase in Dive, so always apply the host balances on entry.
    internal static TownLife Unpack(string packet,TownPaths roads){
        var a=packet.Split('|');
        if(a.Length!=10 || a[0]!="TR1")throw new InvalidDataException();
        int[] v=a.Skip(1).Take(8).Select(int.Parse).ToArray();
        if(v.Any(k=>k<0))throw new InvalidDataException();
        var life=a[9]==""?new TownLife(roads):Parse(Encoding.UTF8.GetString(Convert.FromBase64String(a[9])),roads);
        var g=life.Goods;
        g.Coins=v[0];g.Timber=v[1];g.Stone=v[2];life.Ore=v[3];life.Boards=v[4];g.Bars=v[5];life.Field.Grain=v[6];
        g.Blade=Math.Max(g.Blade,(v[7]&4)!=0?2:1);g.Rod=Math.Max(g.Rod,(v[7]&16)!=0?2:1);
        life.Blades=Math.Max(life.Blades,g.Blade);life.Rods=Math.Max(life.Rods,g.Rod);
        return life;
    }
    internal string Parcel()=>string.Join("|","TR1",Goods.Coins,Goods.Timber,Goods.Stone,Ore,Boards,Goods.Bars,
        Field.Grain,Convert.ToBase64String(Encoding.UTF8.GetBytes(Snapshot())));
}
