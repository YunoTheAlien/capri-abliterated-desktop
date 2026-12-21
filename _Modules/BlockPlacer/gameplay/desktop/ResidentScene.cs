using System.IO;
using System.IO.Compression;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using BlockPlacer.Gameplay;
using BlockPlacer.Rendering;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    sealed record Response(string Label,Action? Select,int? LanternStyle=null,string? Shortcut=null,Tile Item=Tile.Air);
    sealed record SocialKeys(Action? Give,Action? Recall=null,Action<bool>? Practice=null,Action? House=null,
        Response? Offer=null,TownActivity? Activity=null,Action? Story=null,Response? Relationship=null,Response? Service=null,
        Action? Friends=null,Action? Project=null,Action? Requests=null,bool Daily=false,Response? Special=null,Response? Personal=null,
        Action? Cycle=null,Action? Listen=null,bool Listening=false,Response? Topic=null,Response? Advice=null,Response? Company=null);
    static Response? Together(int look,EveningOffer? offer,Action<EveningOffer> accept,Action back,Action<string,Response[]> ask){
        if(offer==null)return null;
        if(offer.Recall)return new($"About last night with {offer.Name}…",()=>accept(offer));
        return new($"Can I join you and {offer.Name}?",()=>ask(offer.Watching?
            $"Come stand between us. {offer.Name} spotted a silver tail just off the deck. Help us count the jumps?":
            offer.First?$"Pull up a chair. {offer.Name} asked for the story about {TableStory(offer,look).Subject}.":
                $"Pull up a chair. {offer.Name} was about to tell me about {TableStory(offer,look).Subject}.",
            [new(offer.Action+"  ·  8 s",()=>accept(offer)),new("Maybe another time.",back)]));
    }
    sealed record Dialogue(Tenant Person,Action Back,Action? More,SocialKeys? Shortcuts,Response[] Rows);
    readonly TownDialogue dialogue=new();
    Dialogue? scene=>dialogue.Current;
    internal static int PortraitSlot(string first,long day,bool cave,int response,bool festival=false){
        if(cave)return response<0?4:5;
        if(festival)return response<0?6:7;
        return TownWardrobe.Daily(first,day,response);
    }
    internal static string PortraitKey(string first,int slot)=>slot switch{
        <0=>first,<6=>first+"-replies",<TownWardrobe.FirstExtra=>first+"-festival",_=>first+"-wardrobe"
    };
    internal static BitmapSource Expression(BitmapSource sheet,int slot){
        int w=sheet.PixelWidth/2,h=slot switch{
            <6=>sheet.PixelHeight/3,<TownWardrobe.FirstExtra=>sheet.PixelHeight,_=>TownWardrobe.Height
        };
        if(slot>=TownWardrobe.FirstExtra)slot-=TownWardrobe.FirstExtra;
        else if(slot>=6)slot-=6;
        var cell=new CroppedBitmap(sheet,new Int32Rect(slot%2*w,slot/2*h,w,h));
        cell.Freeze();return cell;
    }
    internal static BitmapSource LoadPortrait(string name){
        using var image=TownSheets.Portrait(name,".jpg");
        var jpeg=BitmapFrame.Create(image,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
        var rgb=new FormatConvertedBitmap(jpeg,PixelFormats.Bgr32,null,0);
        int w=rgb.PixelWidth,h=rgb.PixelHeight;
        byte[] pixels=new byte[w*h*4],alpha=new byte[w*h];
        rgb.CopyPixels(pixels,w*4,0);
        using var mask=TownSheets.Portrait(name,".alpha");
        using var coverage=new DeflateStream(mask,CompressionMode.Decompress);
        coverage.ReadExactly(alpha);
        for(int i=0;i<alpha.Length;i++)pixels[4*i+3]=alpha[i];
        var result=BitmapSource.Create(w,h,96,96,PixelFormats.Bgra32,null,pixels,w*4);
        result.Freeze();return result;
    }
    string SaveConversation()=>reviewYard || practice || journey==null?"Saving is unavailable in this session.":
        Save()?"World saved":"Couldn’t save. Check the folder and available space.";
    bool SceneKey(Key key,bool repeat)=>dialogue.KeyPress(key,repeat);
    void CloseScene(){
        if(scene==null)return;
        dialogue.Close(root);
        overlay.Visibility=beltPanel.Visibility=vitals.Visibility=Visibility.Visible;
    }
    void ResidentScene(Tenant person,string location,string speech,Action back,Action? more,
        bool menu,string cue,params Response[] rows)=>PresentResident(person,location,speech,back,more,menu,cue,-1,null,null,rows);
    void PresentResident(Tenant person,string location,string speech,Action back,Action? more,
        bool menu,string cue,int response,OutingKind? outing,SocialKeys? shortcuts,params Response[] rows){
        if(scene==null){
            down.Clear();StopWork();Keyboard.ClearFocus();
            overlay.Child=null;
            overlay.Visibility=beltPanel.Visibility=vitals.Visibility=noticePanel.Visibility=Visibility.Collapsed;
        }
        bool festival=Land.Villages.Any(t=>t.Visit is {Lantern:true} visit && visit.Includes(person.Identity));
        if(menu && response<0 && person.DailyChats?[Seat] is {} last && last.Day==Land.MarketDay)response=last.Reply;
        dialogue.Show(root,terrain,SaveConversation,Seat,Walker.Spouse==person.Identity,Land.MarketDay,Walker.Feet.Y<=Valley.GroveRoof+1,festival,
            person,location,speech,back,more,menu,cue,response,outing,shortcuts,rows);
    }

    // One instance per window. No portrait, keyboard callback or relationship crosses seats.
    sealed class TownDialogue
    {
        public Dialogue? Current=>scene;
        Dialogue? scene;
        Action? nextPage;
        readonly RiversideNovel novel=new();
        public void Begin(Action exit)=>novel.Exit=exit;
        public void WaitForHost()=>novel.WaitForHost();
        Grid? background;
        System.Windows.Media.Effects.Effect? originalEffect;
        string? portraitName;
        BitmapSource? portrait;
        public void Close(Grid root){
            scene=null;nextPage=null;novel.Dismiss();root.Children.Remove(novel);
            if(background!=null)background.Effect=originalEffect;
            background=null;originalEffect=null;
            portraitName=null;portrait=null;
        }
        public bool KeyPress(Key key,bool repeat){
            if(repeat || scene==null || novel.Handle(key))return true;
            if(key==Key.Tab)nextPage?.Invoke();
            else if(key==Key.Back || scene.Rows is [{Label:"Back"}] && key is Key.T or Key.F)scene.Back();
            else if(key==Key.Y)scene.More?.Invoke();
            else if(key==Key.M)scene.Shortcuts?.Recall?.Invoke();
            else if(key==Key.H)scene.Shortcuts?.House?.Invoke();
            else if(key==Key.C)scene.Shortcuts?.Service?.Select?.Invoke();
            else if(key==Key.B)scene.Shortcuts?.Special?.Select?.Invoke();
            else if(key==Key.S)scene.Shortcuts?.Story?.Invoke();
            else if(key==Key.I)scene.Shortcuts?.Listen?.Invoke();
            else if(key==Key.N)scene.Shortcuts?.Topic?.Select?.Invoke();
            else if(key==Key.F)scene.Shortcuts?.Friends?.Invoke();
            else if(key==Key.L)scene.Shortcuts?.Project?.Invoke();
            else if(key==Key.R)scene.Shortcuts?.Requests?.Invoke();
            else if(key==Key.D)scene.Shortcuts?.Personal?.Select?.Invoke();
            else if(key==Key.P)scene.Shortcuts?.Relationship?.Select?.Invoke();
            else if(key==Key.G)scene.Shortcuts?.Give?.Invoke();
            else if(scene.Shortcuts?.Offer is {} offer && key is Key.D1 or Key.NumPad1)offer.Select?.Invoke();
            else if(scene.Shortcuts?.Practice is {} drill && key is Key.D3 or Key.D4 or Key.NumPad3 or Key.NumPad4)
                drill(key is Key.D4 or Key.NumPad4);
            else{
                int i=key switch{
                    >=Key.D1 and <=Key.D9=>key-Key.D1,
                    >=Key.NumPad1 and <=Key.NumPad9=>key-Key.NumPad1,
                    Key.Enter when scene.Rows.Length==1=>0,_=>-1
                };
                if(i>=0 && i<scene.Rows.Length && scene.Rows[i].Select is {} select){novel.Read();select();}
            }
            return true;
        }
        public void Show(Grid root,Grid world,Func<string> save,int seat,bool married,long day,bool cave,bool festival,Tenant person,
            string location,string speech,Action back,Action? more,bool menu,string cue,
            int response,OutingKind? outing,SocialKeys? shortcuts,params Response[] rows){
            if(scene==null){
                if(reader!=seat){novel.ResetHistory();reader=seat;}
                background=world;originalEffect=world.Effect;
                world.Effect=new System.Windows.Media.Effects.BlurEffect{Radius=5};
                Panel.SetZIndex(novel,20);root.Children.Add(novel);
            }
            nextPage=shortcuts?.Cycle;
            var current=scene=new(person,back,more,shortcuts,rows);
            string first=Valley.TownNames[person.Look%16];
            int slot=shortcuts?.Listening==true?TownWardrobe.Novel(first,Confidence(first).Pose):
                PortraitSlot(first,day,cave,response,festival || FestivalBoard.IsFestival(location));
            string key=PortraitKey(first,slot);
            if(portraitName!=key){portrait=LoadPortrait(key);portraitName=key;}
            var card=slot<0?portrait!:Expression(portrait!,slot);
            string bond=married?"Married":person.Dates[seat]>0?"Dating":"";
            if(person.Isolated)bond=bond.Length==0?"Isolated":bond+"   ·   Isolated";
            bool memory=outing!=null || shortcuts?.Activity!=null;
            string detail=memory && rows.Length==1?"Shared memory    /    "+location:
                shortcuts?.Daily==true && person.GiftDay[seat]>=day?"Thank you for the gift!":"";
            var picture=outing is {} trip?OutingPicture(trip):shortcuts?.Activity is {} activity?ActivityPicture(activity):null;
            Action Guard(Action act)=>()=>{if(ReferenceEquals(scene,current))act();};
            // Auto-play and skip can dismiss a read line. Neither can accept
            // an invitation, choose a reply or buy anything for the player.
            Action? advance=rows is [{Label:"Continue" or "Back",Select:{} close}] &&
                shortcuts?.Offer==null?Guard(close):null;
            if(menu && location!=TownRole(first) && !cue.Contains(location))
                cue=cue.Length==0?location:location+"    /    "+cue;
            novel.Present(first,TownRole(first),card,person.Hearts[seat],bond,cue,speech,detail,picture,save,advance,menu);
            void Choice(string shortcut,Response row){
                Viewport3D? preview=null;
                if(row.LanternStyle is {} style){
                    preview=(Viewport3D)BlockArt(LandView.PaperLantern(style),56);
                    preview.Camera=new System.Windows.Media.Media3D.OrthographicCamera(
                        new(.5,.52,3),new(0,0,-1),new(0,1,0),1.04);
                }
                novel.AddReply(row.Label,shortcut,row.Select==null?null:Guard(row.Select),
                    row.Item==Tile.Air?preview:ItemArt(row.Item,32));
            }
            if(shortcuts is {Cycle:null,Company:{} evening})Choice("",evening);
            if(shortcuts?.Offer is {} offer){
                string label=offer.Label is "Join for lunch" or "Play the cup game"?offer.Label:
                    $"Invite {first}    /    {offer.Label}";
                Choice("1",offer with{Label=label});
            }
            if(shortcuts is {Cycle:null,Advice:{} advice})Choice("",advice);
            if(shortcuts is {Cycle:null,Topic:{} topic})Choice("N",topic);
            for(int i=0;i<rows.Length;i++){
                if(menu && shortcuts is {Cycle:null,Listen:{} listen} && rows[i].Label=="Back")
                    Choice("I",new("Listen",listen));
                if(menu && rows[i].Label=="Back")continue;
                string shortcut=rows.Length==1?"Enter":i<9?(i+1).ToString():"";
                if(rows[i].Shortcut is {} link)shortcut=shortcut.Length==0?link:shortcut+"  /  "+link;
                Choice(shortcut,rows[i]);
            }
            if(menu){
                var links=new List<Response>();
                void Link(string key,Response? row){
                    if(row!=null)links.Add(row with{Shortcut=key});
                }
                if(shortcuts?.House is {} house)Link("H",new("Ask about home",house));
                if(shortcuts?.Story is {} story)Link("S",new("Your story",story));
                if(shortcuts?.Recall is {} recall)Link("M",new("Our memories",recall));
                if(shortcuts?.Friends is {} friends)Link("F",new("Friends",friends));
                if(shortcuts?.Project is {} project)Link("L",new("Lantern",project));
                if(shortcuts?.Requests is {} requests)Link("R",new("Requests",requests));
                Link("P",shortcuts?.Relationship);
                Link("B",shortcuts?.Special);
                Link("C",shortcuts?.Service);
                Link("D",shortcuts?.Personal);
                if(links.Count>0 && shortcuts is {Cycle:null}){
                    void Original()=>Show(root,world,save,seat,married,day,cave,festival,person,location,speech,back,more,menu,
                        cue,response,outing,shortcuts,rows);
                    void Choices(){
                        int first=0;
                        void Cycle(){
                            first+=3;
                            if(first>=links.Count)Original();
                            else novel.ScrollToReply(first);
                        }
                        Show(root,world,save,seat,married,day,cave,festival,person,location,speech,Original,more,true,
                            cue,response,outing,shortcuts with{Cycle=Cycle},[..links,new("Back",Original)]);
                    }
                    nextPage=Choices;
                }
                if(nextPage is {} cyclePage && shortcuts?.Cycle==null)Choice("Tab",new("Colony choices",cyclePage));
            }
            if(shortcuts?.Daily==true && shortcuts.Give is {} give)
                Choice("G",new("Give one "+Label(Valley.Favourite(person)),give,Item:Valley.Favourite(person)));
            if(more!=null && !rows.Any(r=>r.Select==more))
                Choice("Y",new(menu?"Conversation":"Something else…",more));
            int backIndex=menu?Array.FindIndex(rows,r=>r.Label=="Back"):-1;
            if(backIndex>=0)Choice(backIndex<9?(backIndex+1).ToString():"Backspace",rows[backIndex]);
            else if(!rows.Any(r=>r.Select==back))
                Choice("Backspace",new(shortcuts?.Daily==true?"See you later.":"Back",back));
        }
        int reader=-1;
        public void ResetHistory()=>novel.ResetHistory();
    }

    internal static BitmapSource OutingPicture(OutingKind activity)=>ActivityIcon(activity.ToString());
    internal static BitmapSource ActivityPicture(TownActivity activity)=>ActivityIcon(activity.ToString());
    static BitmapSource ActivityIcon(string name){
        using var image=TownSheets.Portrait(name,".png");
        var icon=BitmapFrame.Create(image,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
        icon.Freeze();return icon;
    }
}
