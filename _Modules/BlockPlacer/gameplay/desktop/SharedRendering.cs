using System.Windows;
using System.Windows.Controls;
using BlockPlacer.Gameplay;
using V=System.Numerics.Vector3;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    internal sealed partial class SharedWindow
    {
        RiversideDisplay? mirror;
        LandView? landscape;
        Observer? partner;
        internal Observer? PartnerBody=>partner;
        HandLoad? partnerDesign;
        static FrameworkElement SharedItem(Tile item,int size,CarriedTool? tool)=>tool==null?
            ItemArt(item,size):LandView.ToolIcon(item,size,tool.Head,tool.Hilt);
        HandLoad PartnerLoad(ExplorerPose other){
            var item=other.Held;
            if(item is Tile.Air or Tile.Floor || LandView.IsTool(item))return default;
            if(item!=Tile.CustomBlock)return new(item,other.Fitting?.Finish);
            if(partnerDesign is {} cached)return cached;
            var saved=folder==null?null:LoadLocal<WearSettings>(folder,BlockFileFor(server!=null));
            return partnerDesign??=new(item,Design:BakeDesign(WearSettings.Read(saved,true)));
        }
        readonly ToolSwing hand=new(),otherTool=new();
        readonly Border carried=new(){HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Bottom,
            Margin=new Thickness(0,0,45,47)};
        readonly TextBlock target=Text("",14,bright,true),heading=Text("",14,gold,true);
        readonly TextBlock cross=Text("+",21,System.Windows.Media.Brushes.White,true);
        readonly StackPanel belt=Line(),meters=Line();
        PlayView? drawn;
        int? lastSun;
        long hintUntil;
        string hint="";
        void Hint(string text){
            hint=text;hintUntil=(Snapshot?.Tick??0)+3500;target.Text=text;
        }
        void ClearView(){
            hintUntil=0;
            world.Children.Clear();hud.Children.Clear();
            if(target.Parent is Border focus)focus.Child=null;
            if(heading.Parent is Border title)title.Child=null;
            if(belt.Parent is Panel panel)panel.Children.Remove(belt);
            mirror=null;landscape=null;partner=null;partnerDesign=null;drawn=null;lastSun=null;
        }
        void PrepareView(PlayRegion region){
            mirror=new(region);landscape=new(mirror.Land);
            mirror.Land.Changed+=CheckProjection;
            landscape.SharedTracks=mirror.Tracks;
            world.Children.Add(landscape.View);
            hud.Children.Add(hand.View);hud.Children.Add(carried);
            cross.Text="+";
            cross.HorizontalAlignment=HorizontalAlignment.Center;cross.Margin=new Thickness(0);
            hud.Children.Add(cross);
            var title=Plate(heading);
            title.HorizontalAlignment=HorizontalAlignment.Left;title.VerticalAlignment=VerticalAlignment.Top;
            title.Margin=new Thickness(14);hud.Children.Add(title);
            meters.VerticalAlignment=VerticalAlignment.Top;meters.HorizontalAlignment=HorizontalAlignment.Right;
            meters.Margin=new Thickness(14);hud.Children.Add(meters);
            var bottom=new StackPanel{HorizontalAlignment=HorizontalAlignment.Center,
                VerticalAlignment=VerticalAlignment.Bottom,Margin=new Thickness(12)};
            var focus=Plate(target,3);
            focus.HorizontalAlignment=HorizontalAlignment.Center;
            bottom.Children.Add(focus);bottom.Children.Add(belt);hud.Children.Add(bottom);
        }
        string WheelHelp(string note)=>note.Replace("Shift +",controls["run"] switch{
            System.Windows.Input.Key.LeftShift=>"Left Shift +",System.Windows.Input.Key.RightShift=>"Right Shift +",
            var key=>key+" +"
        });
        string RailHelp(RailFocus rail,Tile kit){
            if(Valley.FuelDistance(kit)>0)return $"RMB refuel · +{Valley.FuelDistance(kit):N0} blocks";
            var shift=controls["run"]==System.Windows.Input.Key.LeftShift?"Shift":controls["run"].ToString();
            var undo=controls["sneak"]==System.Windows.Input.Key.LeftCtrl?"Ctrl":controls["sneak"].ToString();
            if(rail.From!=null)return $"{rail.Guides.Length}/32 guides · RMB guide or finish"+
                (kit!=Tile.CoveredRun?$" · {shift} snap":"")+$" · {undo} undo";
            if(rail.Plan is {} mode)return mode switch{
                RailPlan.Fleet=>$"Loading chest · RMB fleet · {undo} + RMB one train",
                RailPlan.Through when rail.Step==0=>$"Choose loading chest or fleet track · {undo} + RMB local",
                RailPlan.Through=>"RMB final destination chest",
                RailPlan.Cart or RailPlan.Train=>"RMB loading chest",
                RailPlan.Hold=>"RMB track to hold or release",
                RailPlan.Stock=>rail.Step==0?"RMB controller":rail.Step==1?"RMB stock chest":"RMB track",
                _=>$"RMB fit {mode.ToString().ToLowerInvariant()} · {undo} + RMB remove · {shift} + RMB plans"
            };
            if(rail.Dock)return $"{shift} + RMB {(rail.Drain?"open feed":"drain")} · {undo} + RMB remove";
            if(rail.OnTrack)return $"{shift} + RMB {(rail.Held?"release":"hold")} signal · {undo} + RMB remove";
            return kit==Tile.FreightRail?$"Chest · RMB cart · {shift} + RMB train":"RMB loading chest";
        }
        void Draw(PlayView v){
            if(mirror==null)PrepareView(v.Region);
            // O marks a block that would be built in the open air.
            cross.Text=v.AirAim?"O":"+";
            // The defeated animal disappears from the new snapshot. Start
            // its fall from the pose that was actually on screen.
            void Fall(WildlifeImpact? current,WildlifeImpact? previous){
                if(current is not {Fell:true} || current==previous || drawn==null)return;
                if(mirror!.Land.Animals.Nearby.FirstOrDefault(a=>a.Id==current.Animal) is {} animal){
                    animal.Health=0;
                    landscape!.ShowFall(animal,v.Tick*.001);
                }
            }
            Fall(v.Impact,drawn?.Impact);Fall(v.OtherImpact,drawn?.OtherImpact);
            mirror!.Show(v);
            var self=mirror.Self;
            int y=Cell.At(self.Feet).Y;
            bool deep=mirror.Land.AtGroves(y) || v.Region.Crystal && y<0;
            int depth=deep?(int)Math.Clamp(Math.Round((Valley.GroveRoof+28-self.Feet.Y)*4),0,100):0;
            int sun=deep?-2-depth:v.Sun;
            if(lastSun!=sun){
                world.Background=landscape!.Daylight(sun/20d,gradual:lastSun!=null,depth:depth*.01);
                lastSun=sun;
            }
            landscape!.Look(self,v.Self.Held==Tile.Torch && (v.Creative || (uint)v.Selected<v.BarCounts.Length && v.BarCounts[v.Selected]>0));
            if(landscape.ShowingDrops)landscape.AdvanceDrops((int)Math.Clamp(v.Tick-(drawn?.Tick??v.Tick),0,250));
            ProjectGuide(v);
            if(v.Rail?.From!=drawn?.Rail?.From || v.Rail?.Guides.Length!=drawn?.Rail?.Guides.Length)
                landscape.Preview(v.Rail?.From,v.Rail?.Guides.ToList()??[]);
            if(landscape.Streaming)landscape.StreamNext(3);
            // Look can keep every chunk while the host advances its shafts.
            if(v.Mills!=null || drawn?.Mills!=null || v.Belts!=null || drawn?.Belts!=null ||
                v.Tracks!=null || drawn?.Tracks!=null)landscape.ShowMills();
            landscape.ShowAnimals(self,v.Tick*.001,null,3,12);
            landscape.ShowResidents(v.Residents,v.Tick,v.Markets,v.ShopShelf);
            landscape.ShowTrout(v.Outing);
            int ms=(int)Math.Clamp(v.Tick-(drawn?.Tick??v.Tick),1,100);
            hand.Equip(v.Self.Held,v.Self.Fitting?.Head??Tile.Air,v.Self.Fitting?.Hilt??default);
            if(v.Impact is {} hit && hit!=drawn?.Impact){
                if(hit.Weapon==v.Self.Held)hand.Start(hit.Duration);
                Hint(hit.Notice);
            }
            if(v.Digging && drawn?.Digging!=true)hand.Start();
            hand.Tick(ms,v.Digging);
            if(v.Self.Held==Tile.MatterSpewer && v.Impact is {Weapon:Tile.MatterSpewer} pulseHit &&
                v.Tick-pulseHit.Tick<260)
                landscape.Stream(null,hand.Tip,new(pulseHit.X,pulseHit.Y,pulseHit.Z),v.Tick*.001f,1-(v.Tick-pulseHit.Tick)/260f);
            else if(v.Self.Held==Tile.MatterSpewer && v.Digging && self.Trace(mirror.Land,out var reach)!=null)
                landscape.Stream(null,hand.Tip,self.Eye()+self.Direction()*Math.Max(.06f,reach-.035f),v.Tick*.001f);
            else landscape.ClearStream();
            if(drawn?.Self.Held!=v.Self.Held)
                carried.Child=v.Self.Held==Tile.Air || hand.Kind!=Tile.Air?null:ItemArt(v.Self.Held,151);
            if((v.Other??v.Companion?.Pose) is {} other && V.DistanceSquared(self.Feet,mirror.Other.Feet) is >.3f and <1024f){
                if(partner==null){
                    partner=CompanionModel(folder,server!=null,otherTool);
                    landscape.View.Children.Add(partner.Root);
                }
                otherTool.Equip(other.Held,other.Fitting?.Head??Tile.Air,other.Fitting?.Hilt??default);
                if(v.OtherImpact is {} swing && swing!=drawn?.OtherImpact && swing.Weapon==other.Held)
                    otherTool.Start(swing.Duration);
                if(v.Guide?.Swinging==true && drawn?.Guide?.Swinging!=true)otherTool.Start();
                otherTool.Tick(ms,false);
                partner.Update(mirror.Other,otherTool,ms,[],false,PartnerLoad(other),v.Companion?.Garden);
            }else if(partner!=null){
                landscape.View.Children.Remove(partner.Root);partner=null;
            }
            if(partner?.Muzzle is {} muzzle && v.OtherImpact is {Weapon:Tile.MatterSpewer} shot &&
                v.Tick-shot.Tick<260)
                landscape.Stream(muzzle,otherTool.Tip,new(shot.X,shot.Y,shot.Z),v.Tick*.001f,
                    1-(v.Tick-shot.Tick)/260f,partner:true);
            else landscape.ClearPartnerStream();
            heading.Text=(server==null?"Guest":"Host")+(client?.IsLan==true || server?.LanInvitation!=null?"  ·  LAN":"")+
                "   ·   "+CompanyStatus(v)+"   ·   Esc   Menu";
            if(v.Outing is {} outing)heading.Text+="\n"+OutingText(outing,controls["talk"]);
            if(v.BuildNote is {} note)Hint(note);
            var aim=mirror.Land.Animals.Aim(mirror.Land,self.Eye(),self.Direction(),Wildlife.WeaponReach(v.Self.Held)).Target;
            target.Text=v.Tick<hintUntil?hint:
                v.Self.Held==Tile.ChestTrolley?(v.Self.Fitting?.Head==Tile.Chest?"RMB set down chest":"RMB lift chest"):
                v.Capture is {} pick?CaptureHint(pick,v.Target):
                v.Guide is {Draft:true}?"":v.Guide is {} guide?SharedGuideHint(v,guide):
                v.Self.Held==Tile.WateringCan && v.Companion is {Waiting:false} gardener &&
                    (gardener.Garden!=null || v.Target is {} bed && v.At(bed) is {} crop && GardenHelp.CanAim(crop))?
                    GardenHint(controls["sneak"],gardener.Garden,gardener.Water):
                v.Speaker is {} who && v.Residents.FirstOrDefault(r=>r.Id==who) is {} peer?
                controls["talk"]+"   Talk to "+Valley.TownNames[peer.Look%16]:
                v.Companion is {InReach:true} friend?controls["talk"]+"   "+CompanionName+"   ·   "+(friend.Waiting?"Follow me":"Wait here"):
                aim!=null?aim.Form.Name+"   "+(aim.Owner>=0?"Tame":aim.Health+" / "+aim.Form.Health):
                v.Conveyor is {} conveyor?BeltHint(conveyor,v.Self.Held):
                v.Rail is {} rail?RailHelp(rail,v.Self.Held):
                v.Self.Held==Tile.BuilderHammer?WheelHelp("Shift + RMB structures and rail plans"):
                v.Site is {} site?site.Phase==null?"Right-click   Deploy "+VillagePlan.Names[site.Plan.Design]:
                    "Right-click   "+VillagePlan.Names[site.Plan.Design]+"   ·   "+site.Phase:
                self.AimedDrop(mirror.Land) is {} drop?$"{Label(drop.Part.Item)} × {drop.Count}":
                v.Wheel is {Extend:false} wheel?WheelHelp(wheel.Hint):
                v.Storage!=null?"Right-click   Open storage":v.Target is {} pos && v.At(pos) is {} tile?Label(tile):
                v.Self.Held==Tile.Air?"Empty hand":Label(v.Self.Held);
            int food=(int)Math.Ceiling(v.Food);
            if(drawn==null || v.Health!=drawn.Health || v.Breath!=drawn.Breath || food!=Math.Ceiling(drawn.Food)){
                meters.Children.Clear();
                meters.Children.Add(Ring("Health",0,v.Health+"/"+v.MaxHealth,v.Health/(double)v.MaxHealth,"6CCF54",true));
                meters.Children.Add(Ring("Hunger",1,food+"/"+ExplorerState.Full,food/(double)ExplorerState.Full,"F8BA37",true));
                if(v.Breath<10)meters.Children.Add(Ring("Breath",0,v.Breath+"s",v.Breath/10d,"52DBEB",true));
            }
            if(drawn==null || v.Selected!=drawn.Selected || !v.Bar.SequenceEqual(drawn.Bar) ||
                !v.Tools.AsSpan().SequenceEqual(drawn.Tools) ||
                !v.BarCounts.SequenceEqual(drawn.BarCounts)){
                belt.Children.Clear();
                for(int i=0;i<v.Bar.Length;i++){
                    var item=v.Bar[i];
                    var tool=v.Tools?.FirstOrDefault(t=>t.Item==item);
                    belt.Children.Add(BeltSlot(i,i==v.Selected,item==Tile.Air?null:SharedItem(item,50,tool),v.BarCounts[i]));
                }
                belt.Children.Add(BeltSlot(v.Bar.Length,v.Selected==v.Bar.Length,null,0));
            }
            drawn=v;
        }
        internal int Drilling=>landscape?.Drilling??0;
        internal bool MatterVisible=>landscape?.StreamingMatter==true;
        internal bool PartnerPulse=>landscape?.PartnerStreaming==true;
        internal int Falling=>landscape?.FallingModels??0;
        internal BlockDesign? ShapeAt(Cell at)=>mirror?.Land.DesignAt(at);
        internal Valley? DisplayLand=>mirror?.Land;
        internal IReadOnlyCollection<Valley.Route> DisplayTracks=>mirror!.Tracks;
        internal V? RailCar(Valley.Route line,int index)=>landscape!.RailCar(line,index);
        internal bool RailLamp(Valley.Route line,Valley.RailLight light)=>landscape!.RailLamp(line,light);
        internal double? RotorDegrees(Cell at)=>landscape?.RotorDegrees(at);
        internal void FinishStream(){while(landscape!.Streaming)landscape.StreamNext();}
    }
}
