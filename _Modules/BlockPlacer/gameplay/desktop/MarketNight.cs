using System.Numerics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media.Media3D;
using Quaternion=System.Numerics.Quaternion;
using BlockPlacer.Gameplay;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    static string ProjectCount(MarketBoard market)=>"Resident lanterns   ·   "+market.Ready+(market.Pattern==0?" ready":" lit");
    static void StallPanel(StackPanel panel,MarketBoard board,Action<MarketAction,int> send){
        if(board.Booking==null)return;
        panel.Children.Add(SectionBand("FESTIVAL STOCK",$"{board.Till} coins"));
        if(board.Manager)panel.Children.Add(Compact("Give one bundle from your pack to the village",13,muted));
        var bundles=new UniformGrid{Columns=2};
        for(int i=0;i<FestivalBoard.Basket;i++){
            int slot=i;
            var lot=FestivalBoard.LotFor(board.Day,i);
            string status=(board.Sold&(1<<i))!=0?"Sold":(board.Stock&(1<<i))!=0?"Ready":board.Manager?"Give":"Missing";
            string name=$"{status} {FestivalAmount(lot)}";
            if(status=="Give")bundles.Children.Add(VillageButton(name,()=>send(MarketAction.Stock,slot),false,ItemArt(lot.Item,19)));
            else bundles.Children.Add(WithIcon(ItemArt(lot.Item,19),Compact(name,13,status=="Ready"?gold:muted)));
        }
        panel.Children.Add(bundles);
        if(board.Manager && (board.Receive || board.Requested)){
            panel.Children.Add(VillageButton(board.Requested?"Stop stall deliveries":"Request spare bundles by courier",
                ()=>send(board.Requested?MarketAction.Stop:MarketAction.Request,-1)));
        }
        if(!board.Receive)panel.Children.Add(Compact("Market deliveries off",13,muted));
        else if(board.Requested)panel.Children.Add(Compact("Couriers can bring spare bundles until dawn",13,gold));
    }
    void MarketPanel(VillageLot lot,string note=""){
        if(!Land.Lots.Contains(lot) || lot.Phase!=BuildPhase.Open){Navigate(ActionId.Resume);return;}
        var town=Land.VillageOf(lot);
        var booking=Land.EventAt(lot);
        var body=SiteFrame("LANTERN NIGHT",564,lot);
        var panel=new StackPanel{Margin=new Thickness(8)};
        body.Children.Add(WornPanel(panel));
        var until=TimeSpan.FromSeconds(Land.UntilDusk);
        string time=until.TotalSeconds==0?"After dusk":$"Dusk in {until.Minutes}:{until.Seconds:00}";
        panel.Children.Add(SectionBand("LANTERN MARKET",time));
        panel.Children.Add(Text(Land.MarketStatus(lot),16,gold,true));
        var board=Land.MarketBoardFor(lot,Seat);
        if(board.Trader!=null)panel.Children.Add(Text($"Festival stalls   ·   Talk to {board.Trader}   ·   T, Y, 3, C",14,bright));
        if(board.Ready>0)panel.Children.Add(Text(ProjectCount(board),14,gold));
        if(booking!=null){
            var pair=new UniformGrid{Columns=2};
            foreach(var who in new[]{booking.West,booking.East}){
                var guest=Land.Members(town).SelectMany(l=>l.Staff).FirstOrDefault(t=>t.Identity==who);
                if(guest!=null)pair.Children.Add(WithIcon(VillagerIcon(guest,44,0),Compact(guest.Name,14,bright,true)));
            }
            if(pair.Children.Count>0)panel.Children.Add(pair);
        }
        if(booking is not {Pattern:>0}){
            panel.Children.Add(SectionBand("MARKET CHEST",lot.Receive?"Deliveries on":"Deliveries off"));
            foreach(var (kind,count) in Valley.LanternMaterials){
                int have=Land.Contents(lot.Store)!.GetValueOrDefault(kind);
                string name=kind==Fibre?"Fibre for one paper sheet":"Framed lantern";
                panel.Children.Add(RequiredRow(ItemArt(kind,31),name,$"{have} / {count}",have>=count));
            }
        }
        if(Land.Manages(lot,Seat)){
            void Run(bool result,string message){if(result)Changed();MarketPanel(lot,result?"":message);}
            if(booking==null && town.LastLanternDay!=Land.MarketDay && town.Lantern==null){
                panel.Children.Add(VillageButton("Book lantern night",()=>Run(Land.BookMarket(lot,Seat),"Check the host, aisle and other bookings"),true));
            }else if(booking is {Pattern:0}){
                if(town.Visit is {Lantern:true,Together:0}){
                    var choices=new UniformGrid{Columns=2};
                    foreach(var shape in new[]{1,2})choices.Children.Add(VillageButton(shape==1?"Cut a star":"Cut a leaf",
                        ()=>Run(Land.CutLantern(lot,Seat,Walker,shape),"Stand at the market sign and check supplies"),false,
                        BlockArt(LandView.PaperLantern(shape),36)));
                    panel.Children.Add(choices);
                    panel.Children.Add(Compact("One cutout uses the listed supplies. The lights stay until dawn.",13,muted));
                }else panel.Children.Add(VillageButton("Bring missing supplies",()=>
                    Run(Land.BringLanternSupplies(lot,Seat,Walker),"Stand by the sign with the missing supplies")));
                panel.Children.Add(VillageButton("Cancel gathering",()=>Run(Land.CallOffMarket(lot,Seat),"Booking changed")));
            }
        }
        StallPanel(panel,board,(action,slot)=>{
            if(board.Booking is not {} id)return;
            bool ok=action==MarketAction.Stock?Land.SupplyStall(lot,Seat,Walker,id,slot):
                Land.RequestStalls(lot,Seat,id,action==MarketAction.Request);
            if(ok)Changed();
            MarketPanel(lot,ok?"":"Check the booking and bring a complete bundle to the sign in Survival.");
        });
        if(note!="")panel.Children.Add(Text(note,13,gold,true));
        panel.Children.Add(VillageButton("Back",BuildingPanel));
        FitPanel(body,true);
    }
}

sealed partial class LandView
{
    // The same cutouts feed the conversation, sign and live market. No terrain
    // edits or collectible blocks are created by a temporary decoration.
    static readonly BlockDesign?[] lanterns=new BlockDesign?[34];
    internal static BlockDesign PaperLantern(int style)=>lanterns[style-1]??=Cutout(style);
    static BlockDesign Cutout(int style){
        var parts=ColonyBlocks.Shape(DecorLantern).Parts.ToList();
        string[] rows=style>2?PersonalPattern(style-3):style==1?["...#...","..###..","#######",".#####.","..###..",".##.##.",".#...#."]
                              :["....###","..#####",".####.#",".###.##",".##.##.",".####..","#......"];
        uint tint=style==1?0x9C3321u:style==2?0x275440u:style%2==0?0x532867u:0x153961u;
        for(int y=0;y<7;y++)for(int x=0;x<7;x++){
            if(rows[y][x]!='#')continue;
            int start=x;
            while(x<6 && rows[y][x+1]=='#')x++;
            foreach(float depth in new[]{.24f,.76f})
                parts.Add(new(new(.5f+(start+x-6)*.0335f,.4375f+(3-y)*.067f,depth),
                    new((x-start+1)*.067f,.067f,.025f),Quaternion.Identity,tint,0));
        }
        return new(parts.ToArray());
    }
    // Market props have translation transforms. Never feed their slots to
    // the rotating residents when a player walks into a busier street.
    readonly ModelVisual3D marketProps=new();
    static readonly BlockDesign?[] marketBeams=new BlockDesign?[3];
    void PlaceProp(int index,BlockDesign design,Cell at){
        var props=marketProps.Children;
        var mesh=DesignModel(design);
        if(index==props.Count){
            props.Add(new ModelVisual3D{Content=mesh,Transform=new TranslateTransform3D(at.X,at.Y,at.Z)});
            return;
        }
        var visual=(ModelVisual3D)props[index];
        if(visual.Content!=mesh)visual.Content=mesh;
        var move=(TranslateTransform3D)visual.Transform;
        if(move.OffsetX!=at.X)move.OffsetX=at.X;
        if(move.OffsetY!=at.Y)move.OffsetY=at.Y;
        if(move.OffsetZ!=at.Z)move.OffsetZ=at.Z;
    }
    void FinishMarkets(int count){
        var props=marketProps.Children;
        if(count==0 && props.Count==0)return;
        while(props.Count>count)props.RemoveAt(props.Count-1);
        if(count==0){
            if(fauna.Children.Contains(marketProps))fauna.Children.Remove(marketProps);
        }else if(!fauna.Children.Contains(marketProps))fauna.Children.Add(marketProps);
    }
    void ShowLanterns(MarketLights display,ref int count){
        var beam=(Tile)((int)DecorOakBeam+display.Style);
        for(int i=0;i<display.Lamps.Length;i++){
            if(display.Lamps[i]==0)continue;
            var at=display.Front+MarketLights.Hooks[i];
            PlaceProp(count++,PaperLantern(display.Lamps[i]),at);
            if((display.Beams&(1<<i))!=0)
                PlaceProp(count++,marketBeams[display.Style]??=ColonyBlocks.Shape(beam),at+new Cell(0,1,0));
        }
    }
}
