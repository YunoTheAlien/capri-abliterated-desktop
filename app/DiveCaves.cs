using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;

namespace CapriDesktop
{
    internal sealed partial class DiveWorld
    {
        // # walls, w pool, = track, U/D stairs, @ slime, s stone, o ore, b supply chest.
        // Other letters mark solid landmarks. Only changing objects live in the save.
        private static readonly string[][] Caverns = {
            new[] {
                "###########################",
                "###m...s.#######..s.#######",
                "##.b.s....m####..o..l#D#.##",
                "#..s...@...###....p......##",
                "#.....##...........##...m##",
                "##..o.##..s...@..#####...##",
                "##...@.....mwwwwm..##..s.##",
                "###.......wwwwwwww......###",
                "####m...wwwwwwwwwww...@.###",
                "###...s.wwwwwwwwwww....####",
                "##..##..wwwwwwwwwwm..o..###",
                "##..o.....mwwwwww......s.##",
                "#.....m......wwm...##....##",
                "#..s..###.......s..###..###",
                "##...######.s.....m########",
                "##########U#....lo..#######",
                "##########.........########",
                "###########.....###########",
                "###########################"
            },
            new[] {
                "###########################",
                "######...s.###...o...######",
                "###.s...o...#...s...l#D####",
                "##......................###",
                "##==t==##...@..###=t====###",
                "###...###.....####...s.####",
                "##...s####...######...#####",
                "##...####....#.bv##.....###",
                "###......l..##...s#..o..###",
                "##.===t=============t==..##",
                "##...@...##.............###",
                "###.....####..##..s...#####",
                "####..o..##...##...@..#####",
                "##....s.....s..#v......####",
                "#####..l.@....##...o..#####",
                "###U#.#####..####....######",
                "##....######....s...#######",
                "###.s.#######......########",
                "###########################"
            },
            new[] {
                "###########################",
                "##########....#####...#####",
                "#####...#..o...###..o.b.###",
                "####..s...v..@......c...###",
                "###..@...###...###.....####",
                "##..o..####.....###..s.####",
                "##.....###...c...##...#####",
                "###.....v..ccccc.....v#####",
                "####..s...cccccvc...@...###",
                "####..##...ccccc..s...o..##",
                "###..###.....c....###....##",
                "##....##..s.....v####...###",
                "#..s......##...###.....####",
                "##...v..####...##....######",
                "#####.###.o..s..#..s.######",
                "###U#.l........@....#######",
                "##......s..........########",
                "####..#####...#############",
                "###########################"
            }
        };

        internal const int GlowExit=42117;

        // Preserve the return address even if the player moved the street entrance.
        private void UpgradeGlowExit()
        {
            int landing;
            if (S.Travel.TryGetValue(42320,out landing))
            {
                S.Travel.Remove(42320);
                Remove(42320);
                Portal(GlowExit,"up",landing);
                foreach (int p in new List<int>(S.Travel.Keys))
                    if (Kind(p)=="mouth") S.Travel[p]=GlowExit+100;
            }
        }

        // Relocate only travellers standing on the retired deck or newly solid rock.
        private int DryApproach(int p,int other)
        {
            int z=Z(p);
            if (z==3)
            {
                if ((X(p)!=36 && X(p)!=37) || (Y(p)!=40 && Y(p)!=41) || !Water(X(p),Y(p))) return p;
            }
            else if (z<4 || z>6 || Walkable(p)) return p;
            int best=0;
            Rectangle b=Bounds(z);
            for (int y=b.Top;y<b.Bottom;y++)
                for (int x=b.Left;x<b.Right;x++)
                {
                    int q=Cell(z,x,y);
                    if (q!=other && Free(q) && !S.Monsters.ContainsKey(q) &&
                        (best==0 || Distance(p,q)<Distance(p,best))) best=q;
                }
            return best==0 ? p : best;
        }

        internal static char Terrain(int p)
        {
            int z = Z(p);
            if (z < 4 || z > 6) return '.';
            Rectangle b = Bounds(z);
            return b.Contains(X(p),Y(p)) ? Caverns[z-4][Y(p)-b.Top][X(p)-b.Left] : '#';
        }

        private static bool Walkable(int p)
        {
            return ".@=so".IndexOf(Terrain(p)) >= 0;
        }

        private void ShapeCaves(bool upgrade)
        {
            for (int z = 4; z <= 6; z++)
            {
                Queue<int> slimes = new Queue<int>();
                Queue<long> stone = new Queue<long>(), ore = new Queue<long>();
                if (upgrade)
                {
                    foreach (int p in new List<int>(S.Monsters.Keys))
                        if (Z(p) == z)
                        {
                            slimes.Enqueue(S.Monsters[p]);
                            S.Monsters.Remove(p);
                        }
                    foreach (int p in new List<int>(S.Pieces.Keys))
                        if (Z(p) == z && !S.Travel.ContainsKey(p))
                        {
                            string kind = S.Pieces[p];
                            if (S.Due.ContainsKey(p)) (kind == "spent-ore" ? ore : stone).Enqueue(S.Due[p]);
                            Remove(p);
                        }
                    if (z==4) UpgradeGlowExit();
                }
                Rectangle b = Bounds(z);
                for (int y = b.Top; y < b.Bottom; y++)
                    for (int x = b.Left; x < b.Right; x++)
                    {
                        int p = Cell(z,x,y);
                        char tile = Terrain(p);
                        if (tile == 's' || tile == 'o')
                        {
                            string kind = tile == 's' ? "stone" : "ore";
                            Queue<long> times = tile == 's' ? stone : ore;
                            if (times.Count > 0) { S.Due[p] = times.Dequeue(); kind = "spent-" + kind; }
                            Put(p,kind);
                        }
                        if (tile == 'b') Put(p,"supplies");
                        if (tile == '@' && (!upgrade || slimes.Count > 0))
                            S.Monsters[p] = upgrade ? slimes.Dequeue() : z - 2;
                        if ((tile == 'U' || tile == 'D') && !S.Travel.ContainsKey(p))
                            throw new InvalidDataException("Cave stair missing");
                    }
            }
            if (upgrade && Cave)
            {
                int at = S.Player;
                if (!Free(at) || S.Monsters.ContainsKey(at)) at = Level == 4 ? GlowExit+100 : Cell(Level,10,22);
                Visit(at);
            }
            Dirty = true;
        }

        private bool StairApproach(int p)
        {
            int z = Z(p);
            return Distance(p,z == 4 ? GlowExit+100 : Cell(z,10,22)) <= 2 ||
                (z < 6 && Distance(p,Cell(z,29,9)) <= 2);
        }

        // Keep remaining health and cleared enemies, but never resume a blockade at the exit.
        private void SetSlimesBack(int landing)
        {
            int z = Z(landing);
            Queue<int> health = new Queue<int>();
            foreach (int at in new List<int>(S.Monsters.Keys))
                if (Z(at) == z)
                {
                    health.Enqueue(S.Monsters[at]);
                    S.Monsters.Remove(at);
                }
            Rectangle b = Bounds(z);
            // Prefer the four authored nests. A mid-floor reload can occupy one of them.
            for (int pass = 0; pass < 2 && health.Count > 0; pass++)
                for (int y = b.Top; y < b.Bottom && health.Count > 0; y++)
                    for (int x = b.Left; x < b.Right && health.Count > 0; x++)
                    {
                        int p = Cell(z,x,y);
                        if ((pass == 0 && Terrain(p) != '@') || Distance(p,landing) < 5 ||
                            !Free(p) || StairApproach(p) || S.Monsters.ContainsKey(p) || p == S.Her) continue;
                        S.Monsters[p] = health.Dequeue();
                    }
        }

        private void Supplies(int p)
        {
            S.Pieces[p] = "empty-cache";
            LearnPattern(Level);
            int floor = Level - 4;
            string item = new[] { "planks", "iron_ingot", "gear" }[floor];
            int count = 3 - floor;
            Give(item,count);
            S.Coins += 5;
            Message = "Found " + count + " " + NameOf(item) + "   •   +5 coins";
            if (floor>0) Message+="    •    "+Relics[Level-3]+" pattern for Lee";
            Revision++;
            Dirty = true;
        }

        // Use the same walkable cells as the player. A narrow corner can lead away from the
        // player for a step, and a solid wall breaks the pulse and the slimes' detection range.
        private Dictionary<int,int> CaveDistances(int limit,int start=0,int facing=-1)
        {
            Dictionary<int,int> distance = new Dictionary<int,int>();
            Queue<int> queue = new Queue<int>();
            if (start==0) start=S.Player;
            queue.Enqueue(start);
            distance[start]=0;
            while (queue.Count > 0)
            {
                int p = queue.Dequeue(), d = distance[p] + 1;
                if (d > limit) continue;
                foreach (int step in Steps)
                {
                    int next = p + step;
                    // Only player weapons use a forward cone. Keep chase and
                    // companion searches unrestricted. A wall blocks the cast.
                    if (facing>=0)
                    {
                        int dx=X(next)-X(start), dy=Y(next)-Y(start);
                        int ahead=facing==0 ? -dy : facing==1 ? dx : facing==2 ? dy : -dx;
                        if (ahead<=0 || ahead<Math.Abs((facing&1)==0 ? dx : dy)) continue;
                    }
                    if (distance.ContainsKey(next) || !Free(next)) continue;
                    distance[next] = d;
                    queue.Enqueue(next);
                }
            }
            return distance;
        }
    }
}
