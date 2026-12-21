using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using BlockPlacer.Gameplay;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    bool HoldingBook=>Walker.Held()==Tile.BreedingBook && (Walker.Creative || Walker.Bag.GetValueOrDefault(Tile.BreedingBook)>0);

    void ShowBreedingBook(){
        if(!HoldingBook){Navigate(ActionId.Resume);return;}
        new BookPages(body=>FitPanel(body),()=>Navigate(ActionId.Resume),Land.Animals.Tames(Seat)).Show();
    }

    internal sealed partial class SharedWindow
    {
        void ReadBook(){
            ReleaseInput();
            shade.Visibility=Visibility.Visible;
            new BookPages(body=>{
                body.Resources[typeof(ScrollBar)]=FindResource("FieldScroll");
                shade.Child=new Viewbox{StretchDirection=System.Windows.Controls.StretchDirection.DownOnly,
                    Child=Plate(body,8),Margin=new Thickness(12)};
            },Resume,null).Show();
        }
    }

    // Only the solo roster supplies names. A shared client has a partial view of animals.
    sealed class BookPages(Action<StackPanel> present,Action closeBook,IEnumerable<Animal>? tames)
    {
        Species bookKind=Species.Fox;
        bool bookCrystal;
        readonly CoatPair[] bookCoats=[CoatPalette.Warm,CoatPalette.Cool];
        double bookOffset=-1;

        internal void Show(){
            var body=new StackPanel{Width=884};
            var top=new DockPanel();
            var close=PictureButton(Sprite("common-actions",7,19),"Close",closeBook);
            DockPanel.SetDock(close,Dock.Right);top.Children.Add(close);
            var tabs=new UniformGrid{Rows=1,Width=248,VerticalAlignment=VerticalAlignment.Center};
            DockPanel.SetDock(tabs,Dock.Right);top.Children.Add(tabs);
            top.Children.Add(WithIcon(ItemArt(Tile.BreedingBook,40),Compact("BREEDING BOOK",17,bright,true)));
            body.Children.Add(top);
            var spread=TableLine(224,0);body.Children.Add(spread);
            var rows=new StackPanel();
            var scroll=new ScrollViewer{Content=rows,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Height=456};
            const int pitch=40;
            var kinds=Enum.GetValues<Species>().OrderBy(s=>Wildlife.Breeds[s].Name).ToArray();
            void Browse(Species kind,bool crystal){
                int y=Array.IndexOf(kinds,kind)*pitch;
                bookKind=kind;bookCrystal=crystal;
                bookOffset=y<scroll.VerticalOffset || y+pitch>scroll.VerticalOffset+scroll.ViewportHeight
                    ?Math.Max(0,y-3*pitch):scroll.VerticalOffset;
                Show();
            }
            tabs.Children.Add(OptionButton("Riverside",()=>Browse(bookKind,false),!bookCrystal));
            tabs.Children.Add(OptionButton("Crystal Basin",()=>Browse(bookKind,true),bookCrystal));

            if(bookOffset<0)bookOffset=Math.Max(0,Array.IndexOf(kinds,bookKind)-3)*pitch;
            var index=new StackPanel();
            index.Children.Add(SectionBand("SPECIES",kinds.Length.ToString()));
            index.Children.Add(scroll);
            At(spread,0,WornPanel(index,3));
            var icons=new Border[kinds.Length];
            for(int i=0;i<kinds.Length;i++){
                var kind=kinds[i];
                var icon=icons[i]=new Border{Width=42,Height=32};
                var label=Compact(Wildlife.FormOf(kind,bookCrystal).Name,13,kind==bookKind?gold:bright,true);
                label.TextTrimming=TextTrimming.CharacterEllipsis;
                label.VerticalAlignment=VerticalAlignment.Center;
                var line=new DockPanel();line.Children.Add(icon);line.Children.Add(label);
                var pick=OptionButton(line,()=>Browse(kind,bookCrystal),kind==bookKind);
                pick.Height=pitch-4;pick.Padding=new Thickness(2,0,2,0);
                pick.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                pick.ToolTip=Wildlife.Breeds[kind].Name;
                rows.Children.Add(pick);
            }
            void VisibleRows(double y,double height){
                for(int i=0;i<icons.Length;i++){
                    if(i*pitch>=y+height || (i+1)*pitch<=y)icons[i].Child=null;
                    else icons[i].Child??=LandView.Portrait(kinds[i],42,32,55,bookCrystal);
                }
            }
            VisibleRows(bookOffset,scroll.Height);
            scroll.ScrollChanged+=(_,_)=>{bookOffset=scroll.VerticalOffset;VisibleRows(bookOffset,scroll.ViewportHeight);};
            scroll.ScrollToVerticalOffset(bookOffset);

            var page=new StackPanel();At(spread,1,WornPanel(page,4));
            var form=Wildlife.FormOf(bookKind,bookCrystal);
            page.Children.Add(SectionBand(form.Name.ToUpperInvariant(),"Choose a coat on either side"));
            var parents=new UniformGrid{Rows=1};page.Children.Add(parents);
            var lower=new ContentControl{MinHeight=178};page.Children.Add(lower);
            var collection=(tames??[]).Where(a=>a.Kind==bookKind && a.Mutated==bookCrystal)
                .GroupBy(a=>a.Coat).ToDictionary(g=>g.Key,g=>string.Join(", ",g.Select(a=>a.Name)));
            void Examples(){
                parents.Children.Clear();
                for(int i=0;i<2;i++){
                    int side=i;
                    var coat=bookCoats[i];
                    var stage=new StackPanel();
                    stage.Children.Add(LandView.Portrait(bookKind,258,126,56,bookCrystal,palette:coat));
                    stage.Children.Add(OptionButton($"Parent {i+1}   ·   {coat}   ▾",()=>Colours(side)));
                    parents.Children.Add(stage);
                }
                var odds=new StackPanel();
                odds.Children.Add(SectionBand("POSSIBLE COATS",$"{CoatPair.PearlPercent}% chance of a Pearl mutation"));
                var samples=new UniformGrid{Rows=1};odds.Children.Add(samples);
                var outcomes=bookCoats[0].Outcomes(bookCoats[1]);
                foreach(var (coat,chance) in outcomes){
                    var example=new StackPanel();
                    example.Children.Add(LandView.Portrait(bookKind,Math.Min(216,575/outcomes.Count),88,56,bookCrystal,palette:coat));
                    var label=Compact(coat.ToString(),13,bright,true);
                    label.HorizontalAlignment=HorizontalAlignment.Center;example.Children.Add(label);
                    var share=Compact($"{chance:0.##}%",15,gold,true);
                    share.HorizontalAlignment=HorizontalAlignment.Center;example.Children.Add(share);
                    samples.Children.Add(WornPanel(example,2));
                }
                lower.Content=odds;
            }
            void Colours(int side){
                var picker=new StackPanel();
                picker.Children.Add(SectionBand($"PARENT {side+1}   ·   COAT",tames==null?"Choose a colour":"★  In your collection"));
                var choices=new UniformGrid{Columns=3};
                var shades=Enum.GetValues<CoatPalette>();
                foreach(var a in shades)foreach(var b in shades){
                    if(a>b)continue;
                    var coat=new CoatPair(a,b);
                    bool owned=collection.TryGetValue(coat,out var names);
                    var button=Small((owned?"★  ":"")+coat,()=>{bookCoats[side]=coat;Examples();},coat==bookCoats[side]);
                    if(owned)button.ToolTip=names;
                    choices.Children.Add(button);
                }
                picker.Children.Add(choices);
                lower.Content=picker;
            }
            Examples();
            page.Children.Add(SectionBand("FEEDING IN SURVIVAL","One treat per parent"));
            var food=new UniformGrid{Rows=1};page.Children.Add(food);
            void Ration(Tile item,string use){
                var text=new StackPanel();
                text.Children.Add(Compact(Label(item),14,bright,true));
                text.Children.Add(Compact(use,12,muted));
                var row=new DockPanel();row.Children.Add(ItemArt(item,36));row.Children.Add(text);
                food.Children.Add(row);
            }
            Ration(AnimalFood.Treat(bookKind,bookCrystal),"One treat per parent");
            Ration(AnimalFood.Meal(bookKind,bookCrystal),"Heals and halves the next rest");
            var hint=Text("Choose two of your fully grown, rested tames of the same species. Bring them together on open ground with room for their young. Keep both in view and right-click each with its treat.",13,muted);
            hint.TextWrapping=TextWrapping.Wrap;page.Children.Add(hint);
            present(body);
        }
    }
}
