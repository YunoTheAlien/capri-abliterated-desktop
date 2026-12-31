using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;

namespace DesktopNeon
{
    // One frame as raw BGRA rows, so a detector in another process can take the same call without GDI on both sides.
    internal sealed class SkillsFrame
    {
        internal byte[] Bgra;
        internal int Width, Height, Stride;
        internal long Number;
        internal SkillsClickView ClickView;

        // A successful capture can still be a blank window.
        internal bool HasContent()
        {
            for (int pos = 4, end = Height * Stride; pos < end; pos += 4)
                if (Bgra[pos] != Bgra[0] || Bgra[pos + 1] != Bgra[1] || Bgra[pos + 2] != Bgra[2]) return true;
            return false;
        }
    }

    // Only the identity leaves the capture lock. Invalidating it also
    // cancels older branches if the game returns to the same picture.
    internal sealed class SkillsClickView
    {
        internal volatile bool Changed;
    }

    // Frame in, boxes out, in frame pixels.
    internal interface ISkillsDetector
    {
        string Name { get; }
        List<SkillsSighting> Find(SkillsFrame frame);
    }

    // When GameWatch feeds GameSense once a skills job wants frames faster: by time gone, never by frames counted, so it
    // stays at 10 a second at 30 or 60. The kept frame already goes by time.
    internal sealed class SkillsPace
    {
        private double sensed = double.NegativeInfinity;
        internal const double SenseEvery = 0.1;

        internal bool Sense(double seconds) { if (seconds - sensed < SenseEvery - 0.002) return false; sensed = seconds; return true; }
    }

    // A colour cue uses the same observation and edge rules as other senses. The latch belongs
    // to one node in one brain. Missing frames cannot clear it, only fresh contrary evidence can.
    internal sealed class SkillsCue
    {
        private sealed class State
        {
            internal readonly Dictionary<long, SkillsCue> Nodes = new Dictionary<long, SkillsCue>();
            internal int Tick = -1;
            internal long After;
            internal bool Watching;
            internal List<SkillsCue> Stops;
            internal bool Armed;
            internal double First = double.NaN;
        }

        private static State For(SkillsBrain brain)
        {
            object state;
            if (!brain.Kept.TryGetValue("colour cues", out state)) brain.Kept["colour cues"] = state = new State();
            return (State)state;
        }

        internal static void Resume(SkillsBrain brain)
        {
            SkillsEyes eyes = brain.Host as SkillsEyes;
            if (eyes == null) return;
            State state = For(brain);
            state.After = eyes.Latest;
            state.Armed = false;
            state.First = double.NaN;
        }

        // Native start events queue before senses run. Check a direct colour
        // stop before dispatch, including at the first tick and after resume.
        // Ordinary colour events and indirect branches keep their own logic.
        internal static string CheckStop(SkillsBrain brain, SkillsEyes eyes)
        {
            State state = For(brain);
            if (state.Stops == null)
            {
                state.Stops = new List<SkillsCue>();
                foreach (SkillsPage page in brain.Graph.Pages)
                {
                    if (page.Kind != "state" || !page.Nodes.Exists(n => n.Type == "start") ||
                        !page.Nodes.Exists(n => n.Type == "press" || n.Type == "holdkey" || n.Type == "holdmouse")) continue;
                    foreach (SkillsNode node in page.Nodes)
                    {
                        if (node.Type != "colour") continue;
                        var next = page.Node(page.Next(node.Id, ""));
                        if (next == null || next.Type != "stop") continue;
                        var def = brain.Graph.Catalog.Find(node.Type);
                        var values = new Dictionary<string, object>(def.Defaults);
                        foreach (var item in node.Set) values[item.Key] = item.Value;
                        state.Stops.Add(BuildStop(values, def));
                    }
                }
            }
            if (state.Stops.Count == 0) return null;
            if (double.IsNaN(state.First)) state.First = eyes.Now;
            foreach (var stop in state.Stops)
            {
                if (stop == null) return "stop: check the Colour in area settings";
                if (!eyes.StopReading(stop, state.After))
                {
                    if (!state.Armed && eyes.Now - state.First < 2) return "pause: waiting for a fresh stop cue view";
                    return "stop: stop cue view unavailable";
                }
                if (stop.Matched) return "stop: blueprint colour cue visible";
            }
            state.Armed = true;
            return null;
        }

        internal static void Hook(SkillsRules rules)
        {
            rules.Hook(new SkillsHook { Name = "eyes.colour", Kind = "sense", Sense = Sense,
                Outs = new[] { new[] { "centre", "point" }, new[] { "share", "number" } },
                Needs = new[] { new[] { "left", "number" }, new[] { "top", "number" },
                    new[] { "width", "number" }, new[] { "height", "number" },
                    new[] { "red", "number" }, new[] { "green", "number" }, new[] { "blue", "number" },
                    new[] { "tolerance", "number" }, new[] { "at least", "number" }, new[] { "below", "true/false" } } });
        }

        private static Dictionary<string, object> Sense(SkillsContext c)
        {
            SkillsEyes eyes = c.Brain.Host as SkillsEyes;
            if (eyes == null) return null;
            State state = For(c.Brain);
            if (state.Tick != c.Brain.Ticks)
            {
                state.Tick = c.Brain.Ticks;
                state.Watching = SkillsGuard.Front() == eyes.Window;
                if (!state.Watching) state.After = eyes.Latest;
            }
            long key = c.Page.Key(c.Node.Id);
            SkillsCue cue;
            if (!state.Nodes.TryGetValue(key, out cue)) state.Nodes[key] = cue = new SkillsCue(c);
            if (state.Watching) eyes.Sample(cue, state.After);
            return cue.held;
        }

        private readonly double left, top, right, bottom, least, red, green, blue, tolerance;
        private readonly bool below, valid;
        private Dictionary<string, object> held;
        internal long Last { get; private set; }

        // A caller may use a Blueprint colour node to interrupt a held key or button.
        // Do not repair an invalid stop condition by clamping it to a different cue.
        internal static SkillsCue StopOn(Dictionary<string, object> settings)
        {
            return BuildStop(settings, SkillsScreen.Shipped(true).Find("colour"));
        }

        private static SkillsCue BuildStop(Dictionary<string, object> settings, SkillsDef def)
        {
            if (def == null || settings == null || settings.Count != def.Defaults.Count) return null;
            foreach (var pair in settings)
            {
                if (!def.Defaults.ContainsKey(pair.Key)) return null;
                if (pair.Key == "below") { if (!(pair.Value is bool)) return null; continue; }
                double[] limits;
                object n = pair.Value;
                if (!(n is int || n is decimal || n is double) || !def.Clamps.TryGetValue(pair.Key, out limits)) return null;
                double value = Convert.ToDouble(n);
                if (!(value >= limits[0] && value <= limits[1])) return null;
            }
            var cue = new SkillsCue(new SkillsContext { Node = new SkillsNode { Set = settings }, Def = def });
            if (!cue.valid || cue.left + SkillsData.Num(settings["width"]) > 1.00000001 ||
                cue.top + SkillsData.Num(settings["height"]) > 1.00000001) return null;
            return cue;
        }

        internal bool Matched { get { return held != null; } }
        internal double Share { get; private set; }

        private SkillsCue(SkillsContext c)
        {
            left = c.Number("left");
            top = c.Number("top");
            right = Math.Min(1, left + c.Number("width"));
            bottom = Math.Min(1, top + c.Number("height"));
            red = c.Number("red");
            green = c.Number("green");
            blue = c.Number("blue");
            tolerance = c.Number("tolerance");
            least = c.Number("at least");
            object inverse = c.Set("below");
            below = inverse is bool && (bool)inverse;
            // A malformed channel must not turn a missing match into an action in Below mode.
            valid = inverse is bool && left >= 0 && top >= 0 && right > left && bottom > top &&
                least > 0 && least <= 1 && red >= 0 && red <= 255 && green >= 0 && green <= 255 &&
                blue >= 0 && blue <= 255 && tolerance >= 0 && tolerance <= 255;
        }

        private int studyColumns, studyRows;

        private bool Near(byte blueValue, byte greenValue, byte redValue)
        {
            return Math.Abs(blueValue - blue) <= tolerance && Math.Abs(greenValue - green) <= tolerance &&
                Math.Abs(redValue - red) <= tolerance;
        }

        // Only an explicitly requested training look gets the sampled RGB bytes.
        // Ordinary reflexes keep their allocation-free observation loop.
        internal void Observe(SkillsFrame frame, Rectangle covers, List<byte> evidence = null)
        {
            Last = frame.Number;
            if (!valid) return;
            // A grid of cell centres bounds the work even on a full-window region. Smaller
            // regions visit each pixel once. No second image or list of samples is kept.
            int x = (int)(left * frame.Width), y = (int)(top * frame.Height);
            int width = (int)Math.Ceiling(right * frame.Width - 1e-9) - x;
            int height = (int)Math.Ceiling(bottom * frame.Height - 1e-9) - y;
            int columns = Math.Min(width, 64), rows = Math.Min(height, 64), matches = 0;
            if (columns <= 0 || rows <= 0) return;
            if (evidence != null) { studyColumns = columns; studyRows = rows; }
            byte[] pixels = frame.Bgra;
            for (int row = 0; row < rows; row++)
            {
                int offset = (y + (2 * row + 1) * height / (2 * rows)) * frame.Stride + 4 * x;
                for (int col = 0; col < columns; col++)
                {
                    int p = offset + 4 * ((2 * col + 1) * width / (2 * columns));
                    if (evidence != null)
                    {
                        evidence.Add(pixels[p]);
                        evidence.Add(pixels[p + 1]);
                        evidence.Add(pixels[p + 2]);
                    }
                    if (Near(pixels[p], pixels[p + 1], pixels[p + 2])) matches++;
                }
            }
            double share = (double)matches / (rows * columns);
            Share = share;
            if (below ? share >= least : share < least) held = null;
            else if (held == null)
            {
                double[] centre = { covers.X + (left + right) * 0.5 * covers.Width,
                                    covers.Y + (top + bottom) * 0.5 * covers.Height };
                held = new Dictionary<string, object> { { "centre", centre }, { "share", share } };
            }
        }

        // The same bounded contrast and fresh checks used by image cards. Only
        // the share can change. Never infer a colour or a meaning from a label.
        internal sealed class ColourTrial
        {
            private readonly Dictionary<string, bool> seen = new Dictionary<string, bool>();
            private readonly List<double> warnings = new List<double>(), clear = new List<double>();
            private readonly double initial;
            private readonly bool inverse;
            internal readonly Choices.SeedEvaluation.PairedReview Pairs = new Choices.SeedEvaluation.PairedReview();
            private bool missed, checkedWarning, checkedClear;
            private double proposed;
            internal bool Blocked { get; private set; }
            internal bool Ready { get { return !Blocked && checkedWarning && checkedClear; } }
            internal int Count { get { return seen.Count; } }
            internal bool Accepting { get { return !Blocked && Count < (proposed > 0 ? 10 : 8); } }
            internal double? Suggested { get { return Ready ? (double?)proposed : null; } }

            internal ColourTrial(SkillsCue cue)
            {
                initial = cue.least;
                inverse = cue.below;
            }

            // An alternative area is only a question for the next study.
            // It can never replace the current cue or supply a stop threshold.
            private sealed class Area
            {
                internal readonly Dictionary<string, bool> Seen = new Dictionary<string, bool>();
                internal readonly List<double> Wanted = new List<double>(), Other = new List<double>();
                internal bool Invalid;
                internal double Boundary;
            }

            private sealed class Reading
            {
                internal string Digest;
                internal readonly string[] Pattern = new string[4];
                internal readonly double[] Share = new double[4];
            }

            private Reading pending;
            private readonly Area[] areas = { new Area(), new Area(), new Area(), new Area() };
            private int focus = -1;
            private bool missing, contradicted, targetChecked, contrastChecked;
            internal string InspectNext { get; private set; }
            internal int InspectQuarter { get { return InspectNext == null ? -1 : focus; } }

            // Reuse the study grid. Do not retain any image or count a change
            // outside a quarter as an independent observation inside it.
            internal void Offer(string digest, SkillsCue cue, List<byte> evidence)
            {
                pending = null;
                int w = cue.studyColumns, h = cue.studyRows;
                if (Blocked || w < 16 || h < 16 || evidence.Count != 3 * w * h) return;
                var reading = new Reading { Digest = digest };
                for (int i = 0; i < 4; i++)
                {
                    int left = i % 2 == 0 ? 0 : w / 2, right = i % 2 == 0 ? w / 2 : w;
                    int top = i < 2 ? 0 : h / 2, bottom = i < 2 ? h / 2 : h;
                    int count = 0, matches = 0;
                    var mask = new byte[(right - left) * (bottom - top)];
                    for (int y = top; y < bottom; y++)
                        for (int x = left; x < right; x++)
                        {
                            int p = 3 * (y * w + x);
                            if (cue.Near(evidence[p], evidence[p + 1], evidence[p + 2]))
                            {
                                mask[count] = 1;
                                matches++;
                            }
                            count++;
                        }
                    reading.Pattern[i] = SkillsLessons.Id(Convert.ToBase64String(mask));
                    reading.Share[i] = (double)matches / count;
                }
                pending = reading;
            }

            private void FitAreas(Reading reading, bool warning)
            {
                if (reading == null) { missing = true; return; }
                for (int i = 0; i < areas.Length; i++)
                {
                    Area area = areas[i];
                    double value = inverse ? 1 - reading.Share[i] : reading.Share[i];
                    bool previous;
                    if (area.Seen.TryGetValue(reading.Pattern[i], out previous))
                    {
                        if (previous != warning) area.Invalid = true;
                        continue;
                    }
                    area.Seen.Add(reading.Pattern[i], warning);
                    (warning ? area.Wanted : area.Other).Add(value);
                }
            }

            private void ChooseArea()
            {
                if (missing) return;
                var gaps = new double[areas.Length];
                for (int i = 0; i < areas.Length; i++)
                {
                    Area area = areas[i];
                    double cutoff;
                    if (area.Invalid || !Choices.SeedEvaluation.SeparateScores(area.Wanted, area.Other, .000001, .01, out cutoff))
                        continue;
                    area.Boundary = inverse ? 1 - cutoff : cutoff;
                    gaps[i] = Math.Min(1, area.Wanted.Min() - area.Other.Max());
                }
                focus = Choices.SeedEvaluation.StrongerSignal(warnings.Min() - clear.Max(), gaps, .01);
            }

            private void CheckArea(Reading reading, bool warning, bool correct)
            {
                if (focus < 0 || contradicted) return;
                Area area = areas[focus];
                if (reading == null || Matches(reading.Share[focus], area.Boundary) != warning)
                {
                    contradicted = true;
                    return;
                }
                if (area.Seen.ContainsKey(reading.Pattern[focus])) return;
                area.Seen.Add(reading.Pattern[focus], warning);
                if (warning) targetChecked = true;
                else contrastChecked = true;
                if (!correct && targetChecked && contrastChecked)
                    InspectNext = new[] { "top left", "top right", "bottom left", "bottom right" }[focus];
            }

            private bool Matches(double share, double boundary)
            {
                return inverse ? share < boundary : share >= boundary;
            }

            private string Block(string reason)
            {
                Blocked = true;
                return reason + " Check the region or ask for a clearer example. Reset before continuing.";
            }

            internal string Label(string sample, double share, bool warning)
            {
                var reading = pending != null && pending.Digest == sample ? pending : null;
                pending = null;
                if (Blocked) return "Reset this comparison before continuing.";
                if (string.IsNullOrEmpty(sample) || !(share >= 0 && share <= 1))
                    return Block("No reliable measurement.");
                // No valid threshold could separate either extreme. Ask for a
                // better cue immediately instead of collecting identical views.
                if ((warning != inverse && share == 0) || (warning == inverse && share == 1))
                    return Block(share == 0 ? "The chosen colour is absent where it must be present." :
                        "The colour fills the region where it must fall below the threshold.");
                bool previous;
                if (seen.TryGetValue(sample, out previous))
                    return previous != warning ? Block("The same region has conflicting labels.") :
                        "This region was already counted. Find a different view.";
                // Additional challenges can still disprove a full book.
                if (!Accepting)
                {
                    if (!Ready) return Block("Example limit reached.");
                    return Matches(share, proposed) == warning ? "Example limit reached. No check added." :
                        Block("A later example contradicts the draft. Withdraw it.");
                }
                seen.Add(sample, warning);
                if (proposed > 0)
                {
                    bool correct = Matches(share, proposed) == warning;
                    Pairs.Compare(Matches(share, initial) == warning, correct);
                    CheckArea(reading, warning, correct);
                    if (!correct)
                    {
                        string failed = Ready ? "A later example contradicts the draft. Withdraw it." :
                            "The fixed threshold failed a fresh check.";
                        if (InspectNext == null)
                        {
                            if (contradicted) return Block(failed + " The narrower cue also failed. Try another landmark.");
                            if (focus < 0) return Block(failed + " No single quarter gave a clear alternative.");
                            return Block(failed + " A smaller cue lacks distinct checks on both sides.");
                        }
                        Blocked = true;
                        return failed + " The " + InspectNext + " quarter of the study area separated fresh warning and clear views, " +
                            "including this one. Reset and inspect that area in a new study with new examples. No action is authorised.";
                    }
                    if (warning) checkedWarning = true;
                    else checkedClear = true;
                    if (Ready) return Pairs.Fixed == 0 ? "Both settings agree. Try a harder lookalike." :
                        "The draft corrected a mismatch. Challenge it with a lookalike before use.";
                    return checkedWarning ? "Check a fresh clear view." : "Check a fresh warning.";
                }
                FitAreas(reading, warning);
                if (Matches(share, initial) != warning) missed = true;
                (warning ? warnings : clear).Add(inverse ? 1 - share : share);
                if (warnings.Count < 2) return "Find another distinct view showing the warning.";
                if (clear.Count == 0) return "Find a similar view where the warning is absent.";
                if (!missed) return "The current threshold fits. Check a different situation before changing it.";
                double cutoff;
                if (!Choices.SeedEvaluation.SeparateScores(warnings, clear, 0.000001, .01, out cutoff))
                    return Block("The warning and clear readings overlap or leave too little margin.");
                proposed = Math.Round(inverse ? 1 - cutoff : cutoff, 6);
                ChooseArea();
                return "Threshold fixed for testing. Check one fresh warning and one fresh clear view.";
            }
        }

#if CHECKS
        // Synthetic rows, a made-up foreground window and variable setters. No control or
        // screen input. Hold OCR on the first frame while the trigger follows newer ones.
        internal static void Check(List<string> wrong)
        {
            string json = ("{'name':'area','vars':[{'name':'n','type':'number','value':-1},{'name':'p','type':'point','value':null}]," +
                "'pages':[{'name':'Main','nodes':[{'id':1,'type':'colour','set':{'left':0.5,'height':0.5,'below':false}}," +
                "{'id':2,'type':'set','set':{'var':'n'}},{'id':3,'type':'set','set':{'var':'p'}}]," +
                "'wires':[{'from':[1,''],'to':[2,'']},{'from':[1,'share'],'to':[2,'value']}," +
                "{'from':[2,''],'to':[3,'']},{'from':[1,'centre'],'to':[3,'value']}]}]}").Replace('\'', '"');
            string why;
            SkillsGraph graph = SkillsGraph.Load(json, SkillsScreen.Shipped(), out why);
            if (graph == null) { wrong.Add("Colour cue refused: " + why); return; }
            SkillsGraph low = SkillsGraph.Load(json.Replace("false", "true"), SkillsScreen.Shipped(), out why);
            if (low == null) { wrong.Add("Low colour cue refused: " + why); return; }
            IntPtr window = new IntPtr(42), front = window;
            Func<IntPtr> saved = SkillsGuard.Front;
            double now = 0;
            SkillsEyes eyes = new SkillsEyes(window, 30) { Clock = () => now };
            SkillsBrain brain = new SkillsBrain(graph, eyes, 1), below = new SkillsBrain(low, eyes, 2);
            using (Bitmap pixels = new Bitmap(8, 4, PixelFormat.Format32bppArgb))
            using (ManualResetEvent busy = new ManualResetEvent(false))
            using (ManualResetEvent finish = new ManualResetEvent(false))
            try
            {
                SkillsGuard.Front = () => front;
                SkillsEyes.CheckCapture(window, pixels, wrong);
                eyes.Read = delegate { busy.Set(); finish.WaitOne(3000); return null; };
                Action offer = () => eyes.Offer(pixels, new Rectangle(-200, 50, 400, 200));
                Action tick = () => { brain.Tick(1.0 / 30); below.Tick(1.0 / 30); };
                tick();
                if ((double)below.Vars["n"] != -1 || (double)brain.Vars["n"] != -1) wrong.Add("Missing frame fired a cue.");
                for (int x = 0; x < 4; x++) pixels.SetPixel(x, 0, Color.Red);
                eyes.Start();
                offer();
                if (!busy.WaitOne(2000)) { wrong.Add("Cue test reader did not start."); return; }
                tick();
                if ((double)below.Vars["n"] != 0 || (double)brain.Vars["n"] != -1) wrong.Add("Cue read outside its region.");
                for (int x = 4; x < 8; x++) pixels.SetPixel(x, 0, Color.FromArgb(235, 20, 10));
                offer();
                now += SkillsEyes.StaleAfter + 0.1;
                tick();
                if ((double)brain.Vars["n"] != -1) wrong.Add("Stale colour frame fired.");
                offer();
                Resume(brain);
                tick();
                if ((double)brain.Vars["n"] != -1) wrong.Add("Resume reused a buffered cue.");
                offer();
                tick();
                double[] point = brain.Vars["p"] as double[];
                if ((double)brain.Vars["n"] != 0.5 || point == null || point[0] != 100 || point[1] != 100)
                    wrong.Add("Cue missed the exact threshold, tolerance or screen centre while OCR was busy.");
                brain.Vars["n"] = -1.0;
                front = IntPtr.Zero;
                tick();
                front = window;
                now += SkillsEyes.StaleAfter + 0.1;
                tick();
                offer();
                tick();
                if ((double)brain.Vars["n"] != -1) wrong.Add("Focus loss, stale frames or a held colour rearmed the cue.");
                pixels.SetPixel(4, 0, Color.Blue);
                offer();
                tick();
                if ((double)below.Vars["n"] != 0.375) wrong.Add("Falling share did not rearm the low cue.");
                pixels.SetPixel(4, 0, Color.Red);
                offer();
                tick();
                if ((double)brain.Vars["n"] != 0.5) wrong.Add("Fresh disappearance did not rearm the colour cue.");
            }
            finally
            {
                finish.Set();
                eyes.Stop();
                SkillsGuard.Front = saved;
            }
        }
#endif
    }

    // References are prepared while checking the graph. Each brain compares them with one
    // snapshot, so two landmarks on the same tick always come from the same picture.
    internal sealed class SkillsIdent
    {
        private const string HookName = "eyes.ident", Key = "image matches";
        internal const int Most = 8;
        private static readonly ConditionalWeakTable<SkillsGraph, Card[]> prepared = new ConditionalWeakTable<SkillsGraph, Card[]>();

        internal static void Hook(SkillsRules rules)
        {
            rules.Hook(new SkillsHook { Name = HookName, Kind = "sense", Sense = Sense,
                ReadCurrent = delegate(SkillsContext c, string pin, object stored)
                {
                    double[] current;
                    if (!TryFind(c.Brain, c.Page, c.Node.Id, out current)) return null;
                    return pin == "centre" ? current : stored;
                },
                Outs = new[] { new[] { "centre", "point" }, new[] { "score", "number" }, new[] { "size", "number" } },
                Needs = new[] { new[] { "image", "text" }, new[] { "instruction", "text" },
                    new[] { "left", "number" }, new[] { "top", "number" }, new[] { "width", "number" },
                    new[] { "height", "number" }, new[] { "size", "number" }, new[] { "at least", "number" } } });
        }

        internal static int Count(SkillsGraph graph)
        {
            int count = 0;
            foreach (SkillsPage page in graph.Pages)
                foreach (SkillsNode node in page.Nodes)
                    if (graph.Catalog.Find(node.Type).Hook == HookName) count++;
            return count;
        }

        internal static string Prepare(SkillsGraph graph, string app)
        {
            return Prepare(graph, app, SkillsImages.Load);
        }

        private static string Prepare(SkillsGraph graph, string app, Func<string, string, Bitmap> load)
        {
            prepared.Remove(graph);
            int count = Count(graph);
            if (count == 0) return null;
            if (count > Most) return "Use up to " + Most + " image cards.";
            List<Card> cards = new List<Card>(count);
            foreach (SkillsPage page in graph.Pages)
                foreach (SkillsNode node in page.Nodes)
                {
                    SkillsDef def = graph.Catalog.Find(node.Type);
                    if (def.Hook != HookName) continue;
                    SkillsContext c = new SkillsContext { Page = page, Node = node, Def = def };
                    string prefix = "Image card " + node.Id + " on " + page.Name + ". ";
                    Card card = new Card(c);
                    if (!card.Valid) return prefix + "Choose a valid area, width and similarity.";
                    object id;
                    if (!node.Set.TryGetValue("image", out id) || string.IsNullOrWhiteSpace(id as string))
                        return prefix + "Choose a picture.";
                    using (Bitmap image = load(app, (string)id))
                    {
                        if (image == null) return prefix + "The picture is missing or unreadable.";
                        if (!card.Read(image)) return prefix + "Use a clearer picture with visible detail and contrasting colours.";
                    }
                    cards.Add(card);
                }
            prepared.Add(graph, cards.ToArray());
            return null;
        }

        private struct Pixel
        {
            internal int X, Y, R, G, B;
        }

        private sealed class Card
        {
            internal readonly SkillsNode Node;
            internal readonly double Left, Top, Right, Bottom, Size, Least;
            internal readonly bool Valid;
            internal readonly Pixel[] Pixels = new Pixel[64];
            internal double Aspect, Spread;
            internal int Count, Columns, Rows;

            internal Card(SkillsContext c)
            {
                Node = c.Node;
                Left = c.Number("left");
                Top = c.Number("top");
                Right = Math.Min(1, Left + c.Number("width"));
                Bottom = Math.Min(1, Top + c.Number("height"));
                Size = c.Number("size");
                Least = c.Number("at least");
                Valid = Left >= 0 && Top >= 0 && Bottom > Top && Size >= 0.01 && Size <= 1 &&
                    Right - Left + 1e-9 >= Size && Least >= 0.5 && Least <= 1;
            }

            internal bool Read(Bitmap image)
            {
                Columns = Math.Min(8, image.Width);
                Rows = Math.Min(8, image.Height);
                if (Columns < 4 || Rows < 4) return false;
                Aspect = (double)image.Height / image.Width;
                double r = 0, g = 0, b = 0;
                // Interleave four lattices. The first sixteen samples cover the whole icon.
                for (int pass = 0; pass < 4; pass++)
                    for (int y = pass / 2; y < Rows; y += 2)
                        for (int x = pass % 2; x < Columns; x += 2)
                        {
                            Color p = image.GetPixel((2 * x + 1) * image.Width / (2 * Columns), (2 * y + 1) * image.Height / (2 * Rows));
                            if (p.A < 128) continue;
                            Pixels[Count++] = new Pixel { X = x, Y = y, R = p.R, G = p.G, B = p.B };
                            r += p.R; g += p.G; b += p.B;
                            Spread += p.R * p.R + p.G * p.G + p.B * p.B;
                        }
                if (Count < Math.Max(12, Columns * Rows / 4)) return false;
                Spread -= (r * r + g * g + b * b) / Count;
                return Spread >= Count * 3 * 12 * 12;
            }
        }

        private sealed class Match
        {
            internal Dictionary<string, object> Held;
            internal double X, Y;
            internal long VisitFrame;
            internal VisitMatch Visit;
            internal Rectangle VisitBox;
        }

        private Rectangle screen;
        private readonly SkillsFrame frame = new SkillsFrame();
        private readonly Card[] cards;
        private readonly Match[] matches;
        private int tick = -1;
        private double captured = double.NegativeInfinity;

        private SkillsIdent(Card[] cards)
        {
            this.cards = cards;
            matches = new Match[cards.Length];
            for (int i = 0; i < cards.Length; i++) matches[i] = new Match();
        }

        private static SkillsIdent For(SkillsBrain brain)
        {
            object state;
            Card[] cards;
            if (brain.Kept.TryGetValue(Key, out state)) return (SkillsIdent)state;
            if (!prepared.TryGetValue(brain.Graph, out cards)) return null;
            SkillsIdent made = new SkillsIdent(cards);
            brain.Kept[Key] = made;
            return made;
        }

        private void Forget(SkillsEyes eyes)
        {
            frame.Number = eyes.Latest;
            captured = double.NegativeInfinity;
        }

        internal static void Resume(SkillsBrain brain)
        {
            SkillsEyes eyes = brain.Host as SkillsEyes;
            SkillsIdent state = For(brain);
            if (state != null && eyes != null) state.Forget(eyes);
        }

        private static Dictionary<string, object> Sense(SkillsContext c)
        {
            SkillsEyes eyes = c.Brain.Host as SkillsEyes;
            SkillsIdent state = For(c.Brain);
            if (eyes == null || state == null) return null;
            if (state.tick != c.Brain.Ticks)
            {
                state.tick = c.Brain.Ticks;
                if (SkillsGuard.Front() != eyes.Window) state.Forget(eyes);
                else state.Scan(eyes);
            }
            for (int i = 0; i < state.cards.Length; i++)
                if (state.cards[i].Node == c.Node) return state.matches[i].Held;
            return null;
        }

        // A latch survives a pause or missing frame, but its old coordinates cannot justify an action.
        internal static double CapturedAt(SkillsBrain brain)
        {
            SkillsIdent state = For(brain);
            return state == null ? double.NegativeInfinity : state.captured;
        }

        internal static long FrameNumber(SkillsBrain brain)
        {
            SkillsEyes eyes = brain.Host as SkillsEyes;
            SkillsIdent state = For(brain);
            return eyes != null && state != null && eyes.Fresh(state.captured) && SkillsGuard.Front() == eyes.Window
                ? state.frame.Number : 0;
        }

        internal static bool TryFind(SkillsBrain brain, SkillsPage page, int nodeId, out double[] centre)
        {
            centre = null;
            SkillsEyes eyes = brain.Host as SkillsEyes;
            SkillsIdent state = For(brain);
            if (eyes == null || state == null || page == null || brain.Stopped || brain.Suspended || brain.Paused != null ||
                SkillsGuard.Front() != eyes.Window) return false;
            if (!eyes.Fresh(state.captured)) return false;
            SkillsNode node = page.Node(nodeId);
            for (int i = 0; i < state.cards.Length; i++)
            {
                Match match = state.matches[i];
                if (state.cards[i].Node != node || match.Held == null) continue;
                centre = new[] { match.X, match.Y };
                return true;
            }
            return false;
        }

        private struct Candidate
        {
            internal int X, Y, Error;
        }

        private readonly int[] offsets = new int[64];
        private readonly Candidate[] best = new Candidate[6], previous = new Candidate[6];
        private readonly Rectangle[] boxes = new Rectangle[Most];
        private readonly double[] scores = new double[Most];

        private void Scan(SkillsEyes eyes)
        {
            Rectangle covers;
            double offered;
            if (!eyes.Snapshot(frame, out covers, out offered)) return;
            for (int i = 0; i < cards.Length; i++) boxes[i] = Search(cards[i], out scores[i]);
            if (!eyes.Fresh(offered) || SkillsGuard.Front() != eyes.Window)
            {
                Forget(eyes);
                return;
            }
            captured = offered;
            screen = covers;
            for (int i = 0; i < cards.Length; i++)
            {
                Match match = matches[i];
                Rectangle box = boxes[i];
                if (box.IsEmpty) { match.Held = null; continue; }
                match.X = covers.X + (box.X + 0.5 * box.Width) * covers.Width / frame.Width;
                match.Y = covers.Y + (box.Y + 0.5 * box.Height) * covers.Height / frame.Height;
                if (match.Held == null) match.Held = new Dictionary<string, object>();
                match.Held["centre"] = new[] { match.X, match.Y };
                match.Held["score"] = scores[i];
                match.Held["size"] = (double)box.Width / frame.Width;
            }
        }

        // Visit proofs need both evidence of absence and a single distinct
        // match. The best six samples in a tracker can all describe one copy.
        internal enum VisitMatch { Unreadable, Absent, Single, Multiple, Weak }

        internal static VisitMatch Visit(SkillsContext c, int id, out double[] centre, out Rectangle box)
        {
            centre = null;
            box = Rectangle.Empty;
            SkillsBrain brain = c.Brain;
            long number = FrameNumber(brain);
            if (number <= 0 || brain.Stopped || brain.Suspended || brain.Paused != null) return VisitMatch.Unreadable;
            SkillsIdent state = For(brain);
            SkillsNode node = c.Page.Node(id);
            for (int i = 0; i < state.cards.Length; i++)
            {
                if (state.cards[i].Node != node) continue;
                Match m = state.matches[i];
                if (m.VisitFrame != number)
                {
                    m.Visit = state.CheckArea(state.cards[i], out m.VisitBox);
                    m.VisitFrame = number;
                }
                if (FrameNumber(brain) != number) return VisitMatch.Unreadable;
                if (m.Visit != VisitMatch.Single) return m.Visit;
                box = m.VisitBox;
                centre = new[] {
                    state.screen.X + (box.X + .5 * box.Width) * state.screen.Width / state.frame.Width,
                    state.screen.Y + (box.Y + .5 * box.Height) * state.screen.Height / state.frame.Height };
                return VisitMatch.Single;
            }
            return VisitMatch.Unreadable;
        }

        // Visit cards search the requested region at the configured scale. Treat exhausted work as unknown.
        // Picture comparison has no input authority or history. The player marks a position before seeing the guess.
        internal sealed class ImageTrial
        {
            private sealed class Example
            {
                internal SkillsIdent Finder;
                internal Rectangle Area, Match;
                internal Point? Target;
                internal double Score;
                internal bool Same(Example other)
                {
                    if (Area.Size != other.Area.Size) return false;
                    var a = Finder.frame;
                    var b = other.Finder.frame;
                    for (int row = 0; row < Area.Height; row++)
                    {
                        int m = (Area.Top + row) * a.Stride + Area.Left * 4;
                        int n = (other.Area.Top + row) * b.Stride + other.Area.Left * 4;
                        for (int i = 0; i < Area.Width * 4; i += 4)
                            if (a.Bgra[m + i] != b.Bgra[n + i] || a.Bgra[m + i + 1] != b.Bgra[n + i + 1] ||
                                a.Bgra[m + i + 2] != b.Bgra[n + i + 2]) return false;
                    }
                    return true;
                }

                internal bool Uncertain;

                internal bool Agrees(Card card, double least, out string why)
                {
                    Rectangle strict;
                    var result = Finder.CheckArea(card, least, out strict);
                    bool found = !Match.IsEmpty && Score >= least;
                    why = null;
                    Uncertain = result == VisitMatch.Unreadable || result == VisitMatch.Multiple || result == VisitMatch.Weak;
                    if (result == VisitMatch.Unreadable) why = "Search incomplete. Narrow the search area.";
                    else if (result == VisitMatch.Multiple) why = "Several targets fit. Choose another landmark.";
                    else if (result == VisitMatch.Weak) why = "Weak contrast. Choose a clearer icon.";
                    else if (!Target.HasValue)
                    {
                        if (found || result != VisitMatch.Absent) why = "Matched on a Wait screen.";
                    }
                    else if (!found || result != VisitMatch.Single) why = "Missed the target.";
                    else if (!Match.Contains(Target.Value) || !strict.Contains(Target.Value))
                        why = "Matched another position. Check the area and icon width.";
                    return why == null;
                }
            }

            private readonly Card card;
            private readonly List<Example> samples = new List<Example>();
            private readonly List<double> wanted = new List<double>(), avoid = new List<double>();
            internal readonly Choices.SeedEvaluation.PairedReview Pairs = new Choices.SeedEvaluation.PairedReview();
            private bool missed, checkedHit, checkedWait;
            internal double Proposed { get; private set; }
            internal bool Blocked { get; private set; }
            internal bool Ready { get { return !Blocked && Proposed > 0 && checkedHit && checkedWait; } }
            internal bool Accepting { get { return !Blocked && samples.Count < (Proposed > 0 ? 10 : 8); } }
            internal int Count { get { return samples.Count; } }
            internal double Minimum { get { return card.Least; } }
            internal string Step
            {
                get
                {
                    if (Blocked) return "Review the examples or start over.";
                    if (Ready) return (Pairs.Fixed > 0 ? "The draft fixed a mismatch." : "No improvement shown yet.") +
                        (Accepting ? " Try another lookalike or review the edit." : " Review the edit.");
                    if (!Accepting) return "Example limit reached. Start over for a new trial.";
                    if (Proposed > 0) return !checkedHit && !checkedWait ? "Test a new target and a new Wait screen." :
                        !checkedHit ? "Test one new target." : "Test one new Wait screen.";
                    return wanted.Count < 2 ? "Mark the target on two different screens." :
                        avoid.Count == 0 ? "Add a screen where I should wait." : "The current setting fits. Try another situation.";
                }
            }

            internal ImageTrial(SkillsPage page, SkillsNode node, SkillsDef def, Bitmap icon)
            {
                var test = new Card(new SkillsContext { Page = page, Node = node, Def = def });
                if (def.Hook == HookName && test.Valid && icon != null && test.Read(icon)) card = test;
            }

            internal bool Valid { get { return card != null; } }

#if CHECKS
            internal static Bitmap Star()
            {
                var icon = new Bitmap(32, 32);
                using (var g = Graphics.FromImage(icon))
                {
                    g.Clear(Color.FromArgb(18, 26, 34));
                    g.FillEllipse(Brushes.Turquoise, 0, 0, 32, 32);
                    g.FillEllipse(Brushes.MidnightBlue, 2, 2, 28, 28);
                    g.FillPolygon(Brushes.Gold, new[] { new Point(16, 3), new Point(20, 12), new Point(29, 16),
                        new Point(20, 20), new Point(16, 29), new Point(12, 20), new Point(3, 16), new Point(12, 12) });
                }
                return icon;
            }

            internal static Bitmap Scene(Bitmap icon, int x, bool dim)
            {
                var screen = new Bitmap(320, 180);
                using (var g = Graphics.FromImage(screen))
                using (var shade = new SolidBrush(Color.FromArgb(24, Color.Black)))
                {
                    g.Clear(Color.FromArgb(18, 26, 34));
                    if (x >= 0) g.DrawImageUnscaled(icon, x, 64);
                    if (dim) g.FillRectangle(shade, x, 64, 32, 32);
                }
                return screen;
            }

            internal static void Check(List<string> wrong)
            {
                var node = new SkillsNode { Type = "ident", Id = 1 };
                node.Set["size"] = .1;
                node.Set["at least"] = .90;
                var def = SkillsScreen.Shipped().Find(node.Type);
                using (var icon = Star())
                using (var one = Scene(icon, 32, false))
                using (var two = Scene(icon, 96, false))
                using (var third = Scene(icon, 208, false))
                using (var dim = Scene(icon, 48, true))
                using (var other = Scene(icon, 144, true))
                using (var blank = Scene(icon, -1, false))
                {
                    Func<ImageTrial> start = () => new ImageTrial(new SkillsPage(), node, def, icon);
                    if (new ImageTrial(new SkillsPage(), node, def, blank).Valid) wrong.Add("flat reference");
                    var t = start();
                    var first = new Point(48, 80);
                    var second = new Point(112, 80);
                    string report = t.Add(one, first) + t.Add(two, second) + t.Add(dim, null);
                    t.Add(one, first);
                    if (t.Count != 3 || t.Ready || t.Proposed != .99) wrong.Add("image trial proposal " + report);
                    t.Add(third, new Point(224, 80));
                    if (t.Ready) wrong.Add("missing Wait check");
                    report = t.Add(other, null);
                    if (!t.Ready || !t.Accepting || (double)node.Set["at least"] != .9 ||
                        t.Pairs.Fixed != 1 || t.Pairs.BothRight != 1) wrong.Add("frozen image check " + report);
                    t.Add(other, null);
                    if (!t.Ready || t.Count != 5 || t.Pairs.Fixed != 1) wrong.Add("duplicate earned a gain");
                    using (var later = Scene(icon, 176, true))
                        t.Add(later, new Point(192, 80));
                    if (!t.Blocked || t.Ready || t.Proposed != .99 || t.Pairs.Regressed != 1 ||
                        t.Pairs.Fixed != 1 || t.Count != 6) wrong.Add("late lookalike did not withdraw an image edit");
                    t = start();
                    t.Add(one, first);
                    t.Add(two, second);
                    t.Add(dim, null);
                    t.Add(third, new Point(224, 80));
                    t.Add(blank, null);
                    if (!t.Ready || t.Pairs.Fixed != 0 || t.Pairs.BothRight != 2)
                        wrong.Add("agreement mistaken for a better detector");
                    for (int x = 112; x <= 176; x += 16)
                        using (var extra = Scene(icon, x, false))
                            t.Add(extra, new Point(x + 16, 80));
                    if (!t.Ready || t.Accepting || t.Count != 10 || t.Pairs.BothRight != 7)
                        wrong.Add("image trial exceeded its budget or lost checks");
                    t = start();
                    t.Add(one, first);
                    t.Add(two, second);
                    t.Add(third, null);
                    if (!t.Blocked || t.Ready) wrong.Add("overlapping image scores");
                    t = start();
                    t.Add(one, first);
                    t.Add(one, new Point(49, 78));
                    if (t.Blocked || t.Count != 1) wrong.Add("similar centre counted twice");
                    t.Add(one, second);
                    if (!t.Blocked) wrong.Add("conflicting position on one screen");
                    t = start();
                    t.Add(one, first);
                    t.Add(two, second);
                    t.Add(dim, null);
                    t.Add(one, null);
                    t.Add(third, new Point(224, 80));
                    t.Add(other, null);
                    if (t.Count != 3 || !t.Blocked || t.Ready) wrong.Add("contradictory duplicate during checks");
                    t = start();
                    t.Add(one, first);
                    t.Add(two, second);
                    t.Add(blank, null);
                    if (t.Proposed != 0 || t.Blocked) wrong.Add("unnecessary edit for good settings");
                    using (var both = Scene(icon, 32, false))
                    {
                        using (var g = Graphics.FromImage(both)) g.DrawImageUnscaled(icon, 144, 64);
                        t.Add(both, first);
                        if (!t.Blocked) wrong.Add("accepted two landmarks");
                    }
                    node.Set["at least"] = .995;
                    t = start();
                    report = t.Add(dim, new Point(64, 80)) + t.Add(other, new Point(160, 80)) + t.Add(blank, null);
                    if (t.Proposed <= .8 || t.Proposed >= .95) wrong.Add("missed dimmed example " + report);
                    double frozen = t.Proposed;
                    t.Add(one, second);
                    t.Add(two, second);
                    if (!t.Blocked || t.Ready || t.Proposed != frozen || t.Count != 4) wrong.Add("wrong location retuned");
                    node.Set["width"] = .5;
                    t = start();
                    t.Add(third, new Point(224, 80));
                    t.Add(one, first);
                    using (var g = Graphics.FromImage(one)) g.DrawImageUnscaled(icon, 192, 64);
                    t.Add(one, first);
                    if (t.Count != 1) wrong.Add("outside area counted");
                }
            }
#endif

            internal string Add(Bitmap source, Point? target)
            {
                bool labelled;
                return Add(source, target, out labelled);
            }

            internal string Add(Bitmap source, Point? target, out bool labelled)
            {
                labelled = false;
                if (card == null || !Accepting) return Step;
                var finder = new SkillsIdent(new[] { card });
                var frame = finder.frame;
                if (source == null || source.Width > 4096 || source.Height > 4096 ||
                    (long)source.Height * Math.Min(source.Width, SkillsEyes.Wide) / source.Width > 1280 ||
                    !SkillsEyes.Copy(source, frame)) return "Use a readable game window image.";
                int w, h, left, top, right, bottom;
                if (!finder.Layout(card, out w, out h, out left, out top, out right, out bottom))
                    return "The card does not fit. Check its area and icon width.";
                var sample = new Example { Finder = finder, Area = Rectangle.FromLTRB(left, top, right + w, bottom + h) };
                if (target.HasValue)
                {
                    Point p = target.Value;
                    if (p.X < 0 || p.Y < 0 || p.X >= source.Width || p.Y >= source.Height)
                        return "Click inside the game image.";
                    sample.Target = new Point(p.X * frame.Width / source.Width, p.Y * frame.Height / source.Height);
                    if (!sample.Area.Contains(sample.Target.Value)) return "This position is outside the card's search area.";
                }
                foreach (var old in samples)
                    if (sample.Same(old))
                    {
                        // Compare labels in the same area even if the source windows differ.
                        bool agreesWithOld = old.Target.HasValue == sample.Target.HasValue;
                        if (agreesWithOld && old.Target.HasValue)
                        {
                            Point a = old.Target.Value, b = sample.Target.Value;
                            b.Offset(old.Area.X - sample.Area.X, old.Area.Y - sample.Area.Y);
                            agreesWithOld = a == b || (old.Match.Contains(a) && old.Match.Contains(b) &&
                                2 * Math.Abs(a.X - b.X) < w && 2 * Math.Abs(a.Y - b.Y) < h);
                        }
                        if (!agreesWithOld)
                        {
                            Blocked = true;
                            return "Conflicting labels for the same area. Start over and check the target.";
                        }
                        labelled = true;
                        return "That search area is already included. Try a different screen.";
                    }
                sample.Match = finder.Search(card, 0, out sample.Score);
                string location = sample.Match.IsEmpty ? "No clear match" : (sample.Score * 100).ToString("0.0") + "% at " +
                    (int)((sample.Match.X + sample.Match.Width * .5) * source.Width / frame.Width) + ", " +
                    (int)((sample.Match.Y + sample.Match.Height * .5) * source.Height / frame.Height);
                bool testing = Proposed > 0;
                // Never tune on a failed check of a frozen candidate.
                string why;
                // Agrees also records uncertainty. Check the draft last so
                // its own ambiguity still holds the edit, independent of the baseline.
                bool baseline = sample.Agrees(card, Minimum, out why);
                bool agrees = baseline;
                if (testing)
                {
                    bool? original = sample.Uncertain ? (bool?)null : baseline;
                    agrees = sample.Agrees(card, Proposed, out why);
                    Pairs.Compare(original, sample.Uncertain ? (bool?)null : agrees);
                }
                string line = (testing ? "Test" : "Example") + " " + (samples.Count + 1) +
                    (target.HasValue ? "   Find   " : "   Wait   ") + location + ". " + (why ?? "Agrees.");
                samples.Add(sample);
                labelled = true;
                if (sample.Uncertain) { Blocked = true; return line; }
                if (testing)
                {
                    if (!agrees) Blocked = true;
                    else if (target.HasValue) checkedHit = true;
                    else checkedWait = true;
                    return line;
                }
                if (!agrees) missed = true;
                (target.HasValue ? wanted : avoid).Add(sample.Score);
                if (!missed || wanted.Count < 2 || avoid.Count == 0) return line;
                double value;
                if (!Choices.SeedEvaluation.SeparateScores(wanted, avoid, .5, .01, out value))
                {
                    Blocked = true;
                    return line + " Scores overlap or lack a clear margin.";
                }
                value = Math.Round(value, 4);
                foreach (var earlier in samples)
                    if (!earlier.Agrees(card, value, out why))
                    {
                        Blocked = true;
                        return line + " No reliable edit. " + why;
                    }
                Proposed = value;
                return line;
            }
        }

        private VisitMatch CheckArea(Card card, out Rectangle box)
        {
            return CheckArea(card, card.Least, out box);
        }

        private VisitMatch CheckArea(Card card, double least, out Rectangle box)
        {
            box = Rectangle.Empty;
            int width, height, left, top, right, bottom;
            if (!Layout(card, out width, out height, out left, out top, out right, out bottom))
                return VisitMatch.Unreadable;
            double distance = (1 - least) * 255;
            int limit = Math.Min((int)Math.Ceiling(card.Spread * .9) - 1,
                (int)Math.Floor(card.Count * 3 * distance * distance + 1e-7));
            int budget = 4000000, errorBest = int.MaxValue, bestX = 0, bestY = 0;
            int minX = right, maxX = left, minY = bottom, maxY = top;
            byte[] data = frame.Bgra;
            for (int y = top; y <= bottom; y++)
            for (int x = left; x <= right; x++)
            {
                int at = y * frame.Stride + x * 4, error = 0;
                for (int i = 0; i < card.Count; i++)
                {
                    if (--budget < 0) return VisitMatch.Unreadable;
                    int k = at + offsets[i];
                    Pixel p = card.Pixels[i];
                    int b = data[k] - p.B, g = data[k + 1] - p.G, r = data[k + 2] - p.R;
                    error += r * r + g * g + b * b;
                    if (error > limit) break;
                }
                if (error > limit) continue;
                minX = Math.Min(minX, x); maxX = Math.Max(maxX, x);
                minY = Math.Min(minY, y); maxY = Math.Max(maxY, y);
                // Allow small offsets around a single peak, but never resolve
                // separated candidates by taking the earlier or stronger one.
                if (2 * (maxX - minX) >= width || 2 * (maxY - minY) >= height) return VisitMatch.Multiple;
                if (error < errorBest) { errorBest = error; bestX = x; bestY = y; }
            }
            if (errorBest == int.MaxValue) return VisitMatch.Absent;

            // Apply the reference contrast check in both directions. A
            // dimmed or blinking patch may still share the background colour.
            int origin = bestY * frame.Stride + bestX * 4;
            double red = 0, green = 0, blue = 0, spread = 0;
            for (int i = 0; i < card.Count; i++)
            {
                int k = origin + offsets[i], b = data[k], g = data[k + 1], r = data[k + 2];
                red += r; green += g; blue += b;
                spread += r * r + g * g + b * b;
            }
            spread -= (red * red + green * green + blue * blue) / card.Count;
            if (errorBest >= spread * .9) return VisitMatch.Weak;
            box = new Rectangle(bestX, bestY, width, height);
            return VisitMatch.Single;
        }

        // Search one scale. Exact positions in small areas, a coarse grid followed by local
        // refinement in large ones. The final decision always checks the full thumbnail.
        private Rectangle Search(Card card, out double score)
        {
            return Search(card, card.Least, out score);
        }

        private Rectangle Search(Card card, double least, out double score)
        {
            score = 0;
            int width, height, left, top, right, bottom;
            if (!Layout(card, out width, out height, out left, out top, out right, out bottom)) return Rectangle.Empty;
            int step = 1;
            while (((right - left + step - 1) / step + 1) * ((bottom - top + step - 1) / step + 1) > 4096) step *= 2;
            int count = step == 1 ? card.Count : Math.Min(16, card.Count);
            Clear();
            for (int y = top; y < bottom + step; y += step)
                for (int x = left; x < right + step; x += step)
                    Consider(card, Math.Min(x, right), Math.Min(y, bottom), count);
            while (step > 1)
            {
                step /= 2;
                Array.Copy(best, previous, best.Length);
                Clear();
                foreach (Candidate p in previous)
                {
                    if (p.Error == int.MaxValue) break;
                    for (int y = p.Y - step; y <= p.Y + step; y += step)
                        for (int x = p.X - step; x <= p.X + step; x += step)
                            if (x >= left && x <= right && y >= top && y <= bottom) Consider(card, x, y, card.Count);
                }
            }
            // Reject a flat patch even when it is close to the reference's average colour.
            if (best[0].Error >= card.Spread * 0.9) return Rectangle.Empty;
            score = 1 - Math.Sqrt(best[0].Error / (card.Count * 3.0 * 255 * 255));
            return score >= least ? new Rectangle(best[0].X, best[0].Y, width, height) : Rectangle.Empty;
        }

        private bool Layout(Card card, out int width, out int height, out int left, out int top, out int right, out int bottom)
        {
            width = (int)Math.Round(card.Size * frame.Width);
            height = (int)Math.Round(width * card.Aspect);
            left = (int)Math.Floor(card.Left * frame.Width + 1e-9);
            top = (int)Math.Floor(card.Top * frame.Height + 1e-9);
            right = (int)Math.Ceiling(card.Right * frame.Width - 1e-9) - width;
            bottom = (int)Math.Ceiling(card.Bottom * frame.Height - 1e-9) - height;
            if (width < 4 || height < 4 || right < left || bottom < top) return false;
            for (int i = 0; i < card.Count; i++)
            {
                Pixel p = card.Pixels[i];
                offsets[i] = ((2 * p.Y + 1) * height / (2 * card.Rows)) * frame.Stride +
                    4 * ((2 * p.X + 1) * width / (2 * card.Columns));
            }
            return true;
        }

        private void Clear()
        {
            for (int i = 0; i < best.Length; i++) best[i].Error = int.MaxValue;
        }

        private void Consider(Card card, int x, int y, int count)
        {
            int at = y * frame.Stride + x * 4, error = 0, last = best.Length - 1;
            byte[] data = frame.Bgra;
            for (int i = 0; i < count; i++)
            {
                int k = at + offsets[i];
                Pixel p = card.Pixels[i];
                int b = data[k] - p.B, g = data[k + 1] - p.G, r = data[k + 2] - p.R;
                error += r * r + g * g + b * b;
                if (error >= best[last].Error) return;
            }
            int slot = 0;
            while (slot < last && best[slot].Error <= error)
            {
                if (best[slot].X == x && best[slot].Y == y) return;
                slot++;
            }
            for (int i = last; i > slot; i--) best[i] = best[i - 1];
            best[slot] = new Candidate { X = x, Y = y, Error = error };
        }

#if CHECKS
        internal static string Check(List<string> wrong)
        {
            string json = ("{'name':'pictures','vars':[{'name':'score','type':'number','value':-1}]," +
                "'pages':[{'name':'Main','nodes':[{'id':1,'type':'ident','set':{'image':'sample','size':0.05,'instruction':'review'}}," +
                "{'id':2,'type':'set','set':{'var':'score'}}," +
                "{'id':3,'type':'ident','set':{'image':'sample','size':0.05,'left':0.625,'top':0.3111111111111111,'width':0.05,'height':0.08888888888888889}}]," +
                "'wires':[{'from':[1,''],'to':[2,'']},{'from':[1,'score'],'to':[2,'value']}]}]}").Replace('\'', '"');
            string why;
            SkillsGraph graph = SkillsGraph.Load(json, SkillsScreen.Shipped(), out why);
            if (graph == null) { wrong.Add("Image graph refused: " + why); return "refused"; }
            if (Count(graph) != 2 || Prepare(graph, "local", (app, id) => null) == null ||
                Prepare(graph, "local", (app, id) => new Bitmap(32, 32)) == null) wrong.Add("Missing or empty image accepted.");
            IntPtr window = new IntPtr(17), front = window;
            Func<IntPtr> saved = SkillsGuard.Front;
            double now = 0;
            SkillsEyes eyes = new SkillsEyes(window, 30) { Clock = () => now };
            using (Bitmap icon = new Bitmap(32, 32))
            using (Bitmap scene = new Bitmap(640, 360))
            try
            {
                SkillsGuard.Front = () => front;
                using (Graphics paint = Graphics.FromImage(icon)) paint.Clear(Color.Blue);
                if (Prepare(graph, "local", (app, id) => new Bitmap(icon)) == null) wrong.Add("Flat opaque picture accepted.");
                using (Graphics paint = Graphics.FromImage(icon))
                {
                    paint.Clear(Color.Transparent);
                    paint.FillRectangle(Brushes.Red, 0, 0, 16, 32);
                    paint.FillRectangle(Brushes.Blue, 16, 0, 16, 16);
                    paint.FillRectangle(Brushes.White, 16, 16, 8, 16);
                }
                why = Prepare(graph, "local", (app, id) => new Bitmap(icon));
                if (why != null) { wrong.Add("Image refused: " + why); return "refused"; }
                SkillsBrain brain = new SkillsBrain(graph, eyes, 1);
                SkillsPage page = graph.Pages[0];
                double[] at;
                Action<int> offer = x =>
                {
                    using (Graphics paint = Graphics.FromImage(scene))
                    {
                        paint.Clear(Color.Lime);
                        if (x >= 0) paint.DrawImageUnscaled(icon, x, 112);
                    }
                    eyes.Offer(scene, new Rectangle(-200, 50, 1280, 720));
                };
                Action tick = () => brain.Tick(1.0 / 30);
                tick();
                offer(400);
                now += SkillsEyes.StaleAfter + 0.1;
                tick();
                offer(400);
                Resume(brain);
                tick();
                offer(-1);
                tick();
                if ((double)brain.Vars["score"] != -1) wrong.Add("Missing, stale, paused or plain frame fired an image.");
                offer(400);
                tick();
                if ((double)brain.Vars["score"] != 1 || !TryFind(brain, page, 1, out at) || Math.Abs(at[0] - 632) > 4 ||
                    !TryFind(brain, page, 3, out at) || at[0] != 632 || at[1] != 306)
                    wrong.Add("Image search missed a masked icon or the exact fixed bounds.");
                brain.Vars["score"] = -1.0;
                now += SkillsEyes.StaleAfter + 0.1;
                if (TryFind(brain, page, 1, out at)) wrong.Add("A stale image could still guide a move.");
                front = IntPtr.Zero;
                tick();
                front = window;
                offer(160);
                tick();
                if ((double)brain.Vars["score"] != -1 || !TryFind(brain, page, 1, out at) || Math.Abs(at[0] - 152) > 4 ||
                    TryFind(brain, page, 3, out at)) wrong.Add("Moving an icon fired twice or escaped its search area.");
                offer(-1);
                tick();
                offer(400);
                tick();
                if ((double)brain.Vars["score"] != 1) wrong.Add("A fresh absence failed to rearm an image.");
                var visit = new SkillsContext { Brain = brain, Page = page };
                Rectangle box;
                using (Graphics paint = Graphics.FromImage(scene)) paint.DrawImageUnscaled(icon, 160, 112);
                eyes.Offer(scene, new Rectangle(-200, 50, 1280, 720));
                tick();
                if (Visit(visit, 1, out at, out box) != VisitMatch.Multiple || at != null || !box.IsEmpty ||
                    Visit(visit, 3, out at, out box) != VisitMatch.Single || at[0] != 632 || at[1] != 306)
                    wrong.Add("A competing landmark was accepted or the fixed search region was ignored.");
                offer(-1);
                tick();
                if (Visit(visit, 1, out at, out box) != VisitMatch.Absent || at != null)
                    wrong.Add("The visit reused a match on a blank frame.");
                offer(160);
                tick();
                // The 8 by 8 samples on this 32 pixel icon have a four pixel
                // stride. On the doubled display one peak spans several points.
                var recovered = Visit(visit, 1, out at, out box);
                if (recovered != VisitMatch.Single || at == null || Math.Abs(at[0] - 152) > 4 || Math.Abs(at[1] - 306) > 4)
                    wrong.Add("A distinct visit landmark did not recover: " + recovered + " " + box);
                visit.Run = new SkillsRun { Page = page };
                visit.Node = page.Node(1);
                var map = SkillsPlaces.Get(brain);
                map.Observe("pair", 1, 0, true, true, true, false, false, .3, .1, 3, 0, visit);
                map.Observe("pair", 2, .1, true, true, true, false, false, .3, .1, 3, 0, visit);
                map.ArmPoint(visit, at, FrameNumber(brain), 0);
                if (!map.Allows(visit)) wrong.Add("Fresh visit action refused.");
                brain.ObjectiveVersion++;
                if (map.Allows(visit)) wrong.Add("A queued visit survived an objective change.");
                map.ArmPoint(visit, at, FrameNumber(brain), 0);
                if (!map.Allows(visit)) wrong.Add("New visit after a goal change refused.");
                map.BreakContinuity();
                if (map.Allows(visit)) wrong.Add("A queued visit survived loss and return of focus.");
                front = IntPtr.Zero;
                if (Visit(visit, 1, out at, out box) != VisitMatch.Unreadable || at != null)
                    wrong.Add("Lost focus counted as evidence of absence.");
                front = window;
                Stopwatch took = new Stopwatch();
                for (int i = 0; i < 24; i++)
                {
                    offer(i % 2 == 0 ? 400 : -1);
                    took.Start();
                    tick();
                    took.Stop();
                }
                offer(400);
                tick();
                eyes.Signal();
                if (TryFind(brain, page, 1, out at)) wrong.Add("A stopped camera could still supply a landmark.");
                return "640x360 search + fixed image " + (took.Elapsed.TotalMilliseconds / 24).ToString("0.00") + " ms/tick";
            }
            finally
            {
                eyes.Stop();
                SkillsGuard.Front = saved;
            }
        }
#endif
    }

    // A skills job's eyes: GameWatch offers its window's latest frame, one thread reads it with each detector and twice
    // a second with Windows OCR, and brains read the boxes in screen pixels. A frame not read in time is dropped.
    internal sealed class SkillsEyes : ISkillsEyes
    {
        internal const int Wide = 640, WordsMost = 32;
        internal const double NoticeFor = 0.5, ReadEvery = 0.5, StaleAfter = 0.5;
        internal readonly int Rate;
        // Trimmed for a game's load: half its rate, and the words read once a second.
        internal static volatile bool Halved;
        internal int RateNow { get { return Halved ? Math.Max(1, Rate / 2) : Rate; } }
        internal readonly IntPtr Window;
        internal readonly List<ISkillsDetector> Detectors = new List<ISkillsDetector>();
        // The words on a frame; Windows OCR unless a check stands in.
        internal Func<SkillsFrame, List<SkillsSighting>> Read = OcrWords;
        internal int Found, Offered, Dropped, Reads, Masked;
        // Screen rectangles of the game's own interface (a minimap, a hotbar): a detector's box centred in one is dropped.
        // Words are kept there, since interface text is often what a reflex reads.
        private Rectangle[] masks = new Rectangle[0];
        internal void Mask(IEnumerable<Rectangle> areas) { lock (gate) masks = areas == null ? new Rectangle[0] : new List<Rectangle>(areas).ToArray(); }
        internal double ReadMs;
        internal Action<List<SkillsSighting>, bool, SkillsFrame, double, bool, List<SkillsSighting>> Evidence;
        internal Func<bool> WatchClicks;
        private SkillsClickView clickView;
        private Rectangle clickCovers;
        private int clickWidth, clickHeight;
        private long[] reference, sample;

        // The same label and box can survive a camera change. Check small areas including text edges to veto
        // stale clicks. This uses the existing capture and retains neither a frame nor a learning result.
        private void NoteView(SkillsFrame frame, Rectangle covers)
        {
            int width = frame.Width, height = frame.Height;
            int columns = (width + 11) / 12;
            int count = columns * ((height + 11) / 12);
            bool reset = clickView == null || clickCovers != covers || clickWidth != width || clickHeight != height;
            if (sample == null || sample.Length < count) sample = new long[count];
            byte[] data = frame.Bgra;
            int index = 0, different = 0;
            for (int top = 0; top < height; top += 12)
            {
                int bottom = Math.Min(height, top + 12);
                for (int left = 0; left < width; left += 12)
                {
                    int right = Math.Min(width, left + 12);
                    int red = 0, green = 0, blue = 0, edges = 0;
                    for (int y = top; y < bottom; y += 2)
                    {
                        int offset = y * frame.Stride + left * 4;
                        int previous = -1;
                        for (int x = left; x < right; x += 2, offset += 8)
                        {
                            int value = (data[offset] + data[offset + 1] * 2 + data[offset + 2]) >> 2;
                            blue += data[offset];
                            green += data[offset + 1];
                            red += data[offset + 2];
                            if (previous >= 0 && Math.Abs(previous - value) >= 32) edges++;
                            previous = value;
                        }
                    }
                    // Each channel sums at most 36 samples of 255.
                    sample[index] = ((long)red << 48) | ((long)green << 32) | ((long)blue << 16) | (long)(ushort)edges;
                    if (!reset)
                    {
                        long before = reference[index];
                        if (Math.Abs((before & 65535) - edges) >= 5 ||
                            Math.Abs((before >> 48) - red) >= 36 * 32 ||
                            Math.Abs(((before >> 32) & 65535) - green) >= 36 * 32 ||
                            Math.Abs(((before >> 16) & 65535) - blue) >= 36 * 32)
                            different++;
                    }
                    index++;
                }
            }
            // Tolerate a small moving pointer. Compare with the start of
            // this view, so gradual movement cannot drag a selection along.
            if (reset || different >= 4)
            {
                if (clickView != null) clickView.Changed = true;
                clickView = new SkillsClickView();
                clickCovers = covers;
                clickWidth = width;
                clickHeight = height;
                long[] old = reference;
                reference = sample;
                sample = old;
            }
            frame.ClickView = clickView;
        }

        private void ForgetView()
        {
            if (clickView != null) clickView.Changed = true;
            clickView = null;
            sample = reference = null;
        }
        private readonly object gate = new object();
        private readonly long origin = Stopwatch.GetTimestamp();
        private readonly AutoResetEvent ready = new AutoResetEvent(false);
        private readonly Stack<SkillsFrame> spares = new Stack<SkillsFrame>(new[] { new SkillsFrame(), new SkillsFrame() });
        private SkillsFrame waiting, reading = new SkillsFrame();
        private Rectangle waitingCovers, readingCovers;
        private double waitingAt = double.NegativeInfinity, readingAt = double.NegativeInfinity;
        private readonly Dictionary<string, KeyValuePair<double, double>> notices = new Dictionary<string, KeyValuePair<double, double>>();
        private List<SkillsSighting> words = new List<SkillsSighting>(), seen = new List<SkillsSighting>();
        private Rectangle seenCovers;
        private double seenFrom = double.NegativeInfinity, readAt = double.NegativeInfinity;
        private Thread thread;
        private volatile bool stopping;

        internal SkillsEyes(IntPtr window, int rate)
        {
            Window = window;
            Rate = Math.Max(1, Math.Min(60, rate));
            Clock = () => SecondsAt(Stopwatch.GetTimestamp());
        }

        // Seconds on its own clock; a check sets it by hand.
        internal Func<double> Clock;
        internal double Now { get { return Clock(); } }
        private double SecondsAt(long ticks) { return (ticks - origin) / (double)Stopwatch.Frequency; }
#if CHECKS
        // Exercise the real queue without starting a reader or taking a screenshot.
        internal static void CheckViews(List<string> wrong, List<string> checks)
        {
            var saved = SkillsGuard.Front;
            var eyes = new SkillsEyes(new IntPtr(0x6161), 30) { Clock = () => .1 };
            try
            {
                SkillsGuard.Front = () => eyes.Window;
                using (var pixels = new Bitmap(640, 360, PixelFormat.Format32bppArgb))
                {
                    Rectangle area = new Rectangle(0, 0, 640, 360);
                    using (var g = Graphics.FromImage(pixels)) g.Clear(Color.Red);
                    eyes.Offer(pixels, area);
                    if (eyes.waiting == null || eyes.waiting.ClickView != null) { wrong.Add("inactive click watch"); return; }
                    eyes.WatchClicks = () => true;
                    eyes.Offer(pixels, area);
                    var first = eyes.waiting.ClickView;
                    if (first == null) { wrong.Add("missing view"); return; }
                    var timer = Stopwatch.StartNew();
                    for (int i = 0; i < 200; i++) eyes.NoteView(eyes.waiting, area);
                    timer.Stop();
                    checks.Add("MEASURE click view 640x360 ms per frame " + (timer.Elapsed.TotalMilliseconds / 200).ToString("F3"));
                    using (var g = Graphics.FromImage(pixels)) g.FillRectangle(Brushes.Blue, 24, 24, 6, 6);
                    eyes.Offer(pixels, area);
                    if (first.Changed) wrong.Add("small pointer change lost the view");
                    using (var g = Graphics.FromImage(pixels)) g.FillRectangle(Brushes.Blue, 24, 24, 180, 36);
                    eyes.Offer(pixels, area);
                    var second = eyes.waiting.ClickView;
                    if (!first.Changed || second == first) wrong.Add("colour change missed while reader busy");
                    using (var g = Graphics.FromImage(pixels)) g.Clear(Color.Red);
                    eyes.Offer(pixels, area);
                    var last = eyes.waiting.ClickView;
                    if (!second.Changed || !first.Changed || last == first) wrong.Add("return restored an old view");
                    eyes.Signal();
                    if (!last.Changed) wrong.Add("stopped capture retained the view");
                }
            }
            finally { SkillsGuard.Front = saved; eyes.Stop(); }
        }

        internal static void CheckCapture(IntPtr window, Bitmap pixels, List<string> wrong)
        {
            double now = 0.4;
            SkillsEyes eyes = new SkillsEyes(window, 30) { Clock = () => now };
            try
            {
                Rectangle area = new Rectangle(0, 0, pixels.Width, pixels.Height), seen;
                long early = eyes.origin + Stopwatch.Frequency / 10, later = eyes.origin + Stopwatch.Frequency / 4;
                double captured;
                SkillsFrame snapshot = new SkillsFrame();
                // A capture started before an action at 0.2 s arrives after it.
                if (!eyes.OfferCapture(pixels, area, early) || !eyes.Snapshot(snapshot, out seen, out captured) ||
                    captured >= 0.2 || eyes.OfferCapture(pixels, area, 0) || eyes.OfferCapture(pixels, area, early) ||
                    !eyes.OfferCapture(pixels, area, later) || eyes.OfferCapture(pixels, area, early) ||
                    !eyes.Snapshot(snapshot, out seen, out captured) || captured <= 0.2 || eyes.Latest != 2)
                    wrong.Add("A delayed or repeated capture changed the order of visual evidence.");
                now = 1.0;
                if (eyes.HasFreshView || eyes.OfferCapture(pixels, area, later + 1))
                    wrong.Add("A queued picture was refreshed when delivered.");
            }
            finally { eyes.Stop(); }
        }
#endif
        internal Thread Thread { get { lock (gate) return thread; } }

        internal void Start()
        {
            lock (gate)
            {
                if (thread != null || stopping) return;
                thread = new Thread(Reading) { IsBackground = true, Name = "Skills eyes" };
                thread.Start();
            }
        }

        // Tells the thread to end, without waiting for it.
        internal void Signal()
        {
            lock (gate) { stopping = true; ForgetView(); }
            try { ready.Set(); }
            catch (ObjectDisposedException) { }
        }

        internal void Stop() { Stop(2000); }

        // Ends the thread within most ms and lets go of every frame; its signal goes once the thread has ended.
        internal void Stop(int most)
        {
            Thread ending;
            Signal();
            lock (gate) ending = thread;
            bool ended = ending == null || (ending != Thread.CurrentThread && ending.Join(Math.Max(0, most)));
            if (ended) ready.Close();
            lock (gate)
            {
                thread = null;
                waiting = reading = null;
                spares.Clear();
                seen = new List<SkillsSighting>();
                words = new List<SkillsSighting>();
                notices.Clear();
            }
        }

        // The latest frame of the window, covering this screen rectangle, copied 640 wide into a spare buffer. The
        // caller keeps its bitmap.
        internal void Offer(Bitmap frame, Rectangle covers)
        {
            Offer(frame, covers, Now, false);
        }

        // The session clock has one fixed origin. Converting a queued picture at delivery
        // must give the same time as converting it when capture started.
        internal bool OfferCapture(Bitmap frame, Rectangle covers, long captureStart)
        {
            return captureStart > 0 && captureStart >= origin && Offer(frame, covers, SecondsAt(captureStart), true);
        }

        private bool Offer(Bitmap frame, Rectangle covers, double captured, bool live)
        {
            if (frame == null || covers.Width <= 0 || covers.Height <= 0 || !Fresh(captured) || SkillsGuard.Front() != Window) return false;
            SkillsFrame into;
            lock (gate)
            {
                if (live && captured <= waitingAt) return false;
                // A spare, or else the frame still waiting, which this newer one replaces.
                if (spares.Count > 0) into = spares.Pop();
                else if (waiting != null) { into = waiting; waiting = null; Dropped++; }
                else return false;
            }
            bool copied = Copy(frame, into);
            lock (gate)
            {
                if (stopping) return false;
                if (!copied || !Fresh(captured) || live && (captured <= waitingAt || SkillsGuard.Front() != Window))
                { spares.Push(into); return false; }
                // Check even a frame that a busy reader will later drop.
                into.ClickView = null;
                if (WatchClicks != null && WatchClicks()) NoteView(into, covers);
                else if (clickView != null) ForgetView();
                into.Number = ++Offered;
                if (waiting != null) { Dropped++; spares.Push(waiting); }
                waiting = into;
                waitingCovers = covers;
                waitingAt = captured;
            }
            try { ready.Set(); }
            catch (ObjectDisposedException) { }
            return true;
        }

        // A GameSense moment, seen for half a second over the whole game.
        internal void Notice(string kind, double strength)
        {
            Notice(kind, strength, Now);
        }

        internal void NoticeCapture(string kind, double strength, long captureStart)
        {
            double captured = SecondsAt(captureStart);
            if (Fresh(captured)) Notice(kind, strength, captured);
        }

        private void Notice(string kind, double strength, double captured)
        {
            string label = kind == "hurt" || kind == "bar_drop" ? "hit" : kind;
            if (label != "flash" && label != "hit" && label != "cut" && label != "dark") return;
            lock (gate) notices[label] = new KeyValuePair<double, double>(captured, Math.Max(0, Math.Min(1, strength)));
        }

        // What is in view now, in screen pixels: nothing while the window is out of front or no frame came lately.
        public List<SkillsSighting> Labels()
        {
            List<SkillsSighting> all = new List<SkillsSighting>();
            if (SkillsGuard.Front() != Window) return all;
            lock (gate)
            {
                double now = Now;
                if (now < seenFrom || now - seenFrom > StaleAfter) return all;
                all.AddRange(seen);
                foreach (KeyValuePair<string, KeyValuePair<double, double>> notice in notices)
                    if (now - notice.Value.Key < NoticeFor)
                        all.Add(new SkillsSighting { Label = notice.Key, Score = notice.Value.Value, X = seenCovers.X, Y = seenCovers.Y, Width = seenCovers.Width, Height = seenCovers.Height });
            }
            return all;
        }

        // The latest read frame's boxes in screen pixels, in front or not, and how long ago that frame was offered; null
        // before any frame is read.
        internal List<SkillsSighting> Boxes(out double age)
        {
            lock (gate)
            {
                age = Now - seenFrom;
                return double.IsNegativeInfinity(seenFrom) ? null : new List<SkillsSighting>(seen);
            }
        }

        // The eyes never act; hands are their own hooks.
        public bool Act(string hook, Dictionary<string, object> values) { return false; }

        internal bool Fresh(double captured)
        {
            double age = Now - captured;
            return !stopping && age >= 0 && age <= StaleAfter;
        }

        // The waiting frame supersedes the one being read even while OCR is busy.
        // A buffer can go back to the spare pool only after this short sample ends.
        internal void Sample(SkillsCue cue, long after)
        {
            lock (gate)
            {
                SkillsFrame frame = waiting ?? reading;
                if (frame == null || frame.Number <= after || frame.Number <= cue.Last) return;
                if (Fresh(waiting != null ? waitingAt : readingAt)) cue.Observe(frame, waiting != null ? waitingCovers : readingCovers);
            }
        }

        internal bool StopReading(SkillsCue cue, long after)
        {
            lock (gate)
            {
                SkillsFrame frame = waiting ?? reading;
                if (frame == null || frame.Number <= after || !Fresh(waiting != null ? waitingAt : readingAt))
                    return false;
                if (frame.Number != cue.Last)
                {
                    if (!frame.HasContent()) return false;
                    cue.Observe(frame, waiting != null ? waitingCovers : readingCovers);
                }
                return true;
            }
        }

        // One reusable copy per interested brain. Release the pool lock before searching.
        internal bool Snapshot(SkillsFrame copy, out Rectangle covers, out double captured)
        {
            lock (gate)
            {
                SkillsFrame frame = waiting ?? reading;
                covers = waiting != null ? waitingCovers : readingCovers;
                captured = waiting != null ? waitingAt : readingAt;
                if (frame == null || frame.Number <= copy.Number || !Fresh(captured) || frame.Height > 4096) return false;
                int length = frame.Stride * frame.Height;
                if (copy.Bgra == null || copy.Bgra.Length < length) copy.Bgra = new byte[length];
                Buffer.BlockCopy(frame.Bgra, 0, copy.Bgra, 0, length);
                copy.Width = frame.Width;
                copy.Height = frame.Height;
                copy.Stride = frame.Stride;
                copy.Number = frame.Number;
                return true;
            }
        }

        internal long Latest { get { lock (gate) return Offered; } }
        internal bool HasFreshView
        {
            get { lock (gate) return Offered > 0 && Fresh(waiting != null ? waitingAt : readingAt); }
        }

        private void Reading()
        {
            while (true)
            {
                ready.WaitOne(250);
                SkillsFrame frame;
                Rectangle covers;
                double offered;
                lock (gate)
                {
                    if (stopping) return;
                    if (waiting == null) continue;
                    frame = waiting;
                    waiting = null;
                    covers = waitingCovers;
                    offered = waitingAt;
                    if (reading != null) spares.Push(reading);
                    reading = frame;
                    readingCovers = covers;
                    readingAt = offered;
                }
                // Out of front its labels are never read, so neither the detectors nor OCR run.
                if (SkillsGuard.Front() != Window) continue;
                List<SkillsSighting> found = new List<SkillsSighting>();
                var detectors = Detectors.ToArray();
                bool complete = detectors.Length > 0;
                foreach (ISkillsDetector detector in detectors)
                {
                    try
                    {
                        if (detector is SkillsCard && !SkillsCard.Ready) complete = false;
                        List<SkillsSighting> boxes = detector.Find(frame);
                        if (boxes == null) complete = false;
                        else found.AddRange(boxes);
                    }
                    catch (Exception caught) { complete = false; DesktopNeon.Brain.Caught(caught); }
                }
                // Keep the full fresh word list for this observation only. A
                // small word falling below the display limit did not disappear.
                List<SkillsSighting> fullRead = null;
                bool freshWords = false;
                if (Now - readAt >= (Halved ? ReadEvery * 2 : ReadEvery) && Read != null)
                {
                    readAt = Now;
                    Stopwatch took = Stopwatch.StartNew();
                    List<SkillsSighting> read = null;
                    try { read = Read(frame); }
                    catch (Exception caught) { DesktopNeon.Brain.Caught(caught); }
                    ReadMs = took.Elapsed.TotalMilliseconds;
                    Reads++;
                    if (read != null)
                    {
                        read.Sort((a, b) => (b.Width * b.Height).CompareTo(a.Width * a.Height));
                        if (read.Count > 0) fullRead = read;
                        words = read.Count > WordsMost ? read.GetRange(0, WordsMost) : read;
                        freshWords = true;
                    }
                }
                int detected = found.Count, masked = 0;
                found.AddRange(words);
                List<SkillsSighting> placed = new List<SkillsSighting>(found.Count);
                double sx = (double)covers.Width / frame.Width, sy = (double)covers.Height / frame.Height;
                Rectangle[] hidden;
                lock (gate) hidden = masks;
                for (int i = 0; i < found.Count; i++)
                {
                    SkillsSighting s = found[i];
                    if (s == null) continue;
                    SkillsSighting at = new SkillsSighting { Label = s.Label, Score = s.Score, X = covers.X + s.X * sx, Y = covers.Y + s.Y * sy, Width = s.Width * sx, Height = s.Height * sy };
                    if (i < detected && Inside(hidden, at.X + at.Width / 2, at.Y + at.Height / 2)) { masked++; continue; }
                    placed.Add(at);
                }
                if (Evidence != null && Fresh(offered) && SkillsGuard.Front() == Window)
                    Evidence(placed, freshWords, frame, offered, complete && masked == 0, fullRead);
                lock (gate)
                {
                    if (stopping) return;
                    seen = placed;
                    Masked += masked;
                    seenCovers = covers;
                    seenFrom = offered;
                    Found++;
                }
            }
        }

        private static bool Inside(Rectangle[] areas, double x, double y)
        {
            foreach (Rectangle area in areas) if (x >= area.Left && x < area.Right && y >= area.Top && y < area.Bottom) return true;
            return false;
        }

        // The frame 640 wide (or its own width when narrower), height to match, into the buffer's own bytes.
        internal static bool Copy(Bitmap frame, SkillsFrame into)
        {
            int width = Math.Min(Wide, frame.Width), height = Math.Max(1, (int)Math.Round((double)frame.Height * width / frame.Width));
            int stride = width * 4;
            if (into.Bgra == null || into.Bgra.Length < stride * height) into.Bgra = new byte[stride * height];
            try
            {
                Bitmap source = frame;
                Bitmap small = null;
                try
                {
                    if (frame.Width != width || frame.Height != height || frame.PixelFormat != PixelFormat.Format32bppArgb)
                    {
                        small = new Bitmap(width, height, PixelFormat.Format32bppArgb);
                        using (Graphics g = Graphics.FromImage(small))
                        {
                            g.CompositingMode = CompositingMode.SourceCopy;
                            g.InterpolationMode = InterpolationMode.Bilinear;
                            g.PixelOffsetMode = PixelOffsetMode.Half;
                            g.DrawImage(frame, new Rectangle(0, 0, width, height), new Rectangle(0, 0, frame.Width, frame.Height), GraphicsUnit.Pixel);
                        }
                        source = small;
                    }
                    BitmapData locked = source.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                    try { for (int row = 0; row < height; row++) Marshal.Copy(IntPtr.Add(locked.Scan0, row * locked.Stride), into.Bgra, row * stride, stride); }
                    finally { source.UnlockBits(locked); }
                }
                finally { if (small != null) small.Dispose(); }
                into.Width = width;
                into.Height = height;
                into.Stride = stride;
                return true;
            }
            catch (ArgumentException) { return false; }
            catch (ExternalException) { return false; }
            catch (ObjectDisposedException) { return false; }
        }

        // Windows OCR's words as labels "word:<text>", each with its own box. A picture is made for the read and let go.
        internal void WatchCampaign(Action<List<string>> observe)
        {
            Read = delegate(SkillsFrame frame)
            {
                double captured = readingAt;
                return OcrWords(frame, delegate(List<string> lines)
                {
                    if (Fresh(captured) && SkillsGuard.Front() == Window) observe(lines);
                });
            };
        }

        private static List<SkillsSighting> OcrWords(SkillsFrame frame) { return OcrWords(frame, null); }

        private static List<SkillsSighting> OcrWords(SkillsFrame frame, Action<List<string>> observe)
        {
            if (!Ocr.Ready) return null;
            List<SkillsSighting> found = new List<SkillsSighting>();
            using (Bitmap picture = new Bitmap(frame.Width, frame.Height, PixelFormat.Format32bppArgb))
            {
                BitmapData locked = picture.LockBits(new Rectangle(0, 0, frame.Width, frame.Height), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
                try { for (int row = 0; row < frame.Height; row++) Marshal.Copy(frame.Bgra, row * frame.Stride, IntPtr.Add(locked.Scan0, row * locked.Stride), frame.Width * 4); }
                finally { picture.UnlockBits(locked); }
                foreach (ReadWord word in Ocr.Words(picture, 2, 400, observe))
                {
                    string text = (word.Text ?? "").Trim().ToLowerInvariant();
                    if (text.Length == 0) continue;
                    found.Add(new SkillsSighting { Label = "word:" + text, Score = 1, X = word.Box.X, Y = word.Box.Y, Width = word.Box.Width, Height = word.Box.Height });
                }
            }
            return found;
        }
    }
}
