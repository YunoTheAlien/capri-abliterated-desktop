using System.Windows;
using System.Windows.Input;
using BlockPlacer.Gameplay;
using Page=BlockPlacer.Gameplay.Page;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    internal bool NeonSeat {get;private set;}
    internal (Page Page,bool Focused) State {get;private set;}=(Page.Home,true);


    internal WorkshopWindow(string directory,bool capturePointer=false,bool modelYard=false,bool practice=false,bool stationTest=false,bool millTest=false,bool beltTest=false,bool cargoTest=false,bool factoryTest=false,bool villageTest=false)
    {
        this.practice=practice;
        this.factoryTest=factoryTest;this.villageTest=villageTest;
        this.stationTest=villageTest || stationTest || millTest || beltTest || cargoTest || factoryTest;
        this.millTest=millTest || beltTest || cargoTest || factoryTest;
        this.cargoTest=cargoTest;
        this.beltTest=beltTest;

        reviewYard=modelYard;
        saveDirectory=directory;
        WingCollision=LoadLocal<bool>(WingFile);
        usePointer=capturePointer;
        InitializeWindow();
        LoadLand();
        if(KyotoKitchen.Active && FlatTour)
            foreach(var p in journey!.Players)
                if(Math.Abs(p.Feet.Y-(KyotoKitchen.House?KyotoKitchen.RaisedFloor:KyotoKitchen.Floor))<.02f && p.ClearFloorOverlap(Land,.02f))Changed();
        terrain.MouseMove+=(_,_)=>LookAround();
        terrain.MouseDown+=(_,e)=>{
            if(State.Page!=Page.Play || !IsActive)return;
            OutdoorDown(e.ChangedButton);e.Handled=true;
        };
        terrain.MouseUp+=(_,e)=>OutdoorUp(e.ChangedButton);
        terrain.LostMouseCapture+=(_,_)=>{ResetPointer();EndMining();};
        terrain.MouseWheel+=(_,e)=>{
            if(State.Page==Page.Play)ScrollBelt(e.Delta,Keyboard.Modifiers.HasFlag(ModifierKeys.Shift));
        };
        if(reviewYard){CreateYard();Send(ActionId.Resume);}

        if(practice)PreparePractice();
        if(this.stationTest)Send(ActionId.Resume);
        ConnectInput();
    }

    void ChangeController()
    {
        NeonSeat=!NeonSeat;
        Title=WindowTitle;
        Send(ActionId.Resume);
    }

    // Inventories and positions belong to the two explorers in the expedition.
    // The shell only needs to track focus and the active page.
    void Send(ActionId action)
    {
        var (page,focused)=State;
        if(action==ActionId.Blur)State=(page==Page.Play?Page.Home:page,false);
        else if(action==ActionId.Focus)State=(page,true);
        else if(!focused)return;
        else State=(action switch{
            ActionId.Home=>Page.Home,ActionId.Storage=>Page.Storage,
            ActionId.Resume=>Page.Play,_=>throw new ArgumentOutOfRangeException(nameof(action))
        },true);
    }

    internal void StopWork(){
        if(printActor!=null)StopPrint();
        CloseDetail();ReleaseLook();
    }
}
