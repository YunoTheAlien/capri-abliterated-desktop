using System.IO;
using System.Numerics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using BlockPlacer.Gameplay;
using Page=BlockPlacer.Gameplay.Page;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    readonly bool usePointer;
    Expedition? journey;
    internal ExplorerState Walker=>journey!.Players[NeonSeat?1:0];
    internal Valley Land=>journey!.Land;
    LandView? field;
    internal LandView TerrainView=>this.field!;
    readonly Grid outdoorHud=new(){IsHitTestVisible=false};
    readonly StackPanel belt=Line(),pages=Line();
    readonly TextBlock targetLabel=Text("",14,bright,true);
    readonly Border strike=new(){Background=gold,HorizontalAlignment=HorizontalAlignment.Left,Height=4};
    internal readonly ToolSwing toolHand=new();
    readonly Border heldArt=new(){HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Bottom,
        Margin=new Thickness(0,0,45,47),RenderTransformOrigin=new Point(.5,1)};
    readonly Border compassBox=new(){HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(10)};
    readonly System.Windows.Threading.DispatcherTimer growthTimer=new();
    long lastGarden;
    readonly Border vitals=new(){HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Bottom};
    (int max,int health,int food,int armour,int exp,int breath)? lastVitals;
    int AirShown=>Walker.Survival.UnderwaterMs>0?Walker.Survival.Breath:-1;
    readonly StackPanel beltPanel=new(){HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Bottom};
    void ArrangeVitals(){
        // At minimum size slide the belt to the right of the gauges. Avoid
        // stacking them into the middle of the play field.
        double w=root.ActualWidth;
        if(w<=0)return;
        double extra=lastVitals is {breath:>=0}?60:0;
        double gauge=Math.Min(GuiScale,w/(840+extra));
        double scale=Math.Min(GuiScale,(w-(practice?16:(210+extra)*gauge))/606);
        if(scale<=0)return;
        if(!practice && State.Page!=Page.Play)overlay.Padding=new Thickness(8,6,8,Math.Max(80,108*scale));
        beltPanel.LayoutTransform=new ScaleTransform(scale,scale);
        vitals.LayoutTransform=new ScaleTransform(gauge,gauge);
        compassBox.LayoutTransform=new ScaleTransform(gauge,gauge);
        beltPanel.Margin=new Thickness(practice?0:Math.Max(0,2*(201+extra)*gauge+scale*606-w),0,0,9);
        vitals.Margin=new Thickness(12,0,0,13);
    }
    void ShowVitals(bool refresh=false){
        if(Walker.Creative){vitals.Child=null;lastVitals=null;return;}
        if(!refresh && lastVitals is {} old && old.food==FoodShown && old.exp==Experience &&
            old.health==Walker.Health(old.max) && old.breath==AirShown)return;
        Appearance();
        var stats=Totals();
        var values=(stats[0],Walker.Health(stats[0]),FoodShown,stats[1],Experience,AirShown);
        if(lastVitals==values)return;
        lastVitals=values;
        var col=new StackPanel{Width=AirShown<0?182:242};
        col.Children.Add(ConditionRings(stats,true));
        var xp=TableLine(18,31,0);
        xp.Margin=new Thickness(4,4,5,0);
        At(xp,0,Sprite("hotbar-hud",3,14));At(xp,1,Compact("EXP",11,bright,true));
        var track=new Border{Height=9,Background=Ink("DB1C1008"),BorderBrush=wornEdge,
            BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(4)};
        track.Child=new Border{Background=new LinearGradientBrush(Ink("FFE486").Color,Ink("D78C14").Color,90),
            CornerRadius=new CornerRadius(3),RenderTransform=new ScaleTransform(Experience%80/80d,1)};
        At(xp,2,track);col.Children.Add(xp);vitals.Child=col;
        ArrangeVitals();
    }
    void WatchPlants(){
        if(Land.GrowingCount==0){growthTimer.Stop();return;}
        if(growthTimer.IsEnabled)return;
        growthTimer.Interval=TimeSpan.FromSeconds(Land.Growth.Wake);
        lastGarden=clock.ElapsedMilliseconds;
        growthTimer.Start();
    }
    void GrowNearby(){
        long now=clock.ElapsedMilliseconds;
        if(Land.Grow((now-lastGarden)*.001,Walker.Eye(),journey!.Players)){
            mapKey=null;Changed();OutdoorAim();
        }
        lastGarden=now;
        if(Land.GrowingCount==0)growthTimer.Stop();
    }
    Contact? mining;
    int worked;
    long? entered;
    bool FieldActive=>State.Page==Page.Play && State.Focused && (Walker.Driving!=null || CraftRunning || throwing!=null || toolHand.Active || (TerrainView.External && observer?.Moving==true) || mining!=null || heldAction!=null || down.Count!=0 || mousePending || Walker.MovingVertically() || TerrainView.Streaming || TerrainView.ShowingDrops);
    void LoadLand(){
        if(journey!=null)return;
        journey=reviewYard || practice?new Expedition(48213):Expedition.Load(saveDirectory);
        if(journey.Recovered)Notice("Recovered Riverside from backup");
        if(Mainline!=0 && !Land.Edits.Any()){
            journey=Valley.TrunkWorld(Mainline);Changed();
        }else if(RailTrial && !Land.Edits.Any()){
            journey=Valley.RailWorld();Changed();
        }else if(FlatTour && !Land.Edits.Any()){
            journey=new Expedition(48213,flat:true);
            if(KyotoKitchen.Active)KyotoKitchen.Seed(journey);
            else ColonyYard.Seed(journey);
            Changed();
        }else if(stationTest && !Land.Edits.Any())PrepareStations();
        field=new(Land);
        terrain.Children.Insert(0,field.View);
        root.Children.Insert(root.Children.IndexOf(overlay),outdoorHud);
        WaterHud();outdoorHud.Children.Add(wildEffects);
        root.Children.Add(vitals);vitals.IsHitTestVisible=false;root.SizeChanged+=(_,_)=>ArrangeVitals();
        growthTimer.Tick+=(_,_)=>{
            if(State.Focused && State.Page==Page.Play)GrowNearby();
            else growthTimer.Stop();
        };
        cross=Text("+",23,Brushes.White,true);
        cross.HorizontalAlignment=HorizontalAlignment.Center;
        cross.Effect=new System.Windows.Media.Effects.DropShadowEffect{ShadowDepth=1,BlurRadius=2};
        outdoorHud.Children.Add(toolHand.View);outdoorHud.Children.Add(cross);outdoorHud.Children.Add(heldArt);outdoorHud.Children.Add(compassBox);
        var shade=new Border{Height=124,VerticalAlignment=VerticalAlignment.Bottom,Background=new LinearGradientBrush(
            // Transparent white interpolates through grey. Fade only the opacity of the earth shade.
            Color.FromArgb(0,14,8,5),Color.FromArgb(191,14,8,5),90)};
        Panel.SetZIndex(shade,1);Panel.SetZIndex(vitals,2);Panel.SetZIndex(beltPanel,2);
        outdoorHud.Children.Add(shade);
        outdoorHud.Children.Add(hurtEdge);
        outdoorHud.Children.Add(outingLabel);
        targetLabel.HorizontalAlignment=HorizontalAlignment.Center;
        targetLabel.MaxWidth=590;targetLabel.TextWrapping=TextWrapping.Wrap;
        targetLabel.TextAlignment=TextAlignment.Center;
        targetLabel.Background=Ink("BD1E1409");targetLabel.Padding=new Thickness(6,2,6,2);
        beltPanel.Children.Add(targetLabel);
        beltPanel.Children.Add(new Border{Width=185,Child=strike});
        pages.HorizontalAlignment=HorizontalAlignment.Center;
        beltPanel.Children.Add(new Border{Child=pages,Background=Ink("EC26170D"),CornerRadius=new CornerRadius(10),
            BorderBrush=wornEdge,BorderThickness=new Thickness(1),Margin=new Thickness(0,1,0,4),
            HorizontalAlignment=HorizontalAlignment.Center,Padding=new Thickness(7,4,7,4)});
        beltPanel.Children.Add(new Border{Child=belt,Background=earth,CornerRadius=new CornerRadius(8),
            BorderBrush=wornEdge,BorderThickness=new Thickness(1.5),Padding=new Thickness(6,5,6,5)});
        root.Children.Add(beltPanel);
        root.PreviewMouseWheel+=(_,e)=>{
            if(scene!=null){e.Handled=true;return;}
            if(dragSource!=null || State.Page==Page.Play || studio!=null || e.Delta==0)return;
            bool page=Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);
            if(page)MenuPage((Walker.ActivePage()+ExplorerState.PageCount-Math.Sign(e.Delta))%ExplorerState.PageCount);
            else if(beltPanel.IsMouseOver)MenuSlot((Walker.Selected+10-Math.Sign(e.Delta))%10);
            else return;
            e.Handled=true;
        };
    }
    void RecordTime(){
        if(entered is long start){Walker.Seconds+=(clock.ElapsedMilliseconds-start)*.001;entered=clock.ElapsedMilliseconds;}
    }
    void OutdoorLayout(){
        fitting=null;previewHeld.Clear();overlay.Child=null;pending=null;
        storageChest=null;storageComputer=null;storageQuery="";catalogue=false;
        storageBelt=State.Page==Page.Storage?Land.AimBelt(Walker):null;
        if(storageBelt is {} mid && mid.Port==null && Land.Line(mid.Belt).Closed)storageBelt=null;
        if(storageBelt==null && State.Page==Page.Storage && Walker.Trace(Land) is {} target && Valley.StorageBlock(target.Kind) && !Walker.Creative &&
            Land.Contents(target.Target)!=null)
            storageChest=target.Target;
        else if(State.Page==Page.Storage && Walker.Trace(Land) is {Kind:Tile.ComputerCase} pc){storageBelt=null;storageComputer=pc.Target;}
        var play=State.Page==Page.Play;
        overlay.Visibility=play?Visibility.Collapsed:Visibility.Visible;
        outdoorHud.Visibility=play?Visibility.Visible:Visibility.Collapsed;
        beltPanel.Visibility=vitals.Visibility=Visibility.Visible;
        beltPanel.IsHitTestVisible=!play;
        beltPanel.Children[0].Visibility=beltPanel.Children[1].Visibility=play?Visibility.Visible:Visibility.Collapsed;
        overlay.Padding=new Thickness(8,6,8,108);
        if(practice)vitals.Visibility=Visibility.Collapsed;
        if(!play && practice){
            beltPanel.Visibility=vitals.Visibility=Visibility.Collapsed;
            overlay.Padding=new Thickness(8,6,8,6);
            field!.Look(Walker);PracticeMenu();return;
        }
        if(!play){ArrangeVitals();DrawBelt();}
        field!.Look(Walker);
        UpdateCompany(0);
        OutingHint();
        RefreshAnimals();
        if(play){
            if(reviewYard){
                beltPanel.Visibility=vitals.Visibility=outdoorHud.Visibility=Visibility.Collapsed;
                OutdoorAim();CaptureLook();Animate();return;
            }
            PrepareAttachments();
            ConditionTime=lastAnimalTick=clock.ElapsedMilliseconds;
            if(IsVisible)animalTimer.Start();
            noticePanel.Visibility=Visibility.Collapsed;
            entered??=clock.ElapsedMilliseconds;
            DrawBelt();OutdoorAim();WatchPlants();CaptureLook();Animate();return;
        }
        if(panel==PanelId.Map)MapScreen();
        else if(panel==PanelId.Building)BuildingPanel();
        else if(panel==PanelId.Villages)VillageRoster();
        else if(panel==PanelId.WardZone)WardPanel();
        else if(panel==PanelId.Guide)ShowGuide();
        else if(panel==PanelId.BreedingBook)ShowBreedingBook();
        else if(panel==PanelId.TameGear)TameEquipment();
        else if(panel==PanelId.Tames)TamePanel();
        else if(panel==PanelId.Craft)CraftPanel();
        else if(panel==PanelId.Blueprinting)PrintEditor();
        else if(panel==PanelId.RailVehicle)VehiclePanel();
        else if(State.Page==Page.Storage || panel==PanelId.Build)OutdoorStorage();
        else if(panel is PanelId.Player or PanelId.PlayerSettings or PanelId.Keys or PanelId.Video or PanelId.Skins or PanelId.Sound or PanelId.Company or PanelId.Creative or PanelId.Checkpoint or PanelId.Wear or PanelId.Maker)ShowPanel();
        else DirectoryPanel();
    }

    readonly CameraPointer cameraPointer=new();
    Point ScreenCentre(){
        var pos=terrain.PointToScreen(new Point(terrain.ActualWidth*.5,terrain.ActualHeight*.5));
        return new Point(Math.Round(pos.X),Math.Round(pos.Y));
    }
    void ResetPointer(){
        mousePending=false;
        cameraPointer.Reset();
    }
    void CaptureLook(){
        if(!usePointer || !IsActive || !terrain.IsVisible || terrain.ActualWidth<=0 || terrain.ActualHeight<=0)return;
        ResetPointer();
        terrain.Focusable=true;Keyboard.Focus(terrain);
        if(!terrain.CaptureMouse())return;
        terrain.Cursor=Cursors.None;
        cameraPointer.Centre(ScreenCentre());
        mousePending=false;
    }
    void ReleaseLook(){
        animalTimer.Stop();StopStream();toolHand.Reset();throwing=null;heldArt.Visibility=Visibility.Visible;wildEffects.Children.Clear();
        ResetPointer();
        if(growthTimer.IsEnabled){GrowNearby();growthTimer.Stop();}
        if(entered!=null){RecordTime();entered=null;Changed();}
        EndMining();
        terrain.Cursor=null;
        if(terrain.IsMouseCaptured)terrain.ReleaseMouseCapture();
    }
    bool mousePending;
    void LookAround(){
        if(mousePending || !IsActive || !terrain.IsMouseCaptured || State.Page!=Page.Play)return;
        mousePending=true;Animate();
    }
    void ReadPointer(){
        if(!mousePending)return;
        mousePending=false;
        if(!IsActive || !terrain.IsMouseCaptured || State.Page!=Page.Play)return;
        var centre=ScreenCentre();
        var pixels=cameraPointer.Read(centre);
        if(pixels==default)return;
        var delta=terrain.PointFromScreen(centre+pixels)-terrain.PointFromScreen(centre);
        if(CraftRunning){MoveTool(delta.X,delta.Y);return;}
        TurnView((float)delta.X*.0031f,(float)-delta.Y*.0031f);
    }
    internal void TurnView(float x,float y){
        Walker.Yaw=MathF.IEEERemainder(Walker.Yaw+x,MathF.Tau);
        Walker.Pitch=Math.Clamp(Walker.Pitch+y,-1.55f,1.55f);
        OutdoorAim();Changed();
    }
    bool OutdoorKey(Key code){
        if(code==keys["talk"])return GreetNeighbour();
        if(code==keys["reheat"] && CraftRunning && ActiveWork is {Hot:true} work && work.Accessible()){
            work.Reheat();RefreshPiece(work);Changed();return true;
        }
        if(code==keys["drop"]){
            sneak.Modified();
            // One of the held item, or the whole stack with sneak held, onto the ground in front as its spinning drop.
            if(Walker.Creative || Walker.Held()==Tile.Air)return true;
            if(!Walker.DropHeld(Land,down.Contains(keys["sneak"]))){Notice("No room to drop it");return true;}
            EndMining();Changed();DrawBelt();OutdoorAim();
        }else if(code==keys["empty"])OutdoorSlot(9);
        else if(code==keys["previewJump"] || code==keys["run"] || code==keys["sneak"] ||
            code==keys["forward"] || code==keys["back"] || code==keys["right"] || code==keys["left"]){
            if(down.Add(code) && code==keys["sneak"] && !Walker.Flight)sneak.Press();
            Animate();
        }else{
            int i=Array.FindIndex(rowBindings,k=>keys[k]==code);
            if(i<0)return false;OutdoorSlot(i);
        }
        return true;
    }
    internal void ScrollBelt(int delta,bool page){
        if(delta==0 || State.Page!=Page.Play || !State.Focused)return;
        int step=-Math.Sign(delta);
        if(page)Walker.SelectPage((Walker.ActivePage()+ExplorerState.PageCount+step)%ExplorerState.PageCount);
        OutdoorSlot(page?Walker.Selected:(Walker.Selected+10+step)%10);
    }
    void OutdoorSlot(int slot){
        EndMining();StopStream();Walker.Selected=slot;DrawBelt();OutdoorAim();Changed();
    }
    internal void EndMining(){
        heldAction=null;
        ClearTarget();
    }
    void ClearTarget(){
        if(mining!=null)StopStream();
        if(field?.DigFace(default,Tile.Air,0)==true)field.Look(Walker);
        ReleaseTool();mining=null;worked=0;if(!CraftRunning)strike.Width=0;heldArt.RenderTransform=Transform.Identity;
    }
    internal void OutdoorDown(MouseButton button)=>OutdoorPress(button,true);
    internal void OutdoorUp(MouseButton button){
        if(button==(heldAction?.Button??MouseButton.Left))EndMining();
    }
    internal void OutdoorPress(MouseButton button)=>OutdoorPress(button,false);
    void OutdoorPress(MouseButton button,bool hold){
        if(reviewYard)return;
        if(State.Page!=Page.Play || !State.Focused)return;
        sneak.Modified();
        ReadPointer();
        EndMining();StopStream();
        if(Walker.Driving!=null){
            if(button==MouseButton.Right && RailShift){OpenVehicle(new(Walker.Driving,true));return;}
            if(button==MouseButton.Right){
                if(!Walker.LeaveTrain(Land))Notice("No safe footing · drive to a platform");
                Changed();DrawBelt();OutdoorAim();
            }
            return;
        }
        if(button==MouseButton.Middle && FlatTour && Land.Flat && Walker.Creative && !CraftRunning){
            PickSample();return;
        }
        if(ActiveWork is {} work){
            if(work.Complete){EndReveal();return;}
            if(button==MouseButton.Right && practice)BackToPractice();
            else if(button==MouseButton.Right)PauseWork();
            else if(button==MouseButton.Left)BeginStroke(work);
            return;
        }
        if(button is MouseButton.Left or MouseButton.Right && RailInteraction(button))return;
        if(button==MouseButton.Right && HeldPet!=null){AnimalInput(button);return;}
        if(button==MouseButton.Right && Walker.Held()==Tile.ChestTrolley){
            if(Walker.PlacementTarget(Land) is not Contact hit)Notice("Out of reach");
            else if(UseAt(hit,false) is string reason)Notice(reason);
            else Notice(Walker.CarriedChest==null?"Chest placed":"Chest lifted");
            return;
        }
        if(button==MouseButton.Right && HoldingBook){
            OpenPanel(PanelId.BreedingBook);return;
        }
        if(button==MouseButton.Right && !NeonSeat && Partner.Joined && Walker.Held()==Tile.WateringCan &&
            down.Contains(keys["sneak"])){AskGarden();return;}
        if(button==MouseButton.Right && Walker.Held()==Tile.Air && !down.Contains(keys["sneak"]) && GreetNeighbour())return;
        bool fittingGuide=workingGuide!=null && assignment==null && !down.Contains(keys["sneak"]);
        if(button==MouseButton.Right && FactoryPress()){
            if(hold && fittingGuide && workingGuide!=null)Hold(WorkAction.Fit,UseDelay());
            Changed();DrawBelt();OutdoorAim();return;
        }
        if(button==MouseButton.Right && Land.AimBelt(Walker) is {} cargo){
            if(cargo.Port!=null && Walker.Held()==Tile.Air && down.Contains(keys["sneak"])){
                if(Walker.Place(Land,false,journey!.Players[NeonSeat?0:1]) is string message)Notice(message);
                Changed();DrawBelt();OutdoorAim();
            }else if(cargo.Port==null && Land.Line(cargo.Belt).Closed)Notice("Use the input or export pulley");
            else Navigate(ActionId.Storage);
            return;
        }
        if(button==MouseButton.Left && Walker.Held()!=Tile.MatterSpewer && LandView.IsTool(Walker.Held())){
            toolHand.Start();Animate();
        }
        if(button==MouseButton.Right && Walker.Held()==Tile.BuilderHammer && Walker.Trace(Land)?.Kind!=Tile.BuildSite && down.Contains(keys["run"])){
            pending=null;OpenPanel(PanelId.Build);return;
        }
        if(button==MouseButton.Right && Walker.Trace(Land) is Contact target && InteractField(target)){
            if(hold && target.Kind==Tile.BuildSite && Walker.Held()==Tile.BuilderHammer && !down.Contains(keys["sneak"]))
                Hold(WorkAction.Construct,340);
            return;
        }
        if(AnimalInput(button,hold))return;
        if(button==MouseButton.Right && Walker.Held()==Tile.FishingRod &&
            Walker.Trace(Land,out _,true)?.Kind==Tile.Water){
            int before=Walker.Gathered;
            Notice(Walker.Fish(Land));
            if(Walker.Gathered>before){toolHand.Start(420);Animate();DrawBelt();Changed();}
            return;
        }
        var contact=button==MouseButton.Right?Walker.PlacementTarget(Land):Walker.Trace(Land);
        if(button==MouseButton.Right && contact is Contact station && Valley.Station(station.Kind)){
            if(practice)BackToPractice();else OpenCraft();return;
        }
        // Aiming at a plant or loose object should not accidentally eat the held food.
        if(button==MouseButton.Right && !(contact is Contact aimed && Valley.Loose(aimed.Kind)) &&
            !(Valley.CosmicFood(Walker.Held()) && down.Contains(keys["run"])) && Walker.Eat()){
            DrawBelt();Changed();return;
        }
        if(hold && button==MouseButton.Left)Hold(WorkAction.Break,0);
        if(contact is null && button==MouseButton.Right && Walker.AirTarget(Land) is Contact air){
            if(UseAt(air,false) is string placed)Notice(placed);
            return;
        }
        if(contact is not Contact h){
            if(hold && button==MouseButton.Right)HoldUse(null);
            Notice("Out of reach");return;
        }
        if(button==MouseButton.Right){
            if(h.Kind==Tile.Pedestal && (Land.PedestalCharge(h.Target)>0 || Walker.Held()==Tile.ChargedCrystal)){
                var error=Land.PedestalCharge(h.Target)>0?Land.TakeCrystal(Walker,h.Target):Land.InsertCrystal(Walker,h.Target);
                if(error!=null)Notice(error);else{Changed();DrawBelt();OutdoorAim();}
                return;
            }
            if(h.Kind is Tile.Pedestal or Tile.SoulConverter){OpenTames(null,h.Target);return;}
            if(h.Kind==Tile.ComputerCase){
                Navigate(ActionId.Storage);return;
            }
            if(h.Kind==Tile.Chest && CapacityRack.IsRack(Walker.Held())){
                if(Walker.FitChest(Land,h.Target,Walker.Held()) is string error)Notice(error);
                else{DrawBelt();Changed();Notice($"Chest · {Land.StorageSlots(h.Target)} slots");}
                return;
            }
            if(h.Kind==Tile.Chest || Valley.Cabinet(h.Kind) && !Valley.CanPlace(Walker.Held())){
                Navigate(ActionId.Storage);return;
            }
            bool build=down.Contains(keys["run"]) && Walker.Held()==Tile.Air;
            if(Walker.Held()==Tile.BuilderHammer && !ExplorerState.Plans.Contains(Walker.BuildChoice) && !Valley.Loose(h.Kind)){
                pending=null;OpenPanel(PanelId.Build);return;
            }
            if(hold && !build)HoldUse(h);
            if(UseAt(h,build) is string message)Notice(message);
        }else if(button==MouseButton.Left && BeginMining(h) is string reason)Notice(reason);
    }
    void OutdoorStep(int ms,double budget,long now){
        ReadPointer();
        if(guideChanged){RefreshGuide();OutdoorAim();}
        long probe=Probe.Begin();
        field!.StreamNext(budget);
        Probe.End("stream one region",probe);
        if(throwing!=null)AdvanceThrow(ms);
        field.AdvanceDrops(ms);
        int KeyDown(string id)=>down.Contains(keys[id])?1:0;
        var vector=new Vector2(KeyDown("right")-KeyDown("left"),KeyDown("forward")-KeyDown("back"));
        var pos=Walker.Feet;
        jumpHeld=KeyDown("previewJump")==1;
        bool heldSneak=KeyDown("sneak")==1;
        bool slow=Walker.Flight?heldSneak:sneak.Moving(heldSneak);
        int drops=Land.DropRevision;
        Walker.Walk(Land,ms*.001f,vector,jumpHeld,KeyDown("run")==1,slow,heldAssist,fallAssist,Walker.Flight,collectDrops:true);
        if(Land.DropRevision!=drops)DrawBelt();
        if(ConditionTick(now))return;
        if(pos!=Walker.Feet){Changed();OutdoorAim();ShowVitals();}
        toolHand.Tick(ms,mining is Contact job && worked+ms<Walker.Milliseconds(Land.Original(job.Target)));
        if(TerrainView.External)UpdateObserver(ms);
        AdvanceStream(ms);
        if(mining==null)ContinueAction(ms);
        if(mining is not Contact h)return;
        worked+=ms;
        double fraction=Math.Min(1,worked/(double)Walker.Milliseconds(Land.Original(h.Target)));
        strike.Width=185*fraction;
        if(toolHand.Kind==Tile.Air){
            double swing=Math.Abs(Math.Sin(worked*Math.PI/260));
            heldArt.RenderTransform=new TranslateTransform(-75*swing,-48*swing);
        }
        if(fraction<1){
            if(Walker.Held()==Tile.MatterSpewer){BeamAtBlock(h);return;}
            if(!Walker.Creative && TerrainView.DigFace(h.Target,Land.Original(h.Target),fraction))TerrainView.Look(Walker);
            var worn=Walker.Wear(Land,h,fraction);
            if(worn!=h){mining=worn;mapKey=null;Changed();OutdoorAim();}
            return;
        }
        var source=Land.Original(h.Target);
        ClearTarget();
        var tool=Walker.Held();
        bool lastUse=FirstTool(tool)?.Remaining==1;
        int before=Walker.Bag.GetValueOrDefault(tool);
        if(Walker.Harvest(Land,h)){
            if(tool==Tile.MatterSpewer)PulseAt(contactPoint);
            else if(Walker.Particles)field.BreakChips(h.Target,source);
            if(lastUse && Walker.Bag.GetValueOrDefault(tool)<before)Notice("Head worn out · Handle and binding returned");
            mapKey=null;Changed();DrawBelt();OutdoorAim();
            ContinueAction(0);
        }
    }
    void OutdoorAim(){
        WaterLevel();RefreshSky();
        long probe=Probe.Begin();
        field!.Look(Walker);
        Probe.End("look and attach",probe);
        UpdateObserver(0);
        var h=Walker.Trace(Land,out float reach);
        if(mining is Contact active && h!=active){
            if(h is Contact next && next.Target==active.Target && next.Kind==active.Kind)mining=next;
            else ClearTarget();
        }
        if(FlatTour && Land.Flat)FlatCaption(h);
        if(reviewYard){YardCaption();return;}
        AimLabel(h,reach);
        // O while a block would go into open air ahead, below or above.
        cross.Text=h==null && Walker.AirTarget(Land)!=null?"O":"+";
        FollowMap();
    }
    // Keep contextual controls visible when the world clock advances
    // without any mouse motion.
    internal void AimLabel(Contact? h,float reach){
        AnimalLabel(h);
        if(workingGuide!=null){
            targetLabel.Text=GuideHint();
            targetLabel.Visibility=Visibility.Visible;
        }else if(!CraftRunning && mining==null && Walker.Held()==Tile.ChestTrolley){
            targetLabel.Text=Walker.CarriedChest is {} load?$"Right-click   ·   Set down {load.Name??"chest"}":"Right-click   ·   Lift chest";
            targetLabel.Visibility=Visibility.Visible;
        }else if(!CraftRunning && mining==null && HoldingBook){
            targetLabel.Text="Right-click   ·   Read breeding book";
            targetLabel.Visibility=Visibility.Visible;
        }else if(!CraftRunning && mining==null && HeldPet==null && !NeonSeat && Partner.Joined && !Partner.WaitHere &&
            Walker.Held()==Tile.WateringCan && (gardenHelp!=null || h is {} bed && GardenHelp.CanAim(bed.Kind))){
            targetLabel.Text=GardenHint(keys["sneak"],gardenHelp?.Progress,Walker.CanWater);
            targetLabel.Visibility=Visibility.Visible;
        }else if(!CraftRunning && mining==null && HeldPet==null && field!.Speaker(Walker,reach,Seat) is {} neighbour){
            targetLabel.Text=$"{keys["talk"]}   Talk to {neighbour.Person.Name}";
            targetLabel.Visibility=Visibility.Visible;
        }else if(!CraftRunning && mining==null && HeldPet==null && AimAtCompanion(reach)){
            targetLabel.Text=$"{keys["talk"]}   {CompanionName}   ·   {(Partner.WaitHere?"Follow me":"Wait here")}";
            targetLabel.Visibility=Visibility.Visible;
        }
    }
    internal static string Label(Tile t)=>t switch{
        Tile.Hoe=>"Flint hoe",Tile.DirtPath=>"Dirt path",
        Tile.Farmland=>"Farmland",Tile.UnderworldFarmland=>"Underworld farmland",
        Tile.RainBarrel=>"Rain barrel",Tile.Cauldron=>"Cauldron",Tile.StandingBucket=>"Standing bucket",
        >=Tile.Terracotta and <=Tile.PinkTerracotta=>LandView.TerracottaName(t),
        Tile.OakTrunk=>"Oak trunk",Tile.BirchTrunk=>"Birch trunk",
        >=Tile.CedarSapling and <=Tile.StarSapling=>BoundaryParts.Materials[Forest.Material(t)].Name+" sapling",
        _ when Forest.Trunk(t)=>BoundaryParts.Materials[Forest.Material(t)].Name+" log",
        _ when Forest.Crown(t)=>BoundaryParts.Materials[Forest.Material(t)].Name+" leaves",
        Tile.Fence=>"Fence",Tile.Gate=>"Swing gate",
        Tile.TimberBoards=>"Timber planks",Tile.TimberLog=>"Timber log",Tile.LargeBricks=>"Large bricks",
        Tile.BuildingStairs=>"Material stairs",Tile.BuildingSlab=>"Material slab",Tile.StoneWall=>"Stone wall",
        Tile.JoinerBench=>"Joiner's bench",Tile.Stonecutter=>"Stonecutter",
        _ when ColonyBlocks.Decor(t)=>ColonyBlocks.Label(t),
        Tile.Letterbox=>"Building letterbox",Tile.VillageSign=>"Building sign",Tile.Ward=>"Village ward",Tile.AreaFlatten=>"Area flatten",
        _ when WorkshopRecipes.Parts.ContainsKey(t) || t is Tile.CopperGrit or Tile.IronGrit or Tile.GoldGrit=>WorkshopRecipes.Name(t),
        Tile.MillCasting=>"Gear casting and crucible",Tile.GearCasting=>"Gear casting",Tile.GearMould=>"Gear mould",Tile.PouredGear=>"Cast gear blank",
        Tile.CrucibleTongs=>"Tongs with crucible",Tile.PouringTongs=>"Tongs with molten iron",Tile.BuildSite=>"Blueprint",
        Tile.CustomBlock=>"Custom block",Tile.Birch=>"Birch log",Tile.Spot=>"Stone crafting spot",Tile.Branch=>"Fallen branch",Tile.Rock=>"Loose rock",
        Tile.Tuft=>"Tall grass",Tile.Litter=>"Leaf litter",Tile.Cobble=>"Cobblestone",Tile.Aspen=>"Aspen leaves",
        Tile.FlintAxeHead=>"Flint axe head",Tile.FlintPickHead=>"Flint pick head",Tile.BuilderHammer=>"Builder hammer",Tile.Air=>"Empty hand",Tile.Hatchet=>"Stone hatchet",Tile.Pick=>"Stone pick",Tile.Table=>"Work table",Tile.Chest=>"Wooden chest",
        Tile.Charcoal=>"Charcoal",Tile.Coke=>"Coke",Tile.FuelPortion=>"Fuel portion",
        Tile.Retort=>"Firebrick retort",Tile.SealingPitch=>"Sealing pitch",
        Tile.Tin=>"Tin ore",Tile.RawTin=>"Raw tin",Tile.TinGrit=>"Tin grit",Tile.TinIngot=>"Tin ingot",
        Tile.Zinc=>"Zinc ore",Tile.RawZinc=>"Raw zinc",Tile.ZincGrit=>"Zinc grit",Tile.ZincIngot=>"Zinc ingot",
        Tile.Silver=>"Silver ore",Tile.RawSilver=>"Raw silver",Tile.SilverGrit=>"Silver grit",Tile.SilverIngot=>"Silver ingot",
        Tile.Nickel=>"Nickel ore",Tile.RawNickel=>"Raw nickel",Tile.NickelGrit=>"Nickel grit",Tile.NickelIngot=>"Nickel ingot",
        Tile.RawCopper=>"Raw copper",Tile.RawIron=>"Raw iron",Tile.RawGold=>"Raw gold",Tile.CoalPiece=>"Coal lump",
        Tile.Gem=>"Diamond gem",Tile.Shard=>"Glass shard",Tile.IceShard=>"Ice shard",Tile.Bone=>"Bone fragments",
        Tile.LooseBrick=>"Loose brick",Tile.LooseGravel=>"Loose gravel",Tile.Flagstone=>"Cut flagstone",
        Tile.Iron=>"Iron ore",Tile.Copper=>"Copper ore",Tile.Gold=>"Gold ore",Tile.Coal=>"Coal ore",
        Tile.WoodAsh=>"Wood ash",Tile.BurntLog=>"Burnt log",Tile.Sprout=>"Wheat shoots",Tile.GreenWheat=>"Young wheat",Tile.RipeWheat=>"Ripe wheat",
        Tile.Seeds=>"Wheat seeds",Tile.RipeBush=>"Ripe berries",Tile.BerryBush=>"Berry bush",
        Tile.Sapling=>"Oak sapling",Tile.BirchSapling=>"Birch sapling",Tile.Mushrooms=>"Mushroom patch",
        Tile.Oven=>"Stone oven",Tile.BerryTart=>"Berry tart",Tile.ApplePie=>"Apple pie",Tile.MushroomPie=>"Mushroom pie",
        Tile.VegetableSoup=>"Vegetable soup",Tile.MeatStew=>"Meat stew",
        Tile.IronPick=>"Iron pick",Tile.IronIngot=>"Iron ingot",Tile.CopperIngot=>"Copper ingot",
        Tile.GoldIngot=>"Gold ingot",Tile.CopperRoof=>"Copper roof",Tile.ClayBank=>"Clay bank",
        Tile.Mud=>"Mud",Tile.BogTurf=>"Bog turf",Tile.MarshReed=>"Marsh reeds",Tile.LilyPad=>"Lily pad",
        Tile.GlowingSeaCucumber=>"Glowing sea cucumber",Tile.GlowReed=>"Glow reed",Tile.StarQuartz=>"Star quartz",Tile.Bellcap=>"Bellcap",
        Tile.CompySkull=>"Compy skull",
        Tile.RaptorSkull=>"Feathered raptor skull",
        Tile.ThreeHornSkull=>"Triceratops skull",
        Tile.ClubTailSkull=>"Ankylosaurus skull",
        Tile.PlateBackSkull=>"Stegosaurus skull",
        Tile.CrestGrazerSkull=>"Parasaurolophus skull",
        Tile.SailBackSkull=>"Spinosaurus skull",
        Tile.SkyBeakSkull=>"Pteranodon skull",
        Tile.LongNeckSkull=>"Apatosaurus skull",
        Tile.MothMouseSkull=>"Moth mouse skull",
        Tile.ProwlerSkull=>"Sixfoot prowler skull",
        Tile.DrakeSkull=>"River drake skull",
        Tile.GiantClaw=>"Giant claw",
        Tile.CerbearHorn=>"Cerbear horn",
        Tile.GolemCore=>"Golem core",
        Tile.HarpyPlume=>"Harpy plume",
        Tile.SirenFin=>"Siren fin",
        Tile.TyrantSkull=>"Tyrannosaur skull",
        Tile.LamiaScale=>"Lamia scale",
        Tile.CentaurBraid=>"Centaur braid",
        Tile.SilkSpool=>"Spider silk",
        Tile.WolfTuft=>"Wolfkin tuft",
        Tile.StagSkull=>"Orchard stag skull",Tile.GoatSkull=>"Cliff goat skull",
        Tile.PandaSkull=>"Red panda skull",Tile.LynxSkull=>"Highland lynx skull",
        Tile.OtterSkull=>"River otter skull",Tile.BellSkull=>"Cinderbell skull",
        Tile.KiteSkull=>"Ribbonkite skull",
        Tile.RaccoonSkull=>"Raccoon skull",Tile.SkunkSkull=>"Skunk skull",Tile.BadgerSkull=>"Badger skull",
        Tile.BeaverSkull=>"Beaver skull",Tile.MooseSkull=>"Moose skull",Tile.ZebraSkull=>"Zebra skull",
        Tile.ElephantSkull=>"Elephant skull",Tile.ToucanSkull=>"Toucan skull",Tile.OwlSkull=>"Owl skull",
        Tile.PuffinSkull=>"Puffin skull",Tile.BlueJaySkull=>"Blue jay skull",Tile.FlamingoSkull=>"Flamingo skull",
        Tile.AlligatorSkull=>"Alligator skull",Tile.MonitorSkull=>"Komodo dragon skull",
        Tile.BoarSkull=>"Wild boar skull",Tile.WolfSkull=>"Grey wolf skull",Tile.LeopardSkull=>"Snow leopard skull",
        Tile.GrizzlySkull=>"Grizzly skull",Tile.BisonSkull=>"Bison skull",Tile.MammothSkull=>"Mammoth skull",
        Tile.PachySkull=>"Pachycephalosaurus skull",
        Tile.MillFront=>"Decorative mill wheel",Tile.TimberFrame=>"Timber frame",
        Tile.ShopWindow=>"Shop window",Tile.MarketShade=>"Market shade",
        Tile.AnimalFat=>"Animal fat",Tile.AnimalTooth=>"Animal tooth",Tile.AnimalClaw=>"Animal claw",
        Tile.RunnerSkull=>"Crest runner skull",Tile.AnimalBone=>"Animal bone",Tile.RawMeat=>"Raw meat",Tile.Roast=>"Roast meat",Tile.Pedestal=>"Rune pedestal",Tile.SoulConverter=>"Soul converter",
        Tile.FoxSkull=>"Fox skull",Tile.RabbitSkull=>"Rabbit skull",Tile.FerretSkull=>"Ferret skull",
        Tile.SquirrelSkull=>"Squirrel skull",Tile.DuckSkull=>"Duck skull",Tile.ChickenSkull=>"Chicken skull",
        _ when Wildlife.Crystals.TryGetValue(t,out var tier)=>tier.Name,
        Tile.Diamond=>"Diamond ore",_=>AnimalFood.Label(t)
    };
    internal static FrameworkElement ItemArt(Tile t,int size){
        if(t is Tile.PackedTrain or Tile.PackedCart)return LandView.Framed(t==Tile.PackedTrain?
            LandView.StandingStock(false,true):LandView.RailSample("cart"),size,new(3,2,6));
        // A mod item's own icon, else its block as a cube, else "?" (ModArt.cs).
        if(Items.IsMod(t)){
            if(ModArt.Icon(t) is {} picture)return ModIcon(picture,size);
            return ModArt.Block(t)?LandView.Cube(t,size):Text("?",18,muted);
        }
        if(t is Tile.Pedestal or Tile.SoulConverter)return LandView.Cube(t,size);
        if(InventoryPixels.Items.Contains(t))return InventoryPixels.Icon(t,size);
        if(BoundaryParts.Supports(t))return BlockArt(BoundaryParts.Icon(t),size);
        if(ColonyBlocks.Decor(t))return BlockArt(ColonyBlocks.Shape(t),size);
        if(t is >=Tile.TinGrit and <=Tile.NickelGrit)return LandView.InventoryModel(t,size);
        if(t is Tile.JoinerBench or Tile.Stonecutter or >=Tile.Tin and <=Tile.Nickel)return LandView.Cube(t,size);
        if(t is >=Tile.CopperPickHead and <=Tile.RunedAxeHead)
            return LandView.Framed(LandView.MetalEdge(t),size,new(2,2,5));
        if(ItemPictures.TryGetValue(t,out var art)){
            var icon=Sprite(art.Sheet,art.Index,size,art.Columns);
            if(t is Tile.Shard or Tile.IceShard)icon.OpacityMask=LandView.ShardVeil(t==Tile.IceShard);
            return icon;
        }
        if(t is Tile.WindRotor or Tile.MillRotor or Tile.TowerRotor or Tile.VerticalShaft or Tile.BevelGear or Tile.SailFrame or Tile.SailSheet or Tile.MillFront or Tile.MillCasting or Tile.Wheel3 or Tile.Wheel5 or Tile.Wheel7 or Tile.CastGear)
            return LandView.InventoryModel(t,size);
        if(Valley.Detail(t))return LandView.Cube(t,size);
        if(t is >=Tile.Funnel and <=Tile.GoldGrit)return LandView.Cube(t,size);
        if(t is Tile.CustomBlock or Tile.WoodWheel or Tile.SandMould or Tile.GearMould or Tile.PouredGear or Tile.BuildSite
            or Tile.HotCrucible or Tile.Etchant or Tile.EtchingTank or Tile.EtchedBoard)return LandView.PartIcon(t,size);
        if(LandView.StockName(t) is string stock)return LandView.StockIcon(stock,size,t==Tile.CastGear);
        if(t is Tile.CpuCard or Tile.MemoryCard or Tile.MagiDrive or Tile.FlintAxeHead or Tile.FlintPickHead or Tile.IronPickHead or Tile.Motherboard or Tile.SolderIron
            or Tile.ChipCore or Tile.GearCasting or Tile.ChiselBlank or Tile.IronBlade or Tile.SwordGuard or Tile.Pommel or Tile.SwordGrip)
            return LandView.PartIcon(t,size);
        if(Wildlife.Crystals.TryGetValue(t,out var tier))return CrystalIcon(tier,size);
        if(t is >=Tile.FoxSkull and <=Tile.Carapace or Tile.RunnerSkull || LandView.HasRemains(t))return LandView.Trophy(t,size);
        if(AnimalFood.Feeds.TryGetValue(t,out var feed))return FeedIcon(t,feed.Diet,size);
        if(AnimalFood.Infuse.ContainsKey(t) || AnimalFood.Grind.ContainsKey(t) ||
            t is Tile.StarShard or Tile.Carrot or Tile.Potato or >=Tile.Perch and <=Tile.PrimeMeat or >=Tile.WildTreat and <=Tile.CrystalTreat ||
            t is Tile.GlowingSeaCucumber or Tile.Snowball or Tile.Seeds or Tile.Litter or Tile.VineScraps or Tile.WoodAsh or Tile.Chalk or Tile.Berries)return LandView.GatheredIcon(t,size);
        if(t==Tile.Apple || Valley.CanPlace(t) || t is not (Tile.Air or Tile.Flint) && Valley.WorldTile(t))return LandView.Cube(t,size);
        if(t==Tile.Air)return Text("–",18,muted);
        if(LandView.IsTool(t))return LandView.ToolIcon(t,size);
        return LandView.InventoryModel(t,size);
    }
    static readonly Dictionary<ModArt.Picture,System.Windows.Media.Imaging.BitmapSource> modIcons=[];
    static Image ModIcon(ModArt.Picture art,int size){
        if(!modIcons.TryGetValue(art,out var source)){
            source=System.Windows.Media.Imaging.BitmapSource.Create(art.Width,art.Height,96,96,PixelFormats.Bgra32,null,art.Pixels,art.Width*4);
            source.Freeze();modIcons[art]=source;
        }
        var image=new Image{Source=source,Width=size,Height=size,Stretch=Stretch.Uniform};
        RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.NearestNeighbor);
        return image;
    }
    static Grid FeedIcon(Tile t,Diet diet,int size){
        var food=diet switch{Diet.Meat=>Tile.RawMeat,Diet.Fish=>Tile.Perch,_=>Tile.Carrot};
        var icon=new Grid{Width=size,Height=size,ClipToBounds=true};
        icon.Children.Add(LandView.GatheredIcon(t,size));
        var badge=ItemArt(food,(size+1)/2);
        badge.HorizontalAlignment=HorizontalAlignment.Right;
        badge.VerticalAlignment=VerticalAlignment.Top;
        System.Windows.Automation.AutomationProperties.SetName(badge,Label(food));
        icon.Children.Add(badge);
        return icon;
    }
    void MenuSlot(int slot,Tile? assign=null){
        if(slot<9 && State.Page==Page.Storage && (assign??pending) is Tile item){
            Walker.Assign(slot,item);pending=null;OutdoorStorage();
        }else Walker.Selected=slot;
        Changed();DrawBelt();
    }
    void MenuPage(int page){
        Walker.SelectPage(page);Changed();DrawBelt();
    }
    static Button BeltControl(FrameworkElement picture,string label,Action command){
        var button=Pick(picture,command);
        button.Style=null;button.Background=Brushes.Transparent;button.BorderThickness=new Thickness(0);
        button.Padding=button.Margin=new Thickness(0);button.Focusable=false;
        button.ToolTip=label;button.Cursor=Cursors.Hand;
        System.Windows.Automation.AutomationProperties.SetName(button,label);
        return button;
    }
    static Border BeltSlot(int i,bool selected,FrameworkElement? art,int count){
        var box=new Grid{Width=52,Height=52};
        var slot=new Border{Child=box,Margin=new Thickness(2,1,2,1),BorderThickness=new Thickness(1.5),
            CornerRadius=new CornerRadius(5),BorderBrush=selected?gold:wornEdge,Background=Ink("E51C120B")};
        if(selected)slot.Effect=new System.Windows.Media.Effects.DropShadowEffect{
            ShadowDepth=0,BlurRadius=8,Color=Color.FromRgb(250,182,55),Opacity=.71};
        if(art!=null)box.Children.Add(art);
        else if(i==9)box.Children.Add(new System.Windows.Shapes.Path{
            Data=Geometry.Parse("M6 14 L6 6 Q7 4 9 6 L9 13 L9 3 Q10 1 12 3 L12 13 L12 5 Q14 3 15 5 L15 13 L15 8 Q17 6 18 8 L18 16 Q18 23 11 23 Q7 23 5 19 L1 13 Q1 10 3 11 Z"),
            Stroke=muted,StrokeLineJoin=PenLineJoin.Round,StrokeThickness=1.6,
            Width=21,Height=25,Stretch=Stretch.Uniform});
        void Mark(string value,bool quantity){
            var mark=Text(value,quantity?14:12,bright,true);
            mark.Margin=new Thickness(3,1,3,1);
            mark.VerticalAlignment=quantity?VerticalAlignment.Bottom:VerticalAlignment.Top;
            mark.HorizontalAlignment=quantity?HorizontalAlignment.Right:HorizontalAlignment.Left;
            mark.Effect=new System.Windows.Media.Effects.DropShadowEffect{ShadowDepth=1,BlurRadius=2,Opacity=1};
            box.Children.Add(mark);
        }
        Mark(((i+1)%10).ToString(),false);
        if(count>1)Mark(count.ToString(),true);
        return slot;
    }
    void DrawBelt(){
        ShowVitals(true);belt.Children.Clear();
        bool menu=State.Page!=Page.Play;
        if(!Equals(pages.Tag,(Walker.ActivePage(),menu))){
            pages.Tag=(Walker.ActivePage(),menu);pages.Children.Clear();
            for(int i=0;i<ExplorerState.PageCount;i++){
                var gem=Sprite("hotbar-hud",i==Walker.ActivePage()?6:7,12);
                gem.Margin=new Thickness(3,0,3,0);
                int page=i;
                pages.Children.Add(menu?BeltControl(gem,"Hotbar "+(page+1)+(page==Walker.ActivePage()?", current":", switch"),()=>MenuPage(page)):gem);
            }
        }
        for(int i=0;i<10;i++){
            var soul=Land.Animals.Bound(Walker,Seat,i);
            var item=soul?.Soul??(i==9?Tile.Air:Walker.Bar()[i]);
            bool selected=i==Walker.Selected;
            var slot=BeltSlot(i,selected,item==Tile.Air?null:soul==null?CarriedArt(item,50):OccupiedIcon(soul,50),
                soul==null && item!=Tile.Air && !Walker.Creative?Walker.Bag[item]:0);
            if(menu){
                int n=i;
                var choice=BeltControl(slot,(soul?.Name??CarriedName(item))+", slot "+(n+1),()=>MenuSlot(n));
                if(n<9){
                    if(soul!=null)DragFrom(choice,new SoulDrag(soul,n));
                    else if(item!=Tile.Air)DragFrom(choice,new SlotItem(item,SlotOrigin.Bar,n));
                    DropOn(choice,value=>BindDrop(value,n));
                    if(State.Page==Page.Storage)StorageRightClick(choice,()=>MenuSlot(n,Tile.Air));
                }
                belt.Children.Add(choice);
            }else belt.Children.Add(slot);
        }
        if(Walker.Driving!=null){toolHand.Equip(Tile.Air,Tile.Air,default);heldArt.Child=null;return;}
        if(CraftRunning && ActiveWork is {RequiredTool:Tile.Air} w)toolHand.Borrow(w.StationTool);
        else{
            var held=Walker.Held();
            var stats=FirstTool(held);
            toolHand.Equip(held,held==Tile.ChestTrolley && Walker.CarriedChest!=null?Tile.Chest:stats?.Head??Tile.Air,stats?.Hilt??default);
        }
        heldArt.Child=HeldPet is {} pet?BuildArt(pet.Soul,151):Walker.Held()==Tile.Air || toolHand.Kind!=Tile.Air?null:
            AnimalFood.Infuse.ContainsKey(Walker.Held())?LandView.Cube(Walker.Held(),151):
            BoundaryParts.Supports(Walker.Held())?CarriedArt(Walker.Held(),151):BuildArt(Walker.Held(),151);
    }
}
