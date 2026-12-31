using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using BlockPlacer.Gameplay;
using Page=BlockPlacer.Gameplay.Page;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    enum PanelId { Home,Map,Keys,Player,Wear,Maker,Status,Build,Craft,Worlds,Checkpoint,Tames,Video,PlayerSettings,Guide,Skins,Sound,Creative,TameGear,Building,WardZone,Villages,Company,Blueprinting,BreedingBook,RailVehicle }
    PanelId panel;
    internal bool MapOpen=>panel==PanelId.Map;
    readonly Dictionary<string,Key> keys=[];
    readonly record struct Binding(string Id,string Label,Key Default);
    static readonly Binding[] bindings=[
        new("map","Map",Key.M),new("blocks","Home",Key.Tab),new("inventory","Storage",Key.E),
        new("forward","Move forward",Key.W),new("back","Move back",Key.S),
        new("left","Move left",Key.A),new("right","Move right",Key.D),
        new("previewJump","Jump",Key.Space),new("empty","Empty hand",Key.D0),
        new("run","Run",Key.LeftShift),new("sneak","Sneak",Key.LeftCtrl),
        new("reheat","Reheat",Key.R),new("drop","Drop item",Key.Q),new("save","Save",Key.F5),new("talk","Talk to resident",Key.T),
        ..Enumerable.Range(1,9).Select(n=>new Binding("slot"+n,"Slot "+n,Key.D1+n-1))];
    string? waitingFor;
    const string keysFile="Workshop.keys.json";

    T? LoadLocal<T>(string name)=>LoadLocal<T>(saveDirectory,name);
    static T? LoadLocal<T>(string directory,string name)
    {
        var path=Path.Combine(directory,name);
        try{
            // An edited 32-part branch can exceed the small preferences limit.
            long maxBytes=typeof(T)==typeof(BlockPlacer.Rendering.AnimationClip[])?AnimationDocument.MaxBytes:
                typeof(T)==typeof(WearSettings)?256*1024:65536;
            if(!File.Exists(path) || new FileInfo(path).Length>maxBytes)return default;
            return JsonSerializer.Deserialize<T>(File.ReadAllBytes(path));
        }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or JsonException){return default;}
    }

    bool SaveLocal<T>(string name,T value)
    {
        if(SaveLocal(saveDirectory,name,value))return true;
        Notice("Could not save changes");return false;
    }
    static bool SaveLocal<T>(string directory,string name,T value)
    {
        var path=Path.Combine(directory,name);
        try{
            Directory.CreateDirectory(directory);
            File.WriteAllBytes(path+".tmp",JsonSerializer.SerializeToUtf8Bytes(value));
            File.Move(path+".tmp",path,true);
            return true;
        }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){
            return false;
        }
    }

    static bool Bindable(Key code)=>Enum.IsDefined(code) && code is not
        (Key.None or Key.Escape or Key.System or Key.ImeProcessed or Key.DeadCharProcessed or Key.LWin or Key.RWin);
    void ResetKeys(){foreach(var b in bindings)keys[b.Id]=b.Default;}
    void LoadKeys()
    {
        ResetKeys();
        var saved=LoadLocal<Dictionary<string,string>>(keysFile);
        if(saved==null)return;
        foreach(var b in bindings)
            if(saved.TryGetValue(b.Id,out var text) && Enum.TryParse<Key>(text,out var code) && Bindable(code))
                keys[b.Id]=code;
        // Preserve earlier custom keys if a new action uses one of them.
        foreach(var b in bindings)
            if(!saved.ContainsKey(b.Id) && keys.Values.Count(k=>k==b.Default)>1)
                keys[b.Id]=Enumerable.Range((int)Key.A,26).Select(n=>(Key)n).First(k=>!keys.ContainsValue(k));
        if(keys.Values.Distinct().Count()!=keys.Count)ResetKeys();
    }

    void StoreKeys()
    {
        if(!SaveLocal(keysFile,keys.Where(p=>bindings.Any(b=>b.Id==p.Key && b.Default!=p.Value))
            .ToDictionary(p=>p.Key,p=>p.Value.ToString())))LoadKeys();
    }

    // Preview input never enters the world's movement set.
    readonly HashSet<Key> previewHeld=[];
    void UpdateDirection(){
        if(fitting==null)return;
        int HeldKey(string id)=>previewHeld.Contains(keys[id])?1:0;
        fitting.Input=new(HeldKey("right")-HeldKey("left"),HeldKey("forward")-HeldKey("back"));
    }
    // Movement can stay slow after a tap. Shortcuts always read the physical key.
    // Consuming a chord must neither enter nor cancel a latched stance.
    struct SneakToggle {
        bool active,pending;
        public void Press()=>pending=true;
        public void Modified()=>pending=false;
        public void Release(){
            if(pending)active=!active;
            pending=false;
        }
        public readonly bool Moving(bool held)=>held || active;
    }
    SneakToggle sneak;
    internal void ReleaseKey(Key code){
        if(down.Remove(code) && code==keys["sneak"])sneak.Release();
        if(previewHeld.Remove(code))UpdateDirection();
    }
    bool PreviewMovement(Key code,bool repeat){
        if(fitting==null || studio is {Testing:false} || !State.Focused || Keyboard.Modifiers!=ModifierKeys.None)return false;
        if(code==keys["previewJump"]){
            if(!repeat)fitting.Jump();
        }else if(code==keys["forward"] || code==keys["back"] || code==keys["left"] || code==keys["right"]){
            if(repeat)return true;
            previewHeld.Add(code);UpdateDirection();
        }else return false;
        Animate();return true;
    }

    internal bool HandleKey(Key code,bool repeat=false)
    {
        if(scene!=null)return SceneKey(code,repeat);
        if(code==Key.Escape && !repeat && CancelProgramming())return true;
        if(reviewYard)return YardKey(code,repeat);
        if(practice)return PracticeKey(code,repeat);
        if(railSheet!=null && overlay.Child==railSheet && code==Key.Escape && Keyboard.FocusedElement is not TextBox){
            CloseRailSheet();return true;
        }
        if(MapOpen && mapTools && code==Key.Escape){
            mapTools=false;marker=null;Keyboard.ClearFocus();MapScreen();return true;
        }
        if(waitingFor is string id){
            if(repeat)return true;
            if(Bindable(code)){
                var conflict=keys.FirstOrDefault(p=>p.Value==code).Key;
                if(conflict!=null)keys[conflict]=keys[id];
                keys[id]=code;
                StoreKeys();
            }
            waitingFor=null;Rebuild();return true;
        }
        // Clicking outside the name field can move focus without finishing the edit.
        if(code==Key.Escape && panelFrame?.Tag is StorageRename edit && overlay.IsAncestorOf(panelFrame)){
            Keyboard.ClearFocus();
            edit.Cancel();
            return true;
        }
        if(Keyboard.FocusedElement is TextBox field && field.IsVisible){
            if(studio!=null || field.Tag is Node || code!=Key.Escape)return false;
            Keyboard.ClearFocus();
            return true;
        }
        if(PreviewMovement(code,repeat))return true;
        if(studio!=null)return studio.Handle(code,repeat,Keyboard.Modifiers);
        if(repeat)return keys.ContainsValue(code) || code==Key.Escape;
        if(CraftRunning && (code is Key.Escape or Key.Space || code==keys["previewJump"] ||
            code==keys["forward"] || code==keys["back"] || code==keys["left"] || code==keys["right"] ||
            code==keys["sneak"] || code==keys["run"])){
            LeaveBench();return true;
        }
        if(FlatTour && Land.Flat && State.Page==Page.Play && !CraftRunning &&
           code is Key.PageDown or Key.PageUp or Key.F6 or Key.F7 && !keys.ContainsValue(code)){
            TourKey(code);return true;
        }
        if(stationTest && State.Page==Page.Play && code==Key.F6 && !keys.ContainsValue(code)){
            if(!repeat){StockStations();DrawBelt();OutdoorAim();Changed();Notice("Supplies replenished");}
            return true;
        }
        if(panel==PanelId.BreedingBook && code==Key.Escape){Navigate(ActionId.Resume);return true;}
        if(panel==PanelId.TameGear && code==Key.Escape){OpenTames(selectedAnimal);return true;}
        if(panel==PanelId.Villages && villageView!=VillageView.Directory && code==Key.Escape){VillageBack();return true;}
        if(panel==PanelId.Wear && code==Key.Escape){LeaveEditor();return true;}
        if(code==Key.Escape || code==keys["blocks"]){
            Navigate(panel!=PanelId.Home || State.Page==Page.Play?ActionId.Home:ActionId.Resume);
        }else if(code==keys["map"]){
            if(MapOpen)Navigate(ActionId.Resume);else OpenPanel(PanelId.Map);
        }else if(code==keys["inventory"])Navigate(State.Page==Page.Storage?ActionId.Resume:ActionId.Storage);
        else if(code==keys["save"]){if(Save())Notice(Region+" saved");}
        else if(State.Page==Page.Play)return OutdoorKey(code);
        else return false;
        return true;
    }

    static readonly string[] rowBindings=Enumerable.Range(1,9).Select(n=>"slot"+n).ToArray();

    void OpenPanel(PanelId requested)
    {
        down.Clear();sneak=default;StopWork();
        if(!State.Focused)return;
        Send(ActionId.Home);
        if(requested!=PanelId.Craft)ClearCraft();
        if(requested!=PanelId.Keys || panel!=requested)bindingOffset=0;
        if(requested==PanelId.Map)OpenChart();
        panel=requested;
        waitingFor=null;
        Rebuild();
    }

    void ShowPanel()
    {
        if(panel is PanelId.PlayerSettings or PanelId.Keys or PanelId.Video or PanelId.Sound or PanelId.Skins or PanelId.Company or PanelId.Creative or PanelId.Checkpoint){DrawSettings();return;}
        if(panel==PanelId.Wear){OpenEditorSurface();return;}
        if(panel==PanelId.Maker){studio!.Show();return;}
        EquipmentScreen();
    }
    void EquipmentScreen(Resident? resident=null){
        var body=new StackPanel{Width=698};
        var title=new DockPanel{Margin=new Thickness(0,0,0,6)};
        var close=CloseScreen();
        DockPanel.SetDock(close,Dock.Right);title.Children.Add(close);
        SetActions(title,resident);
        title.Children.Add(Heading("EQUIPMENT","Equipment",village:resident?.Town));
        body.Children.Add(title);
        DrawPlayer(body,resident);
        FitPanel(body,true);
    }
}
