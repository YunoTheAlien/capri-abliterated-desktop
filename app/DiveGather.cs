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
            private int gathering, workTime, strokes;
            internal bool Gathering { get { return gathering!=0; } }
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

            private void HarvestHint(Graphics g,int cell)
            {
                if (Busy || building || gathering!=0 || world.StepLeft>0 || adopting>=0) return;
                int at=world.Nearby();
                string kind=world.Kind(at);
                string verb=kind=="shrub" ? "Cut" : DiveWorld.Tree(kind) ? "Chop" : kind=="stone" || kind=="ore" ? "Mine" :
                    kind=="neoni-grow-bed-mature" ? "Pick" : null;
                if (verb==null) return;
                int x=origin.X+DiveWorld.X(at)*cell+world.Foot(kind).Width*cell/2;
                int y=origin.Y+DiveWorld.Y(at)*cell;
                int top=Math.Max(TopBar+2,y-(DiveWorld.Tree(kind) ? cell : 0)-24);
                int width=verb=="Pick" ? 62 : 49;
                int left=Math.Max(2,Math.Min(Body.Width-width-2,x-width/2));
                PanelAt(g,Color.FromArgb(198,40,28,22),left,top,width,22);
                TextAt(g,verb=="Pick" ? "(F) Pick" : "(F)",Neon.Amber,left,top,verb=="Pick" ? width : 24,22,15);
                if (verb=="Pick") return;
                GraphicsState saved=g.Save();
                g.SmoothingMode=SmoothingMode.AntiAlias;
                g.TranslateTransform(left+27,top+18);
                g.RotateTransform(-47);
                g.ScaleTransform(.39f,.39f);
                Tool(g,DiveWorld.Tree(kind) || kind=="shrub");
                g.Restore(saved);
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

                // Local coordinates point right, from the traveller's hand to the trunk or rock.
                GraphicsState state = g.Save();
                g.SmoothingMode = SmoothingMode.AntiAlias;
                int dx = DiveWorld.X(contact)-DiveWorld.X(s.Player), dy = DiveWorld.Y(contact)-DiveWorld.Y(s.Player);
                Point hand=DiveSession.GripOffset(s.Facing,cell);
                g.TranslateTransform(x-dx*cell+hand.X,y-dy*cell+hand.Y);
                g.ScaleTransform(cell/64f,cell/64f);
                if (dx < 0) g.ScaleTransform(-1,1);
                else if (dy != 0) g.RotateTransform(90*dy);
                // A north-facing hand is below the centre of its tile.
                // Reach the near edge of the resource in each direction.
                g.ScaleTransform((50-dy*10)/42f,1);
                double phase = workTime % Stroke / (double)Stroke;
                if (workTime > Stroke || phase > .76)
                {
                    float t = (float)((phase + .24) % 1);
                    for (int i=-2; i<=2; i++)
                        DiveSession.Box(g,tree ? Color.Wheat : Neon.Cyan,53+(int)(i*t*23),-3-(int)(Math.Sin(t*Math.PI)*22)+i*i,5,3);
                }
                double travel = phase < .76 ? phase/.76 : (1-phase)/.24;
                g.RotateTransform((float)(-75 + 76*Math.Sin(travel*Math.PI/2)));
                Tool(g,tree || resource=="shrub");
                DiveSession.Oval(g,Color.Bisque,-5,-5,10,10);
                g.Restore(state);
            }

            private static void Tool(Graphics g,bool tree)
            {
                DiveSession.Box(g,Neon.Ground,-6,-4,49,8);
                DiveSession.Box(g,Color.Peru,-4,-2,45,4);
                DiveSession.Box(g,Color.Wheat,0,-2,36,1);
                Point[] head = tree ? new[] { new Point(33,-8),new Point(44,-8),new Point(49,13),new Point(29,13) }
                    : new[] { new Point(30,-16),new Point(43,-7),new Point(44,6),new Point(32,17),new Point(36,4),new Point(36,-6) };
                g.FillPolygon(Brushes.LightSteelBlue,head);
                using (Pen edge = new Pen(Neon.Ground,2)) g.DrawPolygon(edge,head);
                if (tree) g.DrawLine(Pens.White,31,11,47,11);
            }
        }
    }
}
