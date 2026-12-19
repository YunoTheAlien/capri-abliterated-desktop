using System;
using System.Collections.Generic;

namespace CapriDesktop
{
    // His moves (Lachy, 0.9.7): a worn skin's named strips, played by name like her own animations. Ours chain them:
    // a step in, one of its works at random, a step out, then back to idle; a stop part way plays the step out.
    internal sealed partial class Companion
    {
        private Clip[] moveClips = new Clip[0];
        private readonly Dictionary<string, Clip[]> moveParts = new Dictionary<string, Clip[]>();
        private readonly List<Clip> moveChain = new List<Clip>();
        private static readonly Random moveDice = new Random();

        private void RebuildMoves()
        {
            Mods.SkinMove[] moves = Mods.MovesNow;
            Clip[] was = moveClips;
            List<Clip> made = new List<Clip>();
            Dictionary<string, Clip[]> parts = new Dictionary<string, Clip[]>();
            foreach (Mods.SkinMove move in moves)
            {
                // [0] the step in or null, [1] the step out or null, then the works; the first work carries the move's name.
                List<Clip> mine = new List<Clip> { null, null };
                for (int w = 0; w < move.Works.Count; w++)
                {
                    Clip work = Clip.Move(w == 0 ? move.Name : move.Name + "/" + (w + 1), move.Works[w].Key, move.Works[w].Value, move.Fps, move.Loop, idle);
                    mine.Add(work);
                    made.Add(work);
                }
                if (move.In.Key != null) { mine[0] = Clip.Move(move.Name + "/in", move.In.Key, move.In.Value, move.Fps, false, idle); made.Add(mine[0]); }
                if (move.Out.Key != null) { mine[1] = Clip.Move(move.Name + "/out", move.Out.Key, move.Out.Value, move.Fps, false, idle); made.Add(mine[1]); }
                parts[move.Name] = mine.ToArray();
            }
            moveClips = made.ToArray();
            moveParts.Clear();
            foreach (KeyValuePair<string, Clip[]> one in parts) moveParts[one.Key] = one.Value;
            if (clip != null && clip.IsMove)
            {
                string playing = clip.Title;
                Clip same = Array.Find(moveClips, each => each.Title == playing);
                // The rest of its chain swaps to the new clips too, loaded, so nothing still to play is one dropped below.
                bool whole = same != null;
                for (int i = 0; whole && i < moveChain.Count; i++)
                {
                    string title = moveChain[i].Title;
                    Clip now = Array.Find(moveClips, each => each.Title == title);
                    if (now == null) whole = false; else moveChain[i] = now;
                }
                if (whole) { foreach (Clip part in moveChain) part.Load(false); same.Load(false); clip = same; }
                else { moveChain.Clear(); Play(idle); }
            }
            foreach (Clip old in was) old.Drop();
            DropSlot();
        }

        private Clip MoveClip(string name)
        {
            foreach (Clip move in moveClips) if (move.Title == name) return move;
            return null;
        }

        // The move a clip belongs to: "wave" for wave, wave/in, wave/2 and wave/out.
        private static string MoveOf(Clip part)
        {
            string title = part == null ? "" : part.Title;
            int slash = title.IndexOf('/');
            return slash < 0 ? title : title.Substring(0, slash);
        }

        private string PlayMove(Clip move)
        {
            EndWalk();
            if (riding) StopRide();
            if (hanging) LetGo();
            else if (seat != null) StandUp();
            danceAsked = false;
            danceHeld = musicOn;
            Clip[] parts;
            moveChain.Clear();
            if (moveParts.TryGetValue(move.Title, out parts))
            {
                if (parts[0] != null) moveChain.Add(parts[0]);
                moveChain.Add(parts[2 + moveDice.Next(parts.Length - 2)]);
                if (parts[1] != null) moveChain.Add(parts[1]);
            }
            else moveChain.Add(move);
            foreach (Clip part in moveChain) part.Load(false);
            Clip first = moveChain[0];
            moveChain.RemoveAt(0);
            Play(first);
            frames.Start();
            RenderFrame();
            string said = move.Title.Replace('_', ' ');
            return move.Loops ? "Doing my " + said + ". Tell me to stop when you've had enough." : "Doing my " + said + ".";
        }

        // At the end of a move's part: the next in its chain, or null for back to idle. A looping work keeps going.
        private Clip NextInMove()
        {
            if (moveChain.Count == 0) return null;
            Clip next = moveChain[0];
            moveChain.RemoveAt(0);
            return next;
        }

        // When it plays (201): a move set to fill one of her states is drawn in place of her clip while that state runs. Her
        // clip goes on underneath, so everything asking what she is doing still sees her sleep, her perch and so on.
        private Clip slotKey;
        private Mods.SkinMove[] slotSource;
        private bool slotBored, slotUsesBored;
        private Clip[] slotParts;
        private Clip slotNow, slotTalk;
        private double slotStart;
        private readonly List<Clip> slotMade = new List<Clip>();

        // Base states for this clip. A bored check-in matters only if it adds a move to the choices below.
        private List<string> StatesNow()
        {
            List<string> states = new List<string>();
            if (clip == null) return states;
            bool lain = clip == laydown || clip == laydownSleep, seated = clip == perch || clip == perchSleep || clip == perchDance;
            if (!lain && !seated && clip != idle && clip != sleep && clip != walk && clip != dance) return states;
            if (Asleep) states.Add("sleeping");
            if (clip == dance || clip == perchDance) states.Add("music");
            if (clip == walk) states.Add("walking");
            if (lain) states.Add("lying down");
            if (seated) states.Add("sitting");
            if (clip == idle) states.Add("idle");
            return states;
        }

        // Keep the current loop until the clip, model or eligible moves change. This includes a roll of her own pose.
        private void PickSlot(Mods.SkinMove[] moves, double now)
        {
            DropSlot();
            slotSource = moves;
            slotKey = clip;
            slotBored = boredAsk;
            List<string> states = StatesNow();
            if (states.Count == 0) return;
            bool canBeBored = clip == idle || clip == perch || clip == laydown;
            List<Mods.SkinMove> always = new List<Mods.SkinMove>(), turns = new List<Mods.SkinMove>();
            foreach (Mods.SkinMove move in moves)
            {
                if (move.Seated && clip != perch) continue;
                if (!Array.Exists(move.When, states.Contains))
                {
                    if (!canBeBored || Array.IndexOf(move.When, "bored") < 0) continue;
                    slotUsesBored = true;
                    if (!slotBored) continue;
                }
                (move.Rotation ? turns : always).Add(move);
            }
            Mods.SkinMove picked = always.Count > 0 ? always[moveDice.Next(always.Count)] : null;
            if (picked == null && turns.Count > 0) { int roll = moveDice.Next(turns.Count + 1); if (roll < turns.Count) picked = turns[roll]; }
            if (picked == null) return;
            // Placed as the clip it fills: on a ledge as her perch, lying as her laydown.
            Clip like = states.Contains("lying down") ? laydown : states.Contains("sitting") ? perch : idle;
            List<Clip> parts = new List<Clip>();
            parts.Add(picked.In.Key != null ? Clip.Move(picked.Name + "/in", picked.In.Key, picked.In.Value, picked.Fps, false, like) : null);
            for (int w = 0; w < picked.Works.Count; w++) parts.Add(Clip.Move(w == 0 ? picked.Name : picked.Name + "/" + (w + 1), picked.Works[w].Key, picked.Works[w].Value, picked.Fps, picked.Loop, like));
            foreach (Clip part in parts) if (part != null) { part.Load(false); slotMade.Add(part); }
            if (picked.Talk != null)
            {
                slotTalk = Clip.Move(picked.Name + "_talk", picked.Talk, picked.Frames, picked.Fps, true, like);
                slotMade.Add(slotTalk);
                slotTalk.Warm(false);
            }
            slotParts = parts.ToArray();
            slotNow = slotParts[0] ?? slotParts[1 + moveDice.Next(slotParts.Length - 1)];
            slotStart = now;
        }

        // The slot's part and cell to draw now, or null for her own clip. Its step in plays once, then its works, a new one
        // at random each time one ends; a looping work goes on. Its state ending brings her own clip straight back.
        private Clip SlotPart(double now, out int cell)
        {
            cell = 0;
            Mods.SkinMove[] moves = Mods.MovesNow;
            if (moves.Length == 0) { if (slotSource != null) DropSlot(); return null; }
            if (slotSource != moves || slotKey != clip || (slotUsesBored && slotBored != boredAsk)) PickSlot(moves, now);
            if (slotNow == null) return null;
            // In ticks: a held frame shows for its ticks, so a pass ends at Ticks.
            int index = Math.Max(0, (int)((now - slotStart) * slotNow.Fps)), ticks = slotNow.Ticks;
            if (index >= ticks)
            {
                if (slotNow.Loops && slotNow != slotParts[0]) index %= ticks;
                else { slotNow = slotParts[1 + moveDice.Next(slotParts.Length - 1)]; slotStart = now; index = 0; }
            }
            cell = slotNow.CellAt(Math.Min(index, slotNow.Ticks - 1));
            if (slotTalk != null && TalkingNow)
            {
                slotTalk.Load(false);
                return slotTalk;
            }
            return slotNow;
        }

        private void DropSlot()
        {
            foreach (Clip made in slotMade) made.Drop();
            slotMade.Clear();
            slotParts = null;
            slotNow = null;
            slotTalk = null;
            slotKey = null;
            slotSource = null;
            slotUsesBored = false;
        }

        // Stopped part way: its step out still plays, then idle.
        private bool StopMove()
        {
            Clip[] parts;
            moveChain.Clear();
            if (clip == null || !clip.IsMove || !moveParts.TryGetValue(MoveOf(clip), out parts) || parts[1] == null || clip == parts[1]) return false;
            Play(parts[1]);
            return true;
        }

#if CHECKS
        // A skin with two moves: they install, are named to her brain, play by her words, a one-shot ends at idle, a looping
        // one stops on its words, a bad move name is refused, and taking the skin off takes its moves.
        private void SmokeSkinMoves(List<string> checks, string output)
        {
            Mods mods = ModList;
            System.Drawing.Size cell = Mods.MoveCell;
            Func<string, int, byte[]> strip = delegate(string unused, int count)
            {
                using (System.Drawing.Bitmap made = new System.Drawing.Bitmap(cell.Width * count, cell.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
                using (System.IO.MemoryStream png = new System.IO.MemoryStream())
                {
                    using (System.Drawing.Graphics paper = System.Drawing.Graphics.FromImage(made)) paper.Clear(System.Drawing.Color.FromArgb(255, 0, 200, 200));
                    made.Save(png, System.Drawing.Imaging.ImageFormat.Png);
                    return png.ToArray();
                }
            };
            Func<string, string, Dictionary<string, byte[]>, string> pack = delegate(string id, string json, Dictionary<string, byte[]> files)
            {
                string file = System.IO.Path.Combine(output, id + Mods.SkinExtension);
                if (System.IO.File.Exists(file)) System.IO.File.Delete(file);
                using (System.IO.Compression.ZipArchive zip = System.IO.Compression.ZipFile.Open(file, System.IO.Compression.ZipArchiveMode.Create))
                {
                    System.IO.Compression.ZipArchiveEntry details = zip.CreateEntry("skin.json");
                    using (System.IO.Stream into = details.Open()) { byte[] bytes = System.Text.Encoding.UTF8.GetBytes(json); into.Write(bytes, 0, bytes.Length); }
                    foreach (KeyValuePair<string, byte[]> one in files)
                    {
                        System.IO.Compression.ZipArchiveEntry entry = zip.CreateEntry(one.Key);
                        using (System.IO.Stream into = entry.Open()) into.Write(one.Value, 0, one.Value.Length);
                    }
                }
                return file;
            };
            List<string> wrong = new List<string>();
            Mod skin = null;
            try
            {
                string good = pack("skin-moves", "{\"format\":1,\"id\":\"skin-moves\",\"name\":\"Moves\",\"moves\":[{\"name\":\"test_wave\",\"strip\":\"test_wave.png\",\"fps\":24},{\"name\":\"test_spin\",\"loop\":true},{\"name\":\"test_fight\",\"in\":\"test_fight_in.png\",\"works\":[\"test_swing.png\",\"test_chop.png\"],\"out\":\"test_fight_out.png\"}]}",
                    new Dictionary<string, byte[]> { { "test_wave.png", strip("wave", 8) }, { "test_spin.png", strip("spin", 6) }, { "test_fight_in.png", strip("in", 3) }, { "test_swing.png", strip("swing", 4) }, { "test_chop.png", strip("chop", 5) }, { "test_fight_out.png", strip("out", 2) } });
                skin = mods.ImportWorn(good);
                RebuildMoves();
                Mods.SkinMove[] now = Mods.MovesNow;
                Mods.SkinMove wave = Array.Find(now, one => one.Name == "test_wave"), spin = Array.Find(now, one => one.Name == "test_spin");
                if (skin == null || wave == null || spin == null || wave.Frames != 8 || wave.Fps != 24 || wave.Loop || spin.Frames != 6 || spin.Fps != Mods.MoveFps || !spin.Loop)
                    wrong.Add("the skin's moves didn't load from its skin.json: " + now.Length);
                ToolArguments asked = new ToolArguments { Name = "test_wave" };
                if (!Hands.Valid("animate", asked) || Hands.AnimationFor("do your test wave") != "test_wave" || Hands.AnimationFor("stop the test spin") != "stop_dancing")
                    wrong.Add("her tools didn't take the moves by name or by their words");
                string said = Animate("test_wave");
                if (clip == null || !clip.IsMove || clip.Title != "test_wave" || said != "Doing my test wave.") wrong.Add("a move didn't play: " + said);
                said = Animate("test_spin");
                if (!clip.IsMove || !clip.Loops || Animate("stop_dancing") != "Stopped my test spin." || clip.IsMove) wrong.Add("a looping move didn't stop: " + said);
                // The chain: step in first, then a work, then the step out, then idle; stopped part way it plays the step out.
                said = Animate("test_fight");
                bool stepsIn = clip != null && clip.Title == "test_fight/in";
                Clip work = NextInMove(), stepOut = NextInMove(), after = NextInMove();
                if (!stepsIn || work == null || (work.Title != "test_fight" && work.Title != "test_fight/2") || stepOut == null || stepOut.Title != "test_fight/out" || after != null)
                    wrong.Add("a chained move didn't run step in, a work, step out: " + (clip == null ? "none" : clip.Title) + ", " + (work == null ? "none" : work.Title) + ", " + (stepOut == null ? "none" : stepOut.Title));
                Animate("test_fight");
                if (Animate("stop_dancing") != "Stopped my test fight." || clip == null || clip.Title != "test_fight/out") wrong.Add("a chained move stopped part way didn't play its step out");
                string bad = pack("skin-badmove", "{\"format\":1,\"id\":\"skin-badmove\",\"name\":\"Bad\",\"moves\":[{\"name\":\"idle\"}]}", new Dictionary<string, byte[]> { { "idle_move.png", strip("x", 2) } });
                try { mods.Import(bad, null); wrong.Add("a move named after one of hers was taken"); }
                catch (ModException) { }
                mods.Set(skin, false, null);
                RebuildMoves();
                if (Mods.MovesNow.Length != 0 || MoveClip("test_wave") != null || Hands.Valid("animate", asked)) wrong.Add("taking the skin off left its moves");
            }
            catch (Exception error) { wrong.Add(error.GetType().Name + ": " + error.Message); }
            finally
            {
                try { if (skin != null) mods.Remove(skin); } catch (Exception) { }
                RebuildMoves();
                Play(idle);
            }
            if (wrong.Count > 0) throw new Exception("His skin moves: " + string.Join("; ", wrong.ToArray()));
            checks.Add("PASS his skin moves: a skin's moves install, are named to her brain, play by her words, a looping one stops on its words, a chained one runs step in, a work at random and step out and plays its step out when stopped, one named after hers is refused, and taking the skin off takes them");
        }

        // When it plays: an override in her idle's place with her clip still idle, its step in first; rotation taking turns;
        // a state she can't be in refused; the skin off bringing her own clip back.
        private void SmokeSkinSlots(List<string> checks, string output)
        {
            Mods mods = ModList;
            System.Drawing.Size cell = Mods.MoveCell;
            Func<int, byte[]> strip = delegate(int count)
            {
                using (System.Drawing.Bitmap made = new System.Drawing.Bitmap(cell.Width * count, cell.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
                using (System.IO.MemoryStream png = new System.IO.MemoryStream())
                {
                    using (System.Drawing.Graphics paper = System.Drawing.Graphics.FromImage(made)) paper.Clear(System.Drawing.Color.FromArgb(255, 200, 0, 200));
                    made.Save(png, System.Drawing.Imaging.ImageFormat.Png);
                    return png.ToArray();
                }
            };
            Func<string, string, Dictionary<string, byte[]>, string> pack = delegate(string id, string json, Dictionary<string, byte[]> files)
            {
                string file = System.IO.Path.Combine(output, id + Mods.SkinExtension);
                if (System.IO.File.Exists(file)) System.IO.File.Delete(file);
                using (System.IO.Compression.ZipArchive zip = System.IO.Compression.ZipFile.Open(file, System.IO.Compression.ZipArchiveMode.Create))
                {
                    System.IO.Compression.ZipArchiveEntry details = zip.CreateEntry("skin.json");
                    using (System.IO.Stream into = details.Open()) { byte[] bytes = System.Text.Encoding.UTF8.GetBytes(json); into.Write(bytes, 0, bytes.Length); }
                    foreach (KeyValuePair<string, byte[]> one in files)
                    {
                        System.IO.Compression.ZipArchiveEntry entry = zip.CreateEntry(one.Key);
                        using (System.IO.Stream into = entry.Open()) into.Write(one.Value, 0, one.Value.Length);
                    }
                }
                return file;
            };
            List<string> wrong = new List<string>();
            Mod skin = null, turns = null;
            bool boredWas = boredAsk;
            string speechWas = speech;
            try
            {
                boredAsk = false;
                speech = null;
                Play(idle);
                System.Drawing.Size sheet = ArtSize("Capri.Sprite.perch.png");
                cell = new System.Drawing.Size(sheet.Width / perch.Count, sheet.Height);
                byte[] seated = strip(12);
                cell = Mods.MoveCell;
                string good = pack("skin-slots", "{\"format\":1,\"id\":\"skin-slots\",\"name\":\"Slots\",\"moves\":[{\"name\":\"test_sway\",\"in\":\"test_sway_in.png\",\"loop\":true,\"when\":[\"idle\",\"walking\"],\"mode\":\"override\"},{\"name\":\"test_nap\",\"when\":[\"sleeping\"]},"
                    + "{\"name\":\"perch_test\",\"when\":[\"sitting\"],\"seated\":true,\"loop\":true,\"fps\":20,\"talk\":\"perch_test_talk.png\"}]}",
                    new Dictionary<string, byte[]> { { "test_sway.png", strip(6) }, { "test_sway_in.png", strip(3) }, { "test_nap.png", strip(4) },
                        { "perch_test.png", seated }, { "perch_test_talk.png", seated } });
                skin = mods.ImportWorn(good);
                RebuildMoves();
                Mods.SkinMove sway = Array.Find(Mods.MovesNow, one => one.Name == "test_sway");
                if (sway == null || sway.Rotation || Array.IndexOf(sway.When, "idle") < 0 || Array.IndexOf(sway.When, "walking") < 0) wrong.Add("a move's when and mode didn't load");
                double start = clock.Elapsed.TotalSeconds;
                int at;
                Clip drawn = SlotPart(start, out at);
                if (drawn == null || drawn.Title != "test_sway/in" || clip != idle) wrong.Add("an override set to idle didn't step in while her clip stayed idle: " + (drawn == null ? "her own" : drawn.Title));
                double workStart = start + 3.0 / sway.Fps + 0.01;
                drawn = SlotPart(workStart, out at);
                if (drawn == null || drawn.Title != "test_sway") wrong.Add("the step in didn't go on to its work: " + (drawn == null ? "her own" : drawn.Title));
                drawn = SlotPart(workStart + 20.5 / sway.Fps, out at);
                if (drawn == null || drawn.Title != "test_sway" || at >= 6) wrong.Add("a looping work didn't go round: " + at);
                boredAsk = true;
                Clip same = SlotPart(workStart + 21.5 / sway.Fps, out at);
                if (same != drawn || at != 3) wrong.Add("a check-in changed the idle loop at frame 3, got " + at + " (same clip " + (same == drawn) + ")");
                boredAsk = false;
                RenderFrame();
                if (drawnClip == null || MoveOf(drawnClip) != "test_sway" || clip != idle) wrong.Add("her frame didn't draw the move in her idle's place: " + (drawnClip == null ? "none" : drawnClip.Title));
                if (StatesNow().Contains("sleeping")) wrong.Add("standing, she counted as sleeping");
                // A seated loop keeps its place through a check-in, speech and the next lap.
                clip = perch;
                Clip seatPose = SlotPart(start, out at);
                if (seatPose == null || seatPose.Title != "perch_test") wrong.Add("the seated override was missed");
                boredAsk = true;
                if (SlotPart(start + 0.26, out at) != seatPose || at != 5) wrong.Add("a seated check-in lost frame 5, got " + at);
                boredAsk = false;
                speech = "test";
                Clip speaking = SlotPart(start + 0.51, out at);
                if (speaking == null || speaking.Title != "perch_test_talk" || at != 10) wrong.Add("speech lost seated frame 10, got " + at);
                speech = null;
                if (SlotPart(start + 0.76, out at) != seatPose || at != 3) wrong.Add("the second lap lost seated frame 3, got " + at);
                clip = perchDance;
                if (SlotPart(start + 1, out at) != null) wrong.Add("a seated pose displaced music");
                clip = perchSleep;
                drawn = SlotPart(start + 2, out at);
                if (drawn == null || drawn.Title != "test_nap") wrong.Add("a seated pose displaced sleep");
                Play(idle);
                // Taking turns: over many picks, a move in rotation and her own clip both come up.
                string rotation = pack("skin-turns", "{\"format\":1,\"id\":\"skin-turns\",\"name\":\"Turns\",\"moves\":[{\"name\":\"test_turn\",\"when\":[\"idle\"],\"mode\":\"rotation\"},{\"name\":\"test_bored\",\"when\":[\"bored\"],\"loop\":true}]}",
                    new Dictionary<string, byte[]> { { "test_turn.png", strip(4) }, { "test_bored.png", strip(5) } });
                mods.Set(skin, false, null);
                turns = mods.ImportWorn(rotation);
                RebuildMoves();
                boredAsk = true;
                drawn = SlotPart(start, out at);
                if (drawn == null || drawn.Title != "test_bored") wrong.Add("the special bored override was missed");
                boredAsk = false;
                if (SlotPart(start + 0.1, out at) == drawn) wrong.Add("the bored override remained after the check-in");
                int moved = 0, own = 0;
                for (int i = 0; i < 40; i++) { slotKey = null; if (SlotPart(start, out at) != null) moved++; else own++; }
                if (moved == 0 || own == 0) wrong.Add("rotation didn't take turns with her own clip: " + moved + " moves, " + own + " hers");
                string bad = pack("skin-badwhen", "{\"format\":1,\"id\":\"skin-badwhen\",\"name\":\"Bad\",\"moves\":[{\"name\":\"test_fly\",\"when\":[\"flying\"]}]}", new Dictionary<string, byte[]> { { "test_fly.png", strip(2) } });
                try { mods.Import(bad, null); wrong.Add("a move set to a state she can't be in was taken"); }
                catch (ModException) { }
                mods.Set(turns, false, null);
                RebuildMoves();
                if (SlotPart(start, out at) != null) wrong.Add("taking the skin off left its move in her slot");
            }
            catch (Exception error) { wrong.Add(error.GetType().Name + ": " + error.Message); }
            finally
            {
                try { if (skin != null) mods.Remove(skin); } catch (Exception) { }
                boredAsk = boredWas;
                speech = speechWas;
                try { if (turns != null) mods.Remove(turns); } catch (Exception) { }
                RebuildMoves();
                Play(idle);
            }
            if (wrong.Count > 0) throw new Exception("When it plays: " + string.Join("; ", wrong.ToArray()));
            checks.Add("PASS when it plays: a move set to her idle is drawn in its place while her clip stays idle, its step in first and its loop continuing through a check-in unless a special bored move takes over; rotation takes turns with her own clip; a state she can't be in is refused; taking the skin off brings her own clip back");
        }
#endif
    }
}
