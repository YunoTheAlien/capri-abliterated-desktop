using System;
using System.Drawing;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal sealed partial class DiveSession
    {
        private readonly DiveTraveller[] neighbours = { new DiveTraveller(), new DiveTraveller(), new DiveTraveller(),
            new DiveTraveller(), new DiveTraveller() };
        private static readonly int[][] Styles = {
            new[] { 1,1,1,0,0,0,3,1,0 }, new[] { 0,0,3,4,1,1,1,2,3 },
            new[] { 1,3,1,2,3,3,2,0,1 }, new[] { 0,2,2,3,2,2,0,1,0 }, new[] { 0,1,0,5,3,3,2,2,2 }
        };
        internal void Resident(Graphics g, int i, int x, int y, int height)
        {
            neighbours[i].Draw(g, Styles[i], 2, 0, x, y, height);
        }
    }

    internal sealed partial class Companion
    {
        internal sealed partial class DiveWindow
        {
            private bool journal;
            private int lot;
            private void OpenJournal(int i)
            {
                lot = i;
                journal = true;
                messageUntil = 0;
            }

            private void TownKey(Keys key)
            {
                if (journal)
                {
                    if (key == Keys.J) { Cancel(); return; }
                    int step = key == Keys.Up || key == Keys.W ? -1 : key == Keys.Down || key == Keys.S ? 1 : 0;
                    if (step != 0) { OpenJournal((lot + step + 5) % 5); return; }
                    if (key != Keys.Enter && key != Keys.F) return;
                    if (world.Open(lot)) world.TakeRequest(lot);
                    else if (world.Adjacent(world.S.Lots[lot]))
                    {
                        world.BuildSite(lot);
                        if (world.Open(lot)) journal = false;
                    }
                    else world.Message = "Stand beside the building to help";
                }
                else
                {
                    if (key == Keys.I) { OpenBasket(); return; }
                    if (key == Keys.D5 || key == Keys.Enter || key == Keys.F) world.TakeRequest(world.Shop);
                    else if (key == Keys.D2) world.Trade(true);
                    else if (key == Keys.D1 || key == Keys.D3 || key == Keys.D4)
                        world.Trade(false, key == Keys.D1 ? 0 : key == Keys.D3 ? 1 : 2);
                    else return;
                }
                ShowMessage();
                SaveTown();
            }

            private void TownClick(int x, int y)
            {
                if (x >= 182 && x < 300 && y >= -166 && y < -128) { Cancel(); return; }
                if (x < -298 || x > 298) return;
                if (journal && x < -84 && y >= -111 && y < 149) OpenJournal((y+111)/52);
                else if (x >= -67 && y >= 73 && y < 115) TownKey(Keys.Enter);
                else if (!journal && x < -84 && y >= -111 && y < 149)
                {
                    Keys[] rows = { Keys.D1, Keys.D3, Keys.D4, Keys.D2, Keys.I };
                    TownKey(rows[(y+111)/52]);
                }
            }

            private void TownPanel(Graphics g)
            {
                int i = journal ? lot : world.Shop;
                DiveNeighbour person = s.Town[i];
                string title = journal ? "Lantern Lane" : DiveWorld.Areas[world.Level];
                TextAt(g, title, Neon.White, -296,-168,230,43,24,false);
                TextAt(g, s.Coins + " coins", Neon.Amber, 38,-166,112,38,17);
                PanelAt(g, Neon.Deep, 182,-166,116,38);
                TextAt(g, "Esc   Close", Neon.Cyan, 182,-166,116,38);
                for (int row = 0; row < 5; row++)
                {
                    int y = -111 + 52*row;
                    string top, bottom;
                    if (journal)
                    {
                        top = DiveWorld.Areas[7+row];
                        bottom = world.StageName(row);
                        if (s.Town[row].Accepted) bottom += "   •   Deliver";
                    }
                    else if (row < 3)
                    {
                        DiveOffer offer = DiveWorld.Stockrooms[i][row];
                        top = (row == 0 ? 1 : row+2) + "    " + offer.Label;
                        bottom = offer.Price + " coins";
                        if (row == 2) bottom += "   •   " + (person.Done-person.Specials) + " in stock";
                    }
                    else
                    {
                        top = row == 3 ? "2    Sell " + DiveWorld.Food[s.Crop] : "I    Choose crop";
                        bottom = row == 3 ? "+3 coins" : world.Count(s.Crop) + " in bag";
                    }
                    PanelAt(g, journal && row == i ? Neon.Rule : Neon.Field,-298,y,214,48);
                    TextAt(g, top, Neon.White,-283,y+2,188,23,16,false);
                    TextAt(g, bottom, Neon.Cyan,-283,y+24,188,21,14,false);
                }
                session.Resident(g,i,-31,-36,80);
                TextAt(g,DiveWorld.NamesInTown[i],Neon.White,12,-109,275,36,21,false);
                TextAt(g,DiveWorld.Directions[i],Neon.SheetDim,12,-73,288,30,14,false);
                string line, need, reward, action;
                if (world.Open(i))
                {
                    DiveOrder request = world.Request(i);
                    line = request.Line;
                    need = DiveWorld.NameOf(request.Item) + "   " + world.Held(request.Item) + "/" + request.Count +
                        "      •      +" + request.Pay + " coins";
                    reward = person.Done < 3 ? "Gift after 3 deliveries   •   " + DiveWorld.NameOf(DiveWorld.Prizes[i]) +
                        "   " + person.Done + "/3" : person.Done + " deliveries   •   Each restocks a special";
                    action = person.Accepted ? "Deliver at counter" : "Accept request";
                }
                else
                {
                    int stage = world.Stage(i);
                    line = DiveWorld.Invitations[i];
                    need = "Construction   •   " + person.Paid + "/" + DiveWorld.TotalCost(i) + " supplied";
                    if (stage < 3)
                    {
                        string part = DiveWorld.BuildingParts[stage];
                        reward = world.StageName(i) + "   •   " + world.Remaining(i) + " " + DiveWorld.NameOf(part) + " left";
                        action = "Contribute   •   " + world.Held(part) + " in bag";
                    }
                    else { reward = "Ready to move in"; action = world.StageName(i); }
                }
                TextAt(g,line,Neon.White,-68,-32,366,32);
                TextAt(g,need,Neon.Amber,-68,1,366,30,17);
                TextAt(g,reward,Neon.SheetDim,-68,32,366,30,14);
                PanelAt(g,Neon.Deep,-67,73,365,42);
                TextAt(g,(journal ? "Enter    " : "5    ") + action,Neon.Cyan,-67,73,365,42,16);
                string help = journal ? "↑ ↓   Select a place" : "Complete a request to stock a special";
                TextAt(g,tick < messageUntil ? world.Message : help,Neon.Amber,-80,121,388,41,14);
            }
        }
    }
}
