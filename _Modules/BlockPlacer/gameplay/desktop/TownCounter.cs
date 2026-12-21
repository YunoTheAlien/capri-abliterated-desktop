using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using N=System.Numerics;

namespace BlockPlacer.Workshop;

internal sealed partial class TownLife
{
    internal record OfferLine(string Label,Func<string> Act);
    internal IEnumerable<OfferLine> Orders(){
        var g=Goods;var f=Field;
        int i=Project;
        if(i>=0){
            if(g.Stage[i]<3){
                int n=g.Stage[i];
                yield return new($"{Sites[i]} · {Builds[n]}\nYou {g.Paid[i]}/{n+2} {(i%2==0?"boards":"stone")}    Crew {g.Help[i]}/{n+1}\n"+
                    (g.Paid[i]<n+2?"Contribute one":"Install together"),()=>Contribute(i));
            }
            if(i==0){
                yield return new("Saw timber → "+(2+g.Stage[0])+" boards",()=>{
                    if(g.Timber<1)return "Bring timber.";
                    g.Timber--;Boards+=2+g.Stage[0];return "Cedar sawn.";
                });
                yield return new($"Buy board · 2 coins   /   {g.Planks} left",()=>{
                    if(g.Planks==0 || g.Coins<2)return "Short on boards or coins.";
                    g.Planks--;g.Coins-=2;Boards++;return "Board collected.";
                });
            }
            if(i==1){
                yield return new("Cut stone · once per day",()=>{
                    if(g.Mined==Day)return "Come back tomorrow.";
                    g.Mined=Day;g.Stone+=2+g.Stage[1];return "Stone cut.";
                });
                yield return new($"Buy ore · 2 coins   /   {g.Iron} left",()=>{
                    if(g.Iron==0 || g.Coins<2)return "Short on ore or coins.";
                    g.Iron--;g.Coins-=2;Ore++;return "Ore collected.";
                });
            }
            if(i==2)yield return new($"Supply one board · earn {1+g.Stage[2]/2} coins",()=>{
                if(Boards==0 || g.Planks>=12)return "No boards or the rack is full.";
                Boards--;g.Planks++;g.Coins+=1+g.Stage[2]/2;return "Delivered to the timber rack.";
            });
            if(i==3){
                yield return new("Smelt ore → "+(1+g.Stage[3])+" iron",()=>{
                    if(Ore==0)return "Bring ore.";
                    Ore--;g.Bars+=1+g.Stage[3];return "Iron poured.";
                });
                yield return new($"Forge blade   /   tier {g.Blade}",()=>Forge(false));
                yield return new($"Forge rod   /   tier {g.Rod}",()=>Forge(true));
            }
        }
        if(AtPost("pier",2) || AtPost("boat",2))yield return new("Cast fishing rod",CastLine);
        if(AtPost("fruit"))yield return new($"Pick orchard fruit   /   {f.Fruit} left",PickFruit);
        if(InPen){
            yield return new("Feed hens · 1 grain",Feed);
            yield return new($"Gather eggs   /   {f.Eggs}",()=>{
                if(f.Eggs==0)return "Empty nests.";
                Snacks+=f.Eggs;f.Eggs=0;return "Eggs packed.";
            });
        }
        if(NearBeds){
            yield return new($"Choose seed   /   {Seeds[f.Seed]}"+(Best[f.Seed]==Season?"  ★":""),()=>{
                f.Seed=(f.Seed+1)%9;return "★ grows faster this season. Point and use F.";
            });
            if(!f.Drip)yield return new("Fit irrigation · 2 boards + iron",Drip);
        }
        if(AtPost("produce") || AtPost("aisle")){
            yield return new($"Buy vegetables · 2 coins   /   {Produce} left",()=>{
                if(Produce==0 || g.Coins<2)return "Short on produce or coins.";
                Produce--;g.Coins-=2;Snacks++;return "Vegetables packed.";
            });
            yield return new("Buy three seeds · 1 coin",()=>{
                if(g.Coins<1)return "Bring a coin.";
                g.Coins--;f.Grain+=3;return "Seed and grain packed.";
            });
            yield return new($"Sell a catch · 3 coins   /   {g.Fish} caught",()=>{
                if(g.Fish==0 || Meals>=6)return "No fish or the kitchen is full.";
                g.Fish--;Meals++;g.Coins+=3;return "Delivered to the kitchen.";
            });
            for(int k=0;k<9;k++){
                int crop=k;
                if(f.Basket[k]>0)yield return new($"Sell {Seeds[k]} · 3 coins   /   {f.Basket[k]} held",()=>{
                    if(Produce+(f.Crate?1:0)>=8 || f.Basket[crop]==0)return "No space or no crop.";
                    f.Basket[crop]--;Produce++;g.Coins+=3;return "Stocked at Lucy’s.";
                });
            }
        }
        if(AtPost("kitchen") || AtPost("kettle") || AtPost("tray")){
            bool tea=AtPost("kitchen");
            yield return new((tea?$"Orchard tea   /   {Cups}":$"Fish lunch   /   {Meals}")+" left · 1 coin",()=>{
                if(g.Coins<1 || (tea?Cups:Meals)==0)return "Short on stock or coins.";
                if(tea)Cups--;else Meals--;
                g.Coins--;Snacks++;return "Packed for the road.";
            });
        }
    }
}

internal sealed partial class ForestWalk
{
    readonly StackPanel desk=new(){Margin=new(15)};
    readonly ScrollViewer ledger=new(){Width=300,Visibility=Visibility.Collapsed,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
    readonly ModelVisual3D works=new(),tool=new(),birds=new();
    readonly ModelVisual3D[] hens=[new(),new()];
    int built=-1;
    float swing;
    void OpenOrders(){
        decorating=false;sample.Content=null;cursorPiece=null;
        ledger.Visibility=ledger.Visibility==Visibility.Visible?Visibility.Collapsed:Visibility.Visible;
        held.Clear();if(ledger.Visibility==Visibility.Visible)Orders();
        UpdateView(false);
    }
    void Orders(){
        desk.Children.Clear();
        void Text(string s,bool header=false)=>desk.Children.Add(new TextBlock{Text=s,TextWrapping=TextWrapping.Wrap,
            Foreground=header?Brushes.BurlyWood:Brushes.AntiqueWhite,FontSize=header?18:14,Margin=new(0,6,0,9)});
        void Button(string s,Action call){
            var b=new Button{Content=s,HorizontalContentAlignment=HorizontalAlignment.Left,Padding=new(8),Margin=new(0,2,0,3),
                BorderThickness=new(0),Background=new SolidColorBrush(Color.FromRgb(57,78,72)),Foreground=Brushes.FloralWhite,Focusable=false};
            b.Click+=(_,_)=>call();desk.Children.Add(b);
        }
        var g=Life.Goods;
        Text(TownLife.Seasons[Life.Season]+"   /   Day "+Life.Day,true);
        Text($"{g.Coins} coins   ·   {Life.Field.Grain} seed   ·   {Life.Snacks} food\n{g.Timber} logs   ·   {Life.Boards} boards   ·   {g.Stone} stone\n{Life.Ore} ore   ·   {g.Bars} iron   ·   {g.Fish} fish");
        Button("Close    B",OpenOrders);
        if(decorating){
            Button("‹   Back to work",()=>{decorating=false;sample.Content=null;cursorPiece=null;Orders();});
            Text("Furniture   /   "+KyotoKitchen.Rooms[room],true);
            Button("Next room   ›",()=>{room=(room+1)%8;item=room*6;Orders();});
            for(int j=0;j<6;j++){
                int k=room*6+j;
                Button((item==k?"◆   ":"     ")+KyotoKitchen.Pieces[k],()=>{item=k;Orders();});
            }
            Button($"Rotate   {turn*90}°    R",()=>{turn=(turn+1)%4;Orders();});
            Text("Point at a clear floor square within five metres. Click to place for one board. Right click to lift and recover the board. The west garden also takes furniture.");
            return;
        }
        if(Route==null && Life.Player.X< -36 && Life.Player.Z<11)
            Button("Furniture    /    48 designs",()=>{decorating=true;Orders();});
        Text("Nearby",true);
        var orders=Life.Orders().ToArray();
        foreach(var o in orders)Button(o.Label,()=>{
            string result=o.Act();
            if(result.StartsWith("Fresh catch")){heading=90;Swing("rod");}
            if(result=="Stone cut." || result.StartsWith("Blade forged"))Swing("pick");
            Say(result);Orders();UpdateView(false);
        });
        if(orders.Length==0)Text("Walk to a station, then open B. Try the log carriage, quarry cutting yard, smithy, joinery, market, pier, laying barn or orchard.");
        Text("Workshop projects",true);
        for(int i=0;i<4;i++)Text(TownLife.Sites[i]+"   "+g.Stage[i]+" / 3");
        Text($"Grocer   {Life.Produce} / 8     Kitchen   {Life.Meals} / 6\nTea   {Life.Cups} / 3     Mill   {g.Planks} / 12\nQuarry   {g.Rock} stone   ·   {g.Iron} ore");
    }
    void Swing(string kind){
        swing=kind=="rod"?1.3f:.46f;
        tool.Content=ForestDistrict.Paint(KyotoKitchen.HandTool(kind).Parts);AnimateTool(0);
    }
    internal void AnimateTool(float dt){
        if(swing<=0)return;
        swing-=dt;
        if(swing<=0){tool.Content=null;return;}
        var p=world.Player.Feet;
        var m=Matrix3D.Identity;
        m.Rotate(new Quaternion(new(1,0,0),12+65*Math.Sin(Math.Min(1,swing/.46)*Math.PI)));
        m.Translate(new(-.34,.87,.16));
        m.Rotate(new Quaternion(new(0,1,0),heading));
        m.Translate(new(p.X,p.Y-KyotoKitchen.Floor,p.Z));tool.Transform=new MatrixTransform3D(m);
    }
    bool YardBlocked(N.Vector3 from,N.Vector3 to){
        for(int i=0;i<4;i++){
            int n=Life.Goods.Stage[i];if(n==0)continue;
            var (x,z)=KyotoKitchen.Yards[i];
            bool Inside(N.Vector3 p)=>p.X-x*.001f>-.31f && p.X-x*.001f<(n==3?2.41f:1.52f) &&
                p.Z-z*.001f is >-.31f and <1.08f;
            if(Inside(to) && !Inside(from))return true;
        }
        return false;
    }
    void WorkView(){
        bool hidden=Route!=null || world.Player.Feet.Y<KyotoKitchen.Floor-.3;
        int mask=hidden?-2:Life.Goods.Stage.Aggregate(Life.Field.Drip?1:0,(n,k)=>4*n+k);
        if(mask!=built){
            built=mask;works.Children.Clear();birds.Children.Clear();
            if(!hidden){
                void Add(KyotoKitchen q)=>works.Children.Add(new ModelVisual3D{Content=ForestDistrict.Paint(q.Parts)});
                if(Life.Field.Drip)Add(KyotoKitchen.Pipes());
                for(int i=0;i<4;i++)if(Life.Goods.Stage[i]>0)Add(KyotoKitchen.Extension(i,Life.Goods.Stage[i]));
                for(int i=0;i<2;i++){
                    hens[i].Content??=ForestDistrict.Paint(KyotoKitchen.Hen(i).Parts);
                    birds.Children.Add(hens[i]);
                }
            }
        }
        if(hidden)return;
        for(int i=0;i<2;i++){
            double t=Life.Clock*.38+i*2.4;
            var m=Matrix3D.Identity;
            m.Rotate(new Quaternion(new(0,1,0),Math.Cos(t)*63));
            m.Translate(new(-40.1+i*2+Math.Sin(t)*.62,0,14.55+Math.Sin(t*.76)*.72));
            hens[i].Transform=new MatrixTransform3D(m);
        }
    }
}
