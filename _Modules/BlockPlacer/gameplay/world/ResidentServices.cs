using static BlockPlacer.Gameplay.Tile;
namespace BlockPlacer.Gameplay;

// Like Town's work offers, one confirmed exchange belongs to the speaker.
// Lock the exact pack payment into the quote, including mixed glass batches.
public sealed record ServiceOffer(Cell Workplace,Tile Product,Tile Material,bool Ready,int Shards=0,Tile Firing=Air)
{
    public ExplorerState.Formula? Recipe(){
        if(!Valley.Inside(Workplace) || !Valley.ServiceProduct(Product))return null;
        var recipe=ExplorerState.Recipes[Product];
        int fuel=Array.FindIndex(recipe.Parts,p=>p.Heat);
        if(fuel>=0){
            if(!recipe.Parts[fuel].Choices.Contains(Firing))return null;
            var parts=recipe.Parts.ToArray();
            parts[fuel]=parts[fuel] with{Choices=[Firing]};
            recipe=recipe with{Parts=parts};
        }else if(Firing!=Air)return null;
        if(Shards!=0){
            var batch=recipe.Parts[0];
            if(Product!=Glass || Material!=Sand || Shards<0 || Shards>=batch.Count)return null;
            return recipe with{Parts=[new(batch.Count-Shards,Sand),new(Shards,Shard),..recipe.Parts.Skip(1)]};
        }
        int slot=Array.FindIndex(recipe.Parts,p=>p.Choices.Length>1);
        if(slot<0)return Material==Air?recipe:null;
        if(!recipe.Parts[slot].Choices.Contains(Material))return null;
        var chosen=recipe.Parts.ToArray();
        chosen[slot]=chosen[slot] with{Choices=[Material]};
        return recipe with{Parts=chosen};
    }
}

public sealed partial class Valley
{
    internal static bool ServiceProduct(Tile product)=>product is Planks or Flour or Cobble || KitchenChoices.Contains(product) ||
        product!=Air && SmithChoices.Contains(product);

    ServiceOffer? ServiceAt(VillageLot lot,Tenant worker,ExplorerState player){
        Tile product=worker.Job switch{2=>lot.Bake,3=>lot.Smelt,4=>Flour,6=>Cobble,7=>Planks,_=>Air};
        if(product==Air || player.Creative || !worker.Named || lot.Phase!=BuildPhase.Open ||
            !lot.Staff.Any(t=>ReferenceEquals(t,worker)) || WorkPause(lot,worker)!=null ||
            !BesideOuting(player,WorkerAt(lot,worker)))return null;
        var bag=player.Supplies(this,nearby:false);
        var recipe=ExplorerState.Recipes[product];
        var variable=recipe.Parts.FirstOrDefault(p=>!p.Heat && p.Choices.Length>1);
        var firing=recipe.Parts.FirstOrDefault(p=>p.Heat);
        var material=variable==null?Air:bag.First(variable);
        int shards=product==Glass && material==Sand && player.Bag.ContainsKey(Shard)?
            Math.Min(player.Bag[Shard],Math.Max(0,recipe.Parts[0].Count-player.Bag.GetValueOrDefault(Sand))):0;
        return new(lot.Front,product,material,bag.Capacity(product,recipe)>0 && bag.CanReturnFuel(recipe,1),shards,firing==null?Air:bag.Available(firing)==0 && firing.Choices.Contains(CoalPiece)?CoalPiece:bag.First(firing));
    }
    public bool RequestService(VillageLot lot,Tenant worker,ExplorerState[] players,int seat,ServiceOffer offer){
        if(!CanTalk(lot,worker,seat) || seat>=players.Length || !offer.Ready)return false;
        var player=players[seat];
        if(ServiceAt(lot,worker,player)!=offer || offer.Recipe() is not {} recipe)return false;
        var bag=player.Supplies(this,nearby:false);
        if(bag.Capacity(offer.Product,recipe)<1 || !bag.CanReturnFuel(recipe,1))return false;
        bag.Pay(recipe,1,offer.Product);
        Collect(player,WorkerAt(lot,worker).Centre,offer.Product,recipe.Output);
        return true;
    }
}
