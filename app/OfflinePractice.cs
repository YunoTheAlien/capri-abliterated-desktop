using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;

namespace CapriDesktop
{
    internal sealed partial class OfflineGame
    {
        private bool warmup;

        private static string Basics(string title)
        {
            const string common = "Identify the active panel, controlled unit and objective first. Read hints and bindings. Test one small action, compare before and after, and stop on ambiguous results. ";
            if (title == "Factorio") return common + "Inventory stores stacks. The quickbar can be a shortcut. Hover for names. Separate fuel, recipe input, processing time and output. A recipe icon is not stock. Check the destination stack. Crafting and placing are separate. Close inspected panels before movement. Leave a path for the player and belts.";
            if (title == "StarCraft II") return common + "The camera can move separately from selected units. Check selection, command card, resources, supply, prerequisites and queues. Scout before engaging and keep a retreat path. Check build footprints and leave an exit for produced units.";
            return common + "Explore in short legs. Keep a way back. Compare nearby threats, shield, health, reach, ammunition and recovery between attacks. Disengage early if outnumbered. A swing or disappearing target alone proves no kill. In a building task check footprint, connections, costs and walkable gaps.";
        }

        // Reading the whole world at native resolution can drop both panel headers.
        private static void PanelWords(Bitmap frame, List<ReadWord> words)
        {
            Rectangle area = new Rectangle(frame.Width / 6, frame.Height / 9, frame.Width * 2 / 3, frame.Height * 7 / 9);
            using (var panel = frame.Clone(area, frame.PixelFormat))
                foreach (var item in Ocr.Phrases(panel, 2, 1600))
                {
                    item.Box.Offset(area.Location);
                    if (!words.Any(w => Label(w) == Label(item) && w.Box.IntersectsWith(item.Box))) words.Add(item);
                }
        }

        private static bool TechTree(Screen s)
        {
            return !Unsafe(s) && !Defeat(s) && Has(s, @"\blist of technologies\b") &&
                Has(s, @"\bshow only essential technologies\b") && Has(s, @"\b(start research|effects)\b");
        }

        private bool ReadTechnology(Screen panel)
        {
            if (!TechTree(panel) || !TechTree(ReadNow())) return false;
            SlotNote("Research requirement", string.Join(" / ", panel.Items.Select(Label).Where(x => Regex.IsMatch(x, @"\(available\)|^craft \d+|\[item:"))));
            MapKey("e", 100, "Close verified technology tree without starting research");
            var check = ReadNow();
            Log("panel-exit", new { closed = !TechTree(check), observed = check.Text });
            return !TechTree(check);
        }

        private bool PanelKnown(Screen s)
        {
            return !Menu(s) && !Unsafe(s) && !Defeat(s) && !MapOpen(s) && (FurnacePanel(s) ^ Character(s));
        }

        private bool BagBinding()
        {
            string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Factorio\config\config.ini");
            if (!File.Exists(path)) return false;
            var rows = File.ReadLines(path).Where(x => Regex.IsMatch(x, @"^;?\s*(open-character-gui|confirm-gui)=")).ToArray();
            return rows.Any(x => x.Contains("open-character-gui=")) && rows.Any(x => x.Contains("confirm-gui=")) &&
                rows.All(x => x.TrimEnd().EndsWith("=E", StringComparison.OrdinalIgnoreCase));
        }

        private void SlotNote(string role, string evidence)
        {
            string note = role + " | " + Short(evidence, 350);
            string file = FileAt("slots.txt");
            if (!File.Exists(file) || !File.ReadLines(file).Contains(note)) File.AppendAllText(file, note + "\n", Utf8);
            Log("slot", new { role, evidence });
        }

        private bool SamePanel(Screen first, Screen next)
        {
            if (!PanelKnown(first) || !PanelKnown(next) || Character(first) != Character(next) ||
                first.Width != next.Width || first.Height != next.Height) return false;
            string label = Character(first) ? "crafting" : "stone furnace";
            var a = first.Items.First(x => Label(x) == label).Box;
            var b = next.Items.First(x => Label(x) == label).Box;
            return Math.Abs(a.X-b.X) + Math.Abs(a.Y-b.Y) <= 6;
        }

        private bool LeavePanel(Screen first)
        {
            if (!BagBinding() || !SamePanel(first, ReadNow())) return false;
            MapKey("e", 100, "Close verified " + (Character(first) ? "crafting" : "stone furnace") + " panel");
            Screen a = ReadNow(), b = ReadNow();
            bool closed = FactoryFloor(a) && FactoryFloor(b);
            Log("panel-exit", new { closed, observed = b.Text });
            if (closed) SlotNote("Return to world", "E closed " + (Character(first) ? "crafting" : "stone furnace") + " on two checks");
            return closed;
        }

        private void StudySlot(Screen panel, Point slot, string role)
        {
            bool ignore;
            Screen hint = Hover(slot, 630, out ignore);
            if (!SamePanel(panel, hint)) throw new InvalidOperationException("Workshop changed during inspection");
            var added = hint.Items.Where(i => !panel.Items.Any(o => Label(o) == Label(i)) &&
                i.Box.Left >= slot.X - 30 && i.Box.Left < slot.X + 440 && i.Box.Top > slot.Y - 120 && i.Box.Top < slot.Y + 315)
                .Select(Label).Where(x => Regex.IsMatch(x, "[a-z]{3}")).Distinct().Take(5).ToArray();
            if (added.Length > 0) SlotNote(role + " hover", string.Join(" / ", added));
            else Log("unconfirmed", new { role, issue = "No distinct tooltip" });
        }

        private void InspectMachine(Screen panel)
        {
            var title = panel.Items.First(x => Label(x) == "stone furnace").Box;
            Point output = FurnaceSlot(panel, 0, true);
            double pitch = (output.X - title.Left) / 20.65;
            var input = new Point(title.Left + (int)(pitch * 11.6), output.Y);
            SlotNote("Stone furnace status", string.Join(" / ", panel.Items.Select(Label).Where(x => Regex.IsMatch(x, @"^(no ingredients|no fuel|iron plate|working)$"))));
            if (File.Exists(skillFile) && File.ReadLines(skillFile).Any(line => line.Contains("Iron plate at output") && line.Contains("seen twice") && line.Contains("iron ore") && line.Contains("coal")))
                SlotNote("Previous verified smelt", "Stone furnace takes iron ore as input and coal as fuel. Collect iron plate at output. A missing ingredient needs restocking, not another output click.");
            StudySlot(panel, input, "Furnace input");
            StudySlot(panel, new Point(input.X, input.Y + (int)(1.5 * pitch)), "Furnace fuel");
            StudySlot(panel, output, "Furnace output");
            for (int i = 0; i < 3; i++) StudySlot(panel, FurnaceSlot(panel,i,false), "Character column " + (i+1));
        }

        private void StudyCrafting(Screen panel)
        {
            var bag = panel.Items.First(x => Label(x) == "character").Box;
            var book = panel.Items.First(x => Label(x) == "crafting").Box;
            double pitch = (book.Left - bag.Left) / 11.0;
            if (pitch < 20 || pitch > 120 || Math.Abs(book.Top - bag.Top) > pitch / 2) return;
            Log("layout", new { bag = bag.ToString(), book = book.ToString(), pitch });
            for (int i = 0; i < 4; i++)
                StudySlot(panel, new Point(book.Left + (int)((0.8 + i * 2) * pitch), book.Top + (int)(1.5 * pitch)), "Crafting tab " + (i+1));
            for (int i = 0; i < 4; i++)
                StudySlot(panel, new Point(book.Left + (int)((0.55 + i) * pitch), book.Top + (int)(3.1 * pitch)), "Recipe column " + (i+1));
        }

        private bool FactoryFloor(Screen s)
        {
            if (Unsafe(s) || Menu(s) || Defeat(s) || MapOpen(s) || Character(s) || FurnacePanel(s) ||
                Has(s, @"\b(inventory|character|welcome to|technologies|equipment|cutscene|crafting|recipe|objectives|research finished|paused)\b")) return false;
            if (World(s)) return true;
            // A resource hover can replace the research caption. Also require the
            // quickbar's vertical green, blue and red shortcuts on the live HUD.
            using (var stream = new MemoryStream(s.Jpeg))
            using (var b = new Bitmap(stream))
            {
                if (b.Width != 1152 || b.Height < 400) return false;
                int green = 0, blue = 0, red = 0;
                for (int x = 704; x < 726; x++)
                for (int y = b.Height - 114; y < b.Height - 13; y++)
                {
                    Color c = b.GetPixel(x,y);
                    if (y < b.Height - 85 && c.G > 75 && c.G > c.R + 55 && c.G > c.B + 55) green++;
                    if (y >= b.Height - 65 && y < b.Height - 37 && c.B > c.R + 85 && c.B > c.G + 20) blue++;
                    if (y >= b.Height - 40 && c.R > 130 && c.R > c.G + 85 && c.R > c.B + 85) red++;
                }
                return green > 80 && blue > 80 && red > 80;
            }
        }

        private void Workshop()
        {
            var panel = ReadNow();
            if (!BagBinding()) { Log("stalled", "Check inventory binding"); return; }
            if (TechTree(panel) && ReadTechnology(panel)) panel = ReadNow();
            if (FurnacePanel(panel) && SamePanel(panel,ReadNow()))
            {
                InspectMachine(panel);
                if (!LeavePanel(panel)) { Log("stalled", "Furnace exit unconfirmed"); return; }
                panel = ReadNow();
            }
            if (FactoryFloor(panel) && FactoryFloor(ReadNow()))
            {
                MapKey("e", 100, "Read inventory and crafting tabs");
                panel = ReadNow();
            }
            Log("workshop", panel.Text);
            if (!Character(panel) || !SamePanel(panel,ReadNow())) { Log("stalled", new { issue = "Unknown workshop", observed = panel.Text }); return; }
            StudyCrafting(panel);
            if (!LeavePanel(panel)) { Log("stalled", "Crafting exit unconfirmed"); return; }
            Log("finished", "Inventory warmup returned to world");
        }
    }
}
