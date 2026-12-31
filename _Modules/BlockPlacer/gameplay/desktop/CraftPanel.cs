using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using BlockPlacer.Gameplay;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    static readonly Geometry minusShape=Geometry.Parse("M1,7 H17 V11 H1 Z"),
        plusShape=Geometry.Parse("M7,1 H11 V7 H17 V11 H11 V17 H7 V11 H1 V7 H7 Z");
    Tile product,jobItem,buildingProduct;
    int quantity,remaining,filter;

    string query="";
    double offset;

    bool CraftRunning=>ActiveWork!=null && State.Focused && State.Page==BlockPlacer.Gameplay.Page.Play;
    Tile Surface(){
        var t=Walker.Trace(Land)?.Kind;
        return t is Tile kind && Valley.Station(kind)?kind:Air;
    }
    void OpenCraft(){
        noticePanel.Visibility=Visibility.Collapsed;
        ClearCraft();
        var hit=Walker.Trace(Land);
        Cell? station=hit is {} h && Valley.Station(h.Kind)?h.Target:null;
        var work=station is Cell pos?Land.RestingPart(pos):null;
        if(work==null && suspended.Remove((Walker,station),out var stored) && stored.Accessible())work=stored;
        if(work!=null){
            if(!work.BelongsTo(Walker)){Notice("Anvil in use");return;}
            ActiveWork=work;SelectRecipe(work.Product);
            jobItem=work.Product;remaining=quantity=work.Count;
            if(work.Choices!=null)foreach(var pair in work.Choices)selectedParts[pair.Key]=pair.Value;
        }else SelectRecipe(Surface() switch{JoinerBench=>DecorOakBoards,Stonecutter=>DecorMasonry,MatterForge=>RunedPickHead,EtchingTank=>EtchedBoard,HandStone=>IronChisel,SolderBench=>MagiChip,Anvil or TripHammer=>IronGear,Oven=>Walker.Held() switch{
            Bark or Retort=>SealingPitch,
            var wood when Forest.Trunk(wood) || wood is Log or Birch or Starwood=>Charcoal,_=>Bread},
        Forge=>Walker.Held() switch{
            Retort or CoalPiece=>Coke,
            RawCopper or CopperGrit=>CopperIngot,
            RawGold or GoldGrit=>GoldIngot,
            RawTin or TinGrit=>TinIngot,
            RawZinc or ZincGrit=>ZincIngot,
            RawSilver or SilverGrit=>SilverIngot,
            RawNickel or NickelGrit=>NickelIngot,
            _=>ExplorerState.IsTongs(Walker.Held()) || Walker.Held()==Crucible?HotCrucible:IronIngot},Table=>Flagstone,Spot=>Walker.Supplies(Land).Ready(Hatchet)?Hatchet:Walker.Supplies(Land).Ready(Tile.Pick)?Tile.Pick:FlintAxeHead,_=>Spot});
        if(work==null && !Walker.Creative)buildingProduct=ExplorerState.BuildingProducts(Surface()).FirstOrDefault();
        OpenPanel(PanelId.Craft);
    }
    void ClearCraft(){
        showingParts=false;partFilter=0;partQuery="";selectedParts.Clear();DiscardBatch();
        buildingProduct=jobItem=product=Air;remaining=filter=0;quantity=1;
        query="";offset=0;
    }
    void FinishBatch(CraftWork work){
        bool ok=work.Finish();
        ReleaseTool();remaining=0;
        if(!ok){
            jobItem=Air;Notice("Materials or work surface changed");
            EndReveal();
        }else{
            if(Valley.CanPlace(jobItem) || GroupOf(jobItem)==1)Walker.Equip(jobItem);
            Changed();reveal=540;
            if(!Striking(work))implement.Content=null;
            RefreshPiece(work);
            DrawGuides(work);
        }
    }
    void EndReveal(){
        if(practice){BackToPractice();return;}
        DiscardBatch();
        panel=PanelId.Home;
        DrawBelt();OutdoorAim();
    }
    static int GroupOf(Tile t)=>AnimalFood.Recipes.ContainsKey(t)?4:t is BuilderHammer or FishingRod or Tile.Pick or IronPick or Shovel or Hoe or WateringCan or Hatchet or Clippers || WorkshopRecipes.Tool(t) || Wildlife.Crystals.ContainsKey(t)?1:Valley.CanPlace(t)?2:3;
    static string StationName(Tile t)=>t switch{JoinerBench or Stonecutter=>Label(t),MatterForge=>"Matter forge",TripHammer=>"Trip hammer",EtchingTank=>"Etching tank",Spot=>"Stone spot",Table=>"Work table",Oven=>"Stone oven",Forge=>"Forge",Anvil=>"Anvil",HandStone=>"Grindstone",SolderBench=>"Soldering bench",_=>"By hand"};
    static string WhereFound(Tile t)=>t switch{
        GearCasting=>"Pour into a gear mould",CosmicMushroom=>"Crystal Groves",StarShard=>"Star quartz · Basin",Carrot or Potato=>"Plant tuft drops",PrimeMeat=>"Large wildlife",
        Perch or Trout or SilverEel=>"Fish with seeds",Seeds=>"Wheat or tufts",
        Flint=>"Loose flint",Pebble=>"Loose rocks",Stick=>"Branches",Bark or Fibre or Litter=>"Branches or leaves",VineScraps=>"Vines",
        _ when Forest.Trunk(t) || t is Log or Birch or Starwood=>"Fell a tree",LooseGravel=>"Break gravel",Snowball=>"Break snow",
        LooseBrick=>"Fire clay",WoodAsh=>"Chop burnt logs",Limestone=>"Pale rock in high cliffs",Dirt=>"Dig soil or compost leaves and vine scraps",Clay=>"Riverbanks",Wheat=>"Wild wheat",
        Flower=>"Wildflowers",AnimalBone or RawMeat=>"Wildlife",Apple=>"Oak leaves",Mushroom=>"Mushroom patch",Berries=>"Berry bushes",Sand=>"Riverbanks",
        RawIron or RawCopper or RawGold or CoalPiece or >=RawTin and <=RawNickel=>"Mine ore",_=>""
    };
    static (DockPanel,StackPanel) StationColumns(StackPanel body){
        var columns=TableLine(267,0);columns.Height=406;
        var left=new DockPanel();var right=new StackPanel();
        At(columns,0,WornPanel(left));At(columns,1,WornPanel(right));body.Children.Add(columns);
        return (left,right);
    }
    static (Grid,TextBox,StackPanel) RecipeSearch(string query,string label="Search recipes"){
        var search=new TextBox{Text=query,Background=Ink("AE110C07"),Foreground=bright,CaretBrush=bright,
            FontSize=14,Padding=new Thickness(6,4,4,4),Margin=new Thickness(3),BorderBrush=rim};
        AutomationProperties.SetName(search,label);
        var hint=SearchHint(label);
        var finder=new Grid();finder.Children.Add(search);finder.Children.Add(hint);
        return (finder,search,hint);
    }
    void RecipeFilters(UniformGrid tabs,int filter,Action<int> choose){
        string[] groups=["All","Tools","Blocks","Items","Feed"];
        for(int i=0;i<groups.Length;i++){
            int g=i;
            object icon=g switch{
                1=>ItemArt(Tile.IronPick,24),
                2=>ItemArt(Tile.Brick,24),
                3=>ItemArt(Tile.CastGear,24),
                4=>ItemArt(Tile.WildTreat,24),
                _=>"All"
            };
            var tab=Pick(icon,()=>choose(g),filter==i);
            tab.ToolTip=groups[g];
            AutomationProperties.SetName(tab,groups[g]);
            tab.Padding=new Thickness(1);tab.FontSize=13;tab.MinHeight=26;
            tab.Margin=new Thickness(2,3,2,3);tabs.Children.Add(tab);
        }
    }
    static Button RecipeButton(FrameworkElement icon,string name,TextBlock status,bool selected,Action select){
        var row=new DockPanel();
        DockPanel.SetDock(status,Dock.Right);row.Children.Add(status);
        row.Children.Add(icon);
        var title=Compact(name,13,bright,true);
        title.TextTrimming=TextTrimming.CharacterEllipsis;row.Children.Add(title);
        var button=Pick(row,select,selected);
        button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        button.Padding=new Thickness(3,2,3,2);button.Margin=new Thickness(2);
        return button;
    }
    static void RecipePreview(StackPanel right,string name,string count,FrameworkElement icon,string purpose,params (string label,string value)[] details){
        var title=new DockPanel();
        var yield=Compact("× "+count,15,gold,true);
        DockPanel.SetDock(yield,Dock.Right);title.Children.Add(yield);
        title.Children.Add(Text(name.ToUpperInvariant(),16,bright,true));right.Children.Add(title);
        var info=TableLine(99,0);
        At(info,0,Plate(icon,1));
        var facts=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        facts.Children.Add(Compact(purpose,14,bright,true));
        void Fact(string name,string value){
            var row=TableLine(100,0);row.Height=20;
            At(row,0,Compact(name,13,muted));At(row,1,Compact(value,13));facts.Children.Add(row);
        }
        foreach(var detail in details)Fact(detail.label,detail.value);
        At(info,1,facts);right.Children.Add(info);
    }
    static void RecipeCaption(StackPanel right,string label){
        var text=Text(label,12,bright,true);text.Padding=new Thickness(5,2,1,2);
        text.Background=Ink("884D321A");text.Margin=new Thickness(2,2,2,1);right.Children.Add(text);
    }
    static Grid RequiredRow(FrameworkElement icon,string description,string requirement,bool ready){
        var row=TableLine(42,0,146);
        At(row,0,icon);
        var amount=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        amount.Children.Add(Compact(description,13,bright,true));
        amount.Children.Add(Compact(requirement,12,ChangeColour(ready?1:-1)));At(row,1,amount);
        return row;
    }
    static Grid ReusableTool(FrameworkElement icon,string name,int count,string? origin=null){
        var row=RequiredRow(icon,name,"Reusable",count>0);
        var source=Compact(count>0?count+" in pack":origin??"Missing",13,count>0?muted:ChangeColour(-1));
        source.HorizontalAlignment=HorizontalAlignment.Right;At(row,2,source);
        return row;
    }
    void CraftPanel(){
        Tile surface=Surface();
        var stock=Walker.Supplies(Land,true,ActiveWork?.NearbyFirst??false);
        bool powered=surface!=TripHammer || Walker.Trace(Land) is Contact drive && Land.Powered(drive.Target,Valley.HammerLoad);
        var body=new StackPanel{Width=660};
        var head=new DockPanel();
        var close=CloseScreen();
        DockPanel.SetDock(close,Dock.Right);head.Children.Add(close);
        head.Children.Add(Heading(surface==Spot?"STONE CRAFTING SPOT":StationName(surface).ToUpperInvariant(),"Craft"));
        body.Children.Add(head);
        var (left,right)=StationColumns(body);
        void Top(FrameworkElement e){DockPanel.SetDock(e,Dock.Top);left.Children.Add(e);}
        string destination=showingParts?"Craft":"Parts";
        var mode=CraftControl(ModeLabel(showingParts),destination,"Switch to "+destination,()=>{
            showingParts=!showingParts;
            CraftPanel();
        });
        mode.HorizontalAlignment=HorizontalAlignment.Left;
        Top(mode);
        if(showingParts){
            PartsList(left,right,surface,stock);
            FitPanel(body);return;
        }
        var (finder,search,hint)=RecipeSearch(query);Top(finder);
        var tabs=new UniformGrid{Rows=1};Top(tabs);
        var list=new StackPanel();
        var scroll=new ScrollViewer{Content=list,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
        left.Children.Add(scroll);
        scroll.ScrollChanged+=(_,_)=>{if(!showingParts && scroll.IsLoaded)offset=scroll.VerticalOffset;};
        bool first=true;
        void Refresh(bool reset){
            if(reset)offset=0;
            hint.Visibility=query.Length==0?Visibility.Visible:Visibility.Hidden;
            list.Children.Clear();tabs.Children.Clear();
            RecipeFilters(tabs,filter,g=>{filter=g;Refresh(true);});
            var matches=ExplorerState.Recipes.Keys.Where(t=>ExplorerState.OfferedAt(surface,t) && (filter==0 || GroupOf(t)==filter)
                && Label(t).Contains(query.Trim(),StringComparison.OrdinalIgnoreCase)).ToList();
            var building=Walker.Creative || remaining!=0 || ActiveWork!=null || filter is not (0 or 2)
                ?Array.Empty<Tile>():ExplorerState.BuildingProducts(surface)
                    .Where(t=>Label(t).Contains(query.Trim(),StringComparison.OrdinalIgnoreCase)).ToArray();
            if(!building.Contains(buildingProduct))buildingProduct=matches.Count==0?building.FirstOrDefault():Air;
            if(matches.Count!=0 && !matches.Contains(product))SelectRecipe(matches[0]);
            int index=matches.IndexOf(product)+building.Length;
            if(first && buildingProduct==Air && offset==0 && index>4)offset=(index-3)*46;
            first=false;
            foreach(var piece in building){
                var button=RecipeButton(BuildArt(piece,35),Label(piece),Compact("Select",12,gold,true),
                    buildingProduct==piece,()=>{buildingProduct=piece;Refresh(false);});
                AutomationProperties.SetName(button,Label(piece)+", building recipe");
                list.Children.Add(button);
            }
            foreach(var item in matches){
                var formula=ExplorerState.AtStation(surface,item,item==product?selectedParts:null);
                int missing=formula.Parts.Sum(p=>Math.Max(0,p.Count-stock.Available(p)))
                    +formula.Tools.Count(t=>!stock.HasTool(stock.ToolFor(item,t)));
                var status=Compact(missing>0?"Need "+missing:powered?"Ready":"No power",12,ChangeColour(missing==0 && powered?1:-1),true);
                string name=item==Spot?"Stone spot":Label(item);
                if(AnimalFood.Feeds.ContainsKey(item))name=name.Replace(" feed","").Replace("Medium ","Med. ");
                var button=RecipeButton(BuildArt(item,35),name,status,buildingProduct==Air && product==item,()=>{buildingProduct=Air;SelectRecipe(item);Refresh(false);});
                AutomationProperties.SetName(button,Label(item)+", recipe");
                OfferBinding(button,item);
                button.ToolTip=Label(item);
                list.Children.Add(button);
            }
            if(matches.Count==0 && building.Length==0)list.Children.Add(Text("No matching recipes",14,muted));
            var target=offset;
            if(!scroll.IsLoaded)scroll.Loaded+=(_,_)=>scroll.ScrollToVerticalOffset(target);
            scroll.ScrollToVerticalOffset(target);
            right.Children.Clear();
            if(buildingProduct!=Air)BoundaryOptions(right,buildingProduct,surface);
            else if(matches.Count!=0)RecipeDetails(right,surface,stock);
        }
        search.TextChanged+=(_,_)=>{query=search.Text;Refresh(true);};
        Refresh(false);FitPanel(body);
    }
    static string UseOf(Tile t)=>t switch{
        _ when CapacityRack.IsRack(t)=>$"+{CapacityRack.Level(t)} upgrade slots",
        CpuCard or MemoryCard or MagiDrive=>"Computer component",
        Charcoal=>"4 firings each · Oven or forge",Coke=>"12 firings each · Oven or forge",
        ChestTrolley=>"Lift and move a full chest",
        Retort=>"Reuse for coke and sealing pitch",SealingPitch=>"Seal buckets and rain barrels",
        MatterChamber=>"Glass core for the matter spewer",MatterCharge=>"One pulse per charge",
        MatterSpewer=>"7 damage · Mines into pack · 1 charge",
        SweptGuard=>"Reduces blade wear",BraidedGrip=>"Faster strikes",HeavyPommel=>"+1 damage · Slower strikes",
        CopperBlade or SteelBlade or RunedBlade=>"Sword blade",
        HotCrucible=>"Lift with empty tongs",Etchant=>"Etch a board in the tank",BlankBoard=>"Load with etching acid",EtchedBoard=>"Fit components at the soldering bench",
        Tongs=>"Carry a hot crucible",SandMould=>"Press a wooden gear into the sand",WoodWheel=>"Use as a wheel or make a gear",
        CustomBlock=>"Places your saved Block editor design",
        IronBlade=>"Draw the point and tang",SwordGrip=>"Wrap the handle",
        SwordGuard=>"Protect the grip",Pommel=>"Balance the blade",IronSword=>"Fit the hilt to the blade",
        Anvil=>"Hammer hot parts",SolderBench=>"Solder chips and boards",
        ChiselBlank or GearCasting=>"Finish at the grindstone",
        ChipCore=>"Fit leads at a soldering bench",
        SmithHammer=>"Shape hot metal",HandStone=>"Grind edges by hand",Crucible=>"Pour molten metal",
        IronChisel or StoneChisel=>"Cut gear teeth",WoodGear=>"Drive or casting pattern",IronGear or CastGear=>"Drives a clutch or fan",
        Axle or DriveBelt or Clutch=>"Transmit power",Steel=>"Hammer into plates",MetalPlate or Rivets=>"Assemble a case",
        CopperWire=>"Wire boards and cases",SolderIron=>"Join board components",MagiChip=>"Assemble circuit boards",
        ComputerCase or GraphicsCard or Motherboard=>"Desktop computer part",
        _ when Valley.CosmicStarter(t)=>"Plant on glow soil underground",
        BuilderHammer=>"Select and place blocks",
        FishingRod=>"Fish with wheat seeds",
        FishingHook=>"Reusable hook for a resident’s fishing trip",
        BarkPaper=>"Bind a book, fold birds or cut lantern shades",
        BreedingBook=>"Hold and right-click to compare coats and food",
        RiverKite=>"Fly together in the open on a clear day",
        CupGame=>"Two fired cups and a pebble for a table game",
        LanternFrame=>"Help a companion assemble a market lantern",
        _ when AnimalFood.Grind.TryGetValue(t,out var source)=>$"Power {Wildlife.Crystals[source].Power} · breeding spice",
        _ when AnimalFood.Feeds.ContainsKey(t)=>"Feed a tame · shorter rest",
        WildTreat or DinoTreat or CrystalTreat or RiverTreat=>"Breeding · one per parent",
        Spot=>"Shape stone and bind tools",Table=>"Dress stone and join timber",Tile.Pick=>"Mine rock and ore",
        Hatchet=>"Fell trees and split wood",Clippers=>"Collect plants intact",FlintAxeHead=>"Chip the axe edge",FlintPickHead=>"Chip the pick points",
        Tile.Chest=>"Store up to 12 stacks",Flagstone=>"Dressed paving stone",Clay=>"Bind loose bricks",
        Oven=>"Bake food and fire bricks",Forge=>"Smelt ore and cast alloys",Flour=>"Grind wheat for baking",
        SoulCrystal=>"Capture small wildlife",BlueCrystal=>"Capture foxes and small wildlife",
        RadiantCrystal=>"Capture with the highest power",Pedestal=>"Display a tame as a hologram",
        Bone=>"Break down an animal bone",LooseBrick=>"Fired clay for brickwork",IronPick=>"Mine rock and ore faster",
        Spear=>"Bind a point for longer reach",FlintPoint or CopperPoint or IronPoint or SteelPoint or RunedPoint=>"Fit to a spear",
        Hoe=>"Till grass, dirt or glow soil",WateringCan=>"Fill at water, then water a growing crop",
        RainBarrel or StandingBucket=>"Collect rain under open sky",
        FlintHoeHead or CopperHoeHead or IronHoeHead=>"Fit to a hoe",
        Shovel=>"Dig soil, sand, gravel, clay and snow",
        CopperShovelHead or IronShovelHead or SteelShovelHead or RunedShovelHead=>"Fit to a shovel",
        IronPickHead or CopperPickHead or SteelPickHead or RunedPickHead=>"Fit to a metal pick",
        IronAxeHead or SteelAxeHead or RunedAxeHead=>"Fit to a hatchet",
        IronIngot=>"Forge an iron pick head",CopperIngot=>"Shape copper roof tiles",GoldIngot=>"Refined gold",
        TinIngot=>"Cast bronze",ZincIngot=>"Cast brass or nickel silver",SilverIngot=>"Cast electrum",NickelIngot=>"Cast cupronickel or nickel silver",
        Brass=>"Shape a funnel",Bronze=>"Reinforce a hopper",Cupronickel=>"Line a train tank",Electrum=>"Make a soldering iron",
        NickelSilver or RoseGold=>"Reinforce a gold rack",
        Stick=>"Make handles and frames",_ when ExplorerState.Nourishment(t)>0=>"Restores "+ExplorerState.Nourishment(t)+" hunger",
        _=>"Building material"
    };
    void RecipeDetails(StackPanel right,Tile surface,ExplorerState.Sources stock){
        var formula=ExplorerState.AtStation(surface,product,selectedParts);
        int capacity=Math.Min(product==HotCrucible?1:CraftWork.ManualLimit,stock.Capacity(product,formula));
        quantity=ActiveWork?.Product==product?remaining:Math.Clamp(quantity,1,Math.Max(1,capacity));
        if(ExplorerState.PreviewTool(product,formula,stock) is {} edge){
            RecipePreview(right,ToolName(product,edge),quantity.ToString(),LandView.ToolIcon(product,81,edge.Head,edge.Hilt),
                (quantity>1?"First · ":"")+(edge.Damage>0?$"Damage   {edge.Damage}":Label(edge.Head)),("Strike",$"{edge.StrikeMs} ms"),("Durability",$"{edge.Remaining} / {edge.Maximum}"));
        }else RecipePreview(right,Label(product),stock.OutputFor(formula,quantity).ToString(),BuildArt(product,81),UseOf(product),
            ("Per craft",$"× {stock.OutputFor(formula,1)}"),("In pack",Walker.Bag.GetValueOrDefault(product).ToString()));
        RecipeCaption(right,"REQUIRED");
        var parts=new StackPanel();
        var bases=CapacityRack.IsRack(product) && surface==Table
            ?CapacityRack.Tiers.Where(t=>CapacityRack.Cost(t.Item,product).Length>0).Select(t=>t.Item).ToArray():[];
        int rows=formula.Tools.Length+formula.Parts.Length+(bases.Length>0?1:0);
        if(bases.Length>0){
            var choice=new ComboBox{Style=(Style)Resources["BoundaryPicker"],Height=32,Margin=new(2),MaxDropDownHeight=220,IsEnabled=ActiveWork==null,
                ItemsSource=new[]{"New"}.Concat(bases.Select(t=>"From "+CapacityRack.Name(t))).ToArray(),
                SelectedIndex=1+Array.IndexOf(bases,selectedParts.GetValueOrDefault(0))};
            System.Windows.Automation.AutomationProperties.SetName(choice,"Rack recipe");
            choice.SelectionChanged+=(_,_)=>{
                var index=choice.SelectedIndex;
                if(index<0)return;
                selectedParts.Clear();
                if(index>0)selectedParts[0]=bases[index-1];
                quantity=1;CraftPanel();
            };
            parts.Children.Add(choice);
        }
        if(rows>4 || ActiveWork!=null && rows>3){
            var scroll=new ScrollViewer{Content=parts,Height=ActiveWork==null?179:135,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
            scroll.Resources[typeof(ScrollBar)]=FindResource("FieldScroll");
            right.Children.Add(scroll);
        }else{parts.Height=rows==4?179:135;right.Children.Add(parts);}
        foreach(var required in formula.Tools){
            var tool=stock.ToolFor(product,required);
            bool local=ExplorerState.OfferedAt(surface,tool);
            string? origin=!local && ExplorerState.Recipes.TryGetValue(tool,out var recipe)?StationName(recipe.Station):null;
            var line=ReusableTool(ItemArt(tool,33),Label(tool),Walker.Bag.GetValueOrDefault(tool),origin);
            if(!stock.HasTool(tool) && local){
                var link=Pick(line,()=>{showingParts=false;SelectRecipe(tool);query="";filter=0;offset=0;CraftPanel();});
                link.Padding=new Thickness(1);link.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                link.ToolTip="View "+Label(tool);parts.Children.Add(link);
            }else parts.Children.Add(Plate(line,1));
        }
        for(int i=0;i<formula.Parts.Length;i++){
            var cost=formula.Parts[i];
            int have=stock.Available(cost),bag=stock.Carried(cost),need=cost.Count*quantity;
            var kind=stock.First(cost);
            string description=cost.Addition==WoodAsh?"Organic waste":cost.Heat?"Fuel":cost.Choices.Length>1 && cost.Choices.All(t=>Items.Has(t,"organic_waste"))?
                "Organic waste":cost.Choices.Length>1 && GroupOf(product)!=4 && !ToolStats.Modular(product)?SlotTitle(cost.Choices[0]):Label(kind);
            var row=RequiredRow(ItemArt(kind,33),description,cost.Heat?$"Use {need}":$"Need {need}",have>=need);
            string source=have==0?WhereFound(kind):have==bag?$"{bag} in pack":$"{bag} pack · {have-bag} {(stock.CabinetCount>0?"stored":"chest")}";
            bool sub=ExplorerState.OfferedAt(surface,kind) && need>have && kind!=Stick;
            if(!sub && need>have && WhereFound(kind)=="" && ExplorerState.Recipes.TryGetValue(kind,out var origin))
                source=(have>0?$"{have} · ":"")+StationName(origin.Station);
            if(cost.Heat){
                source=have==0?(cost.Choices.Contains(Planks)?"Use planks":"Use charcoal"):$"{have} firing{(have==1?"":"s")}";
                sub=false;
            }
            if(sub)source="Recipe  ›";
            var caption=Compact(source,13,sub?gold:muted);
            caption.HorizontalAlignment=HorizontalAlignment.Right;At(row,2,caption);
            if(sub){
                var link=Pick(row,()=>{showingParts=false;SelectRecipe(kind);query="";filter=0;offset=0;CraftPanel();});
                link.Padding=new Thickness(1);link.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                link.ToolTip="View "+Label(kind);parts.Children.Add(link);
                PartTarget(link,i);
            }else{
                var line=Plate(row,1);
                PartTarget(line,i);
                if(showingParts && partExpanded && partIndex==i)line.BorderBrush=gold;
                line.ToolTip=cost.Addition==WoodAsh?"4 plant scraps, or 3 + 1 wood ash":cost.Heat?string.Join(" · ",cost.Choices.Select(t=>$"{Label(t)} ×{Fuel.Value(t)}"))+
                    "\nUnused fuel returns to your pack.":string.Join(" or ",cost.Choices.Select(Label));
                parts.Children.Add(line);
            }
        }
        void Start(int n){
            if(remaining>0 || n<1 || n>capacity)return;
            if(formula.Station==Air){
                if(!Walker.Make(Land,product,n,selected:selectedParts))return;
                Walker.Equip(product);
            }else if(!Walker.CraftAt(Land,product,n,selected:selectedParts)){
                CraftPanel();return;
            }
            Changed();Navigate(ActionId.Resume);
        }
        if(ActiveWork is {} work){
            var row=TableLine(0,100);
            At(row,0,Compact(WorkStatus(work),13,bright,true));

            row.Height=40;right.Children.Add(row);
            RecipeCaption(right,"CRAFTING QUEUE");DrawJob(right);return;
        }
        var actions=TableLine(40,40,0,40,40,105);
        void QuantityButton(int i,string name,Geometry glyph,Action action,bool enabled){
            var icon=new System.Windows.Shapes.Path{Data=glyph,Width=18,Height=16,Stretch=Stretch.Uniform,
                Fill=gold,RenderTransformOrigin=new(.5,.5),IsHitTestVisible=false};
            if(i==4)icon.RenderTransform=new ScaleTransform(-1,1);
            var button=CraftControl(icon,name,name,action);
            button.IsEnabled=enabled;
            At(actions,i,button);
        }
        QuantityButton(0,"Minimum",Studio.jumpShape,()=>{quantity=1;CraftPanel();},quantity>1);
        QuantityButton(1,"Decrease",minusShape,()=>{quantity--;CraftPanel();},quantity>1);
        var num=Compact(quantity.ToString(),16,bright,true);num.HorizontalAlignment=HorizontalAlignment.Center;
        At(actions,2,num);
        QuantityButton(3,"Increase",plusShape,()=>{quantity++;CraftPanel();},quantity<capacity);
        QuantityButton(4,"Maximum",Studio.jumpShape,()=>{quantity=capacity;CraftPanel();},quantity<capacity);
        bool power=surface!=TripHammer || Walker.Trace(Land) is Contact h && Land.Powered(h.Target,Valley.HammerLoad);
        bool can=remaining==0 && capacity>=quantity && !Walker.Creative && power;
        bool assemble=showingParts && GroupOf(product)==1;
        if(Walker.Creative)At(actions,5,OptionButton("Use Survival",()=>{Walker.Creative=false;Changed();DrawBelt();CraftPanel();}));
        else{
            string label=(assemble?"Assemble ":"Craft ")+quantity;
            var make=CraftControl(ItemArt(BuilderHammer,25),label,can?label:power?"Missing materials or tools":"Needs shaft power",()=>Start(quantity));
            make.IsEnabled=can;make.BorderBrush=can?gold:wornEdge;
            At(actions,5,make);
        }
        right.Children.Add(actions);
        var footer=TableLine(90,0);footer.Margin=new Thickness(0,5,0,0);
        At(footer,0,Compact("Made at",13,muted));
        At(footer,1,Compact(power?StationName(surface):"Trip hammer · Needs shaft power",13,power?bright:gold,true));
        right.Children.Add(footer);
    }
    void DrawJob(StackPanel right){
        var queue=TableLine(38,0,82,75);
        At(queue,0,BuildArt(jobItem,34));
        var track=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        track.Children.Add(Compact(product==jobItem?remaining+" remaining":Label(jobItem)+"   × "+remaining,13,bright,true));
        var work=ActiveWork!;
        var progress=new ProgressBar{Height=7,Margin=new Thickness(4,3,4,0),Maximum=work.Required,
            Value=work.Required-work.Remaining,Foreground=gold,BorderBrush=rim,Background=Ink("241805")};
        track.Children.Add(progress);At(queue,1,track);
        var resume=Pick("Resume",ResumeOrder);
        resume.Padding=new Thickness(3);At(queue,2,resume);
        var stop=Pick("Cancel",()=>{work.Cancel();DiscardBatch();remaining=0;jobItem=Air;Changed();CraftPanel();});
        stop.Padding=new Thickness(3);At(queue,3,stop);
        right.Children.Add(queue);
    }
}
