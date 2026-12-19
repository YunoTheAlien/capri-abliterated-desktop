using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace CapriDesktop
{
    internal sealed partial class Companion
    {
        internal sealed partial class DiveWindow
        {
            private const int Stroke = 280;
            private float Phase { get { return (workTime%Stroke)/(float)Stroke; } }
            internal bool Reaching { get { return Phase>=.32f && Phase<.91f; } }
            private static int ToolIndex(string kind) { return kind=="shrub" ? 6 : DiveWorld.Tree(kind) ? 4 : 5; }
            private int gathering, workTime, strokes;
            internal bool Gathering { get { return gathering!=0; } }
            internal bool BuildingNow { get { return building; } }
            private string resource;

            private void Gather(int at, string kind)
            {
                resource = kind;
                gathering = at;
                workTime = messageUntil = 0;
                strokes = kind=="shrub" ? 1 : world.Held(DiveWorld.Tree(kind) ? "stone_hatchet" : "stone_pick") > 0 ? 2 : 3;
                for(int i=0;i<4;i++)
                    if (world.At(s.Player+DiveWorld.Steps[i])==at) { s.Facing=i; break; }
                world.Dirty = true;
            }

            private void GatherFrame(int elapsed)
            {
                if (gathering == 0) return;
                if (!world.Adjacent(gathering) || world.Kind(gathering) != resource) { gathering = 0; return; }
                if (world.StepLeft > 0) return;
                workTime += elapsed;
                if (workTime < strokes * Stroke) return;
                world.Use(gathering);
                gathering = 0;
                ShowMessage();
            }

            private string RegrowthHint()
            {
                int at = hovered;
                if (at == 0 || DiveWorld.Z(at) != world.Level || !world.Kind(at).StartsWith("spent-"))
                {
                    at = s.Player;
                    if (!world.Kind(at).StartsWith("spent-"))
                        foreach (int step in DiveWorld.Steps)
                            if (world.Kind(s.Player + step).StartsWith("spent-")) { at = s.Player + step; break; }
                }
                long due;
                if (!s.Due.TryGetValue(at, out due) || !world.Kind(at).StartsWith("spent-")) return "";
                string name = world.Kind(at) == "spent-tree" ? "Tree" : world.Kind(at) == "spent-ore" ? "Ore" : "Stone";
                long seconds = due - DiveWorld.Now;
                return seconds > 0 ? name + " returns in " + seconds + "s" : name + " returns when clear";
            }

            private int ActionTarget()
            {
                if (!world.Cave) return world.Nearby();
                int ahead=s.Player+DiveWorld.Steps[s.Facing];
                // Keep a fight pointed forward. A rock behind the player
                // must never turn a swing into a mining job.
                if (s.Monsters.ContainsKey(ahead)) return 0;
                int at=world.Nearby();
                if (at==0 || at==ahead || at==world.At(ahead) || s.Travel.ContainsKey(at)) return at;
                return world.ChatTarget(at)>=0 ? at : 0;
            }

            private string ActionWord(int at)
            {
                if (world.Crossing) return world.Level==3 ? "Visit" : world.Boarding ? "Board" : "Return";
                if (world.FishingDock>=0) return world.CastTicks==0 ? "Fish" : "Reel";
                if (at==0) return world.Cave ? (world.Wand ? "Cast" : "Swing") : "";
                if (world.SpeakerAt(at)>=0) return world.ChatTarget(at)>=0 ? "Talk" : "View";
                if (s.Travel.ContainsKey(at)) return world.Level==3 ? "Visit" : world.Doorway(at) ? "Exit" : "Enter";
                string kind=world.Kind(at);
                if (world.IsTap(at)) return world.TapAction;
                if (DiveWorld.Tree(kind)) return "Chop";
                if (kind=="stone" || kind=="ore") return "Mine";
                if (kind=="shrub") return "Cut";
                if (kind=="neoni-grow-bed-empty") return "Plant";
                if (kind=="neoni-grow-bed-seedlings") return s.Watered.ContainsKey(at) ? "Check" : "Water";
                if (kind=="neoni-grow-bed-mature") return "Harvest";
                if (DiveWorld.Seat(kind)) return world.Seated==0 ? "Sit" : "Stand";
                if (DiveWorld.IsCounter(at)) return "Trade";
                if (DiveWorld.Station(kind)>=0) return "Craft";
                if (DiveWorld.Light(kind)) return s.Lights.ContainsKey(at) ? "Off" : "On";
                if (DiveWorld.IsBed(kind)) return world.Level<=2 ? "Rest" : "Check";
                if (kind=="site") return "Build";
                if (kind=="well") return "Drink";
                if (kind==DiveWorld.TownBoard || kind=="guidepost" || kind=="cart") return "Read";
                if (DiveWorld.FarmPickup(kind) && world.ProduceReady>0) return "Collect";
                return "Open";
            }

            private void InteractionHint(Graphics g,int cell)
            {
                if (Busy || building || Gathering || adopting>=0 || world.Swing>0 || world.StepLeft>0) return;
                string word=ActionWord(ActionTarget());
                if (word.Length==0) return;
                int x=origin.X+DiveWorld.X(s.Player)*cell+cell/2;
                int y=origin.Y+(DiveWorld.Y(s.Player)+1)*cell;
                int w=44+8*word.Length;
                int left=x+cell/2+w<Body.Width ? x+cell/2 : Math.Max(2,x-cell/2-w);
                int top=Math.Max(TopBar+2,Math.Min(Body.Height-BottomBar-29,y-cell-12));
                PanelAt(g,Color.FromArgb(227,17,31,35),left,top,w,26);
                PanelAt(g,Neon.Amber,left+3,top+3,20,20);
                TextAt(g,"F",Neon.Ground,left+3,top+3,20,20,15);
                TextAt(g,word,Neon.White,left+24,top,w-24,26,16);
            }

            private void DrawGather(Graphics g, int cell)
            {
                if (gathering == 0 || world.StepLeft > 0) return;
                int contact=s.Player+DiveWorld.Steps[s.Facing];
                int x = origin.X + DiveWorld.X(contact)*cell + cell/2;
                int y = origin.Y + DiveWorld.Y(contact)*cell + cell/2;
                bool tree = DiveWorld.Tree(resource);
                int top = Math.Max(TopBar+3,y - (tree ? 2*cell : cell*3/4) - 34);
                int left = Math.Max(3,Math.Min(x-60,Body.Width-123));
                left+=29;
                PanelAt(g,Neon.Ground,left,top+17,62,9);
                PanelAt(g,Neon.Hover,left+2,top+19,58,5);
                PanelAt(g,Neon.Amber,left+2,top+19,58*(strokes*Stroke-workTime)/(strokes*Stroke),5);

            }

            internal void WorkTool(Graphics g,int x,int y,int cell)
            {
                int face=s.Facing, side=face>=2 ? -1 : 1;
                Point hand=DiveSession.GripOffset(face,cell,Reaching);
                float phase=Phase;
                // Raise, drive through contact, then recover on the same beat
                // that spends a stroke. Keep the head on the cutting side.
                float t=phase<.32f ? 0 : phase<.72f ? (phase-.32f)/.4f : (1-phase)/.28f;
                float drive=t*t*(3-2*t);
                float angle=face*90-side*(82-101*drive);
                float length=cell*(face==0 ? .86f : face==2 ? 1.02f : .78f);
                session.HandTool(g,ToolIndex(resource),x+hand.X,y+hand.Y,angle,length,side);
                if (phase<.69f) return;
                float u=(phase-.69f)/.31f;
                int contact=s.Player+DiveWorld.Steps[face];
                int cx=DiveWorld.X(contact)*cell+cell/2;
                int cy=DiveWorld.Y(contact)*cell+cell/2;
                Color chip=resource=="shrub" ? Color.YellowGreen : DiveWorld.Tree(resource) ? Color.Wheat : Color.Silver;
                for (int i=-2;i<=2;i++)
                    DiveSession.Box(g,chip,cx+(int)(i*u*cell*.24),cy-(int)(Math.Sin(u*Math.PI)*cell*.32)+i*i,Math.Max(2,cell/15),Math.Max(1,cell/22));
            }
        }
    }
}
