using BlockPlacer.Gameplay;

namespace BlockPlacer.Workshop;

// The numeric order is the existing tame fitting file order. Zero means
// empty or hidden. A compact value keeps cache comparisons allocation free.
internal enum TameSlot { Head, Neck, Body, Back, Front, Hind, Feet, Collar, Charm, Harness, Pack, Saddle }

internal readonly record struct TameLook(ulong Bits)
{
    internal static bool Supported(Species k)=>k is Species.Harpy or Species.Wolfkin or Species.Centaur or
        Species.Arachne or Species.Lamia or Species.Siren;

    public bool CoversChest=>WorkshopWindow.CoversTameChest(this[TameSlot.Body]);
    public static bool HasVisual(Species kind,TameSlot slot)=>Supported(kind) && slot switch{
        TameSlot.Saddle=>kind==Species.Centaur,
        TameSlot.Feet=>kind is not (Species.Lamia or Species.Siren),
        TameSlot.Hind=>kind!=Species.Siren,
        _=>true
    };

    public static TameLook From(int[] slots){
        ulong bits=0;
        int hidden=slots.Length==13?slots[12]:0;
        for(int i=0;i<12;i++)if(slots[i]>=0 && (hidden & 1<<i)==0)
            bits|=(ulong)(slots[i]+1)<<(4*i);
        return new(bits);
    }
    public int this[TameSlot slot]=>(int)(Bits>>(4*(int)slot) & 15)-1;
    public bool Has(TameSlot slot)=>this[slot]>=0;

    public string Material(TameSlot slot,string colour){
        // Padded uses the authored palette. Keep the highlights and trim.
        if(colour.StartsWith('!') || colour is "#F7BB53" or "#FFFBF1" or "#EFE5D7")return colour;
        return this[slot] switch{
            1=>colour=="#522F29"?"#47291C":"#975633",
            2=>colour=="#522F29"?"#4B5360":"#A8B3BF",
            3=>colour=="#522F29"?"#975424":"#F4B536",
            4=>colour=="#522F29"?"#19597C":"#43D7E7",
            _=>colour
        };
    }
}
