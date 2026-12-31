using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using System.IO.Compression;
using System.Text;
#if CROSS
using Companion = DesktopNeon.Pet;
using Size = Avalonia.PixelSize;
#else
using System.Drawing;
using System.Drawing.Imaging;
#endif

namespace DesktopNeon
{
    internal sealed partial class Mods
    {
        internal const string SkinExtension = ".neon-skin";
        // A wearables pack: items and their pictures over any model pack, no strips of its own.
        internal const string WearExtension = ".neon-wear";
        internal static bool PackKind(string kind) { return string.Equals(kind, SkinExtension, StringComparison.OrdinalIgnoreCase) || string.Equals(kind, WearExtension, StringComparison.OrdinalIgnoreCase); }
        private const long LargestSkin = 96L * 1024 * 1024;
        private const long LargestUnpacked = 256L * 1024 * 1024;
        private const long LargestPicture = 32L * 1024 * 1024;
        // A pack's stories: hers run to about 1.5 MB.
        private const long LargestLore = 4L * 1024 * 1024;
        private const int MostEntries = 64;
        private const string SkinDetails = "skin.json";
        // Skins made before her artist's standing set hold idle.png in her old 16 cells of 240 by 384, and they still draw in those.
        internal const int OldIdleWide = 3840, OldIdleHigh = 384;
        // Legacy stand's hover tip, the same on every platform: Lachy's line, his spelling, and nothing else.
        internal const string LegacyTip = "Incase it broke your mod, soz!";
        // Legacy stand's art is her own strip from 0.8.5, in those same old cells. Skins are read first: a skin's idle_legacy.png
        // for Legacy stand, so one skin can carry both stands, then its idle.png, which wins over hers either way.
        internal static string StandArt(string name, bool legacy) { return legacy && name == "Neon.Sprite.idle.png" ? "Neon.Sprite.idle_legacy.png" : name; }

        // His frames (Lachy, 0.9.7): a skin's strip can be any whole number of her cells wide, up to 240, at its own fps up to
        // 60; her mouth, idle mouth, form and click keep her counts.
        internal const int MostFrames = 240, WidestStrip = 32767, FastestFps = 60;
        internal static readonly string[] FixedFrames = { "mouth", "idle_mouth", "form", "click" };
        private static readonly Dictionary<string, int> ownFrames = new Dictionary<string, int>();
        private static volatile Dictionary<string, int> rates = new Dictionary<string, int>();
        private static volatile Dictionary<string, int[]> holds = new Dictionary<string, int[]>();
        // Her perch cells' seat row, and the worn model pack's when it names its own.
        internal const int OwnSeat = 260;
        private static volatile int packSeat;
        private static volatile Dictionary<string, string> sameAs = new Dictionary<string, string>(StringComparer.Ordinal);

        // The strip the worn model pack draws this one from, or null.
        internal static string SameAs(string strip)
        {
            string from;
            return sameAs.TryGetValue(StripOf(strip), out from) ? from : null;
        }

        // How far a model pack's perch art is moved down, as a share of her size, so its seat sits on hers.
        internal static float SeatShift { get { int seat = packSeat; return seat > 0 && seat < OldIdleHigh ? (OwnSeat - seat) / (float)OldIdleHigh : 0; } }

        internal static string StripOf(string name)
        {
            string strip = name ?? "";
            if (strip.StartsWith("Neon.Sprite.", StringComparison.Ordinal)) strip = strip.Substring("Neon.Sprite.".Length);
            else if (strip.StartsWith("Capri.Sprite.", StringComparison.Ordinal)) strip = strip.Substring("Capri.Sprite.".Length);
            if (strip.EndsWith(".png", StringComparison.Ordinal)) strip = strip.Substring(0, strip.Length - 4);
            if (strip.EndsWith("_flipped", StringComparison.Ordinal)) strip = strip.Substring(0, strip.Length - "_flipped".Length);
            return strip;
        }

        internal static void OwnFrames(string name, int count)
        {
            lock (ownFrames) ownFrames[StripOf(name)] = count;
        }

        internal static int OwnFramesOf(string name)
        {
            int count;
            lock (ownFrames) return ownFrames.TryGetValue(StripOf(name), out count) ? count : 0;
        }

        internal static bool Reframes(string name)
        {
            string strip = StripOf(name);
            return OwnFramesOf(strip) > 0 && Array.IndexOf(FixedFrames, strip) < 0;
        }

        // How many frames a strip this size holds, by her own cell; 0 when it isn't whole cells of hers.
        internal static int FramesIn(string name, int width, int height, int ownWidth, int ownHeight)
        {
            int own = OwnFramesOf(name);
            if (width == ownWidth && height == ownHeight) return Math.Max(1, own);
            if (!Reframes(name) || height != ownHeight || width > WidestStrip) return 0;
            int cell = ownWidth / own;
            if (cell <= 0 || width % cell != 0) return 0;
            int frames = width / cell;
            return frames >= 1 && frames <= MostFrames ? frames : 0;
        }

        internal static int RateOf(string name)
        {
            int rate;
            return rates.TryGetValue(StripOf(name), out rate) ? rate : 0;
        }

        // A worn skin's holds for a strip: how many ticks each frame shows, or null when each shows once.
        internal static int[] HoldsOf(string name)
        {
            int[] held;
            return holds.TryGetValue(StripOf(name), out held) ? held : null;
        }

        // The speeds the worn skins give their strips, the top one's over those under it.
        private static void Retime(List<Mod> stack)
        {
            Dictionary<string, int> found = new Dictionary<string, int>();
            foreach (Mod mod in stack)
                if (mod.File.Frames != null)
                    foreach (ModFrames frames in mod.File.Frames)
                        if (frames != null && frames.Fps >= 1 && frames.Fps <= FastestFps) found[StripOf(frames.Strip)] = frames.Fps;
            rates = found;
            Dictionary<string, int[]> held = new Dictionary<string, int[]>();
            foreach (Mod mod in stack)
                if (mod.File.Frames != null)
                    foreach (ModFrames frames in mod.File.Frames)
                        if (frames != null && frames.Holds != null && frames.Holds.Length > 0 && Array.TrueForAll(frames.Holds, one => one >= 1 && one <= 60)) held[StripOf(frames.Strip)] = frames.Holds;
                        else if (frames != null) held.Remove(StripOf(frames.Strip));
            holds = held;
            Mod model = stack.Find(one => one.File != null && !one.File.Accessory && !one.File.Wearable);
            packSeat = model == null ? 0 : model.File.Seat;
            sameAs = model == null || model.File.Same == null ? new Dictionary<string, string>(StringComparer.Ordinal) : new Dictionary<string, string>(model.File.Same, StringComparer.Ordinal);
        }

#if CHECKS
        // His frames: a strip of whole cells up to 240 takes its count, one past it or off a cell doesn't, her fixed strips
        // keep their size; a skin's fps from 1 to 60 is used, the top skin's over the one under; skin.json reads both lists.
        internal static void CheckFrames(List<string> checks)
        {
            List<string> wrong = new List<string>();
            Dictionary<string, int> ratesWas = rates;
            Dictionary<string, int[]> holdsWas = holds;
            int seatWas = packSeat;
            try
            {
                int own = OwnFramesOf("idle");
                Size idle = Companion.ArtSize("Neon.Sprite.idle.png");
                if (own <= 0 || idle.Width <= 0) throw new Exception("her idle strip's own count wasn't known: " + own);
                int cell = idle.Width / own;
                if (FramesIn("idle", idle.Width, idle.Height, idle.Width, idle.Height) != own) wrong.Add("her own size didn't read as her count");
                if (FramesIn("idle", cell * 120, idle.Height, idle.Width, idle.Height) != 120) wrong.Add("120 cells didn't read as 120 frames");
                if (FramesIn("idle", cell * 8, idle.Height, idle.Width, idle.Height) != 8) wrong.Add("8 cells didn't read as 8 frames");
                if (FramesIn("idle", cell * (MostFrames + 1), idle.Height, idle.Width, idle.Height) != 0) wrong.Add("241 frames were taken");
                if (FramesIn("idle", cell * 8 + 1, idle.Height, idle.Width, idle.Height) != 0) wrong.Add("a strip off her cell was taken");
                if (FramesIn("idle", cell * 8, idle.Height + 1, idle.Width, idle.Height) != 0) wrong.Add("a strip of another height was taken");
                int mouth = OwnFramesOf("mouth");
                Size mouthSize = Companion.ArtSize("Neon.Sprite.mouth.png");
                if (mouth > 0 && mouthSize.Width > 0 && FramesIn("mouth", mouthSize.Width / mouth * (mouth + 1), mouthSize.Height, mouthSize.Width, mouthSize.Height) != 0) wrong.Add("her mouth took another count");
                ModFile under = new ModFile { Frames = new[] { new ModFrames { Strip = "idle", Fps = 12 }, new ModFrames { Strip = "walk", Fps = 20 } } };
                ModFile top = new ModFile { Frames = new[] { new ModFrames { Strip = "idle", Fps = 30 }, new ModFrames { Strip = "perch", Fps = 61 } } };
                Retime(new List<Mod> { new Mod { File = under }, new Mod { File = top } });
                if (RateOf("idle") != 30 || RateOf("Neon.Sprite.walk.png") != 20 || RateOf("perch") != 0) wrong.Add("speeds read as idle " + RateOf("idle") + ", walk " + RateOf("walk") + ", perch " + RateOf("perch"));
                // Holds: a worn skin's, one a frame, counted in her idle's ticks; its third frame held three ticks, then on, round
                // each pass; a wrong count of them isn't used.
                Clip idleClip = System.Array.Find(Clip.Every(), one => one.Title == "idle");
                int[] held = new int[idleClip.Count];
                for (int i = 0; i < held.Length; i++) held[i] = 1;
                held[2] = 3;
                Retime(new List<Mod> { new Mod { File = new ModFile { Frames = new[] { new ModFrames { Strip = "idle", Fps = 30, Holds = held } } } } });
                if (HoldsOf("idle") == null || idleClip.Ticks != idleClip.Count + 2 || idleClip.CellAt(2) != 2 || idleClip.CellAt(4) != 2 || idleClip.CellAt(5) != 3 || idleClip.CellAt(idleClip.Ticks) != 0)
                    wrong.Add("holds weren't counted: ticks " + idleClip.Ticks + " for " + idleClip.Count + " frames, at 4 frame " + idleClip.CellAt(4) + ", at 5 frame " + idleClip.CellAt(5));
                // A held frame partway through its hold mixes toward itself, so a tween leaves it as it is; at its last tick, the next.
                if (idleClip.After(2, 2) != 2 || idleClip.After(2, 3) != 2 || idleClip.After(2, 4) != 3)
                    wrong.Add("a held frame mixed toward the next one mid-hold: " + idleClip.After(2, 2) + ", " + idleClip.After(2, 3) + ", " + idleClip.After(2, 4));
                Retime(new List<Mod> { new Mod { File = new ModFile { Frames = new[] { new ModFrames { Strip = "idle", Fps = 30, Holds = new[] { 1, 2 } } } } } });
                if (idleClip.Holds != null || idleClip.Ticks != idleClip.Count) wrong.Add("holds of the wrong count were used");
                ModFile read = ReadSkin("{\"format\":1,\"id\":\"framed\",\"name\":\"Framed\",\"frames\":[{\"strip\":\"idle\",\"fps\":15}],\"moves\":[{\"name\":\"wave\",\"strip\":\"wave.png\",\"fps\":12,\"loop\":true}]}");
                if (read.Frames == null || read.Frames.Length != 1 || read.Frames[0].Fps != 15 || read.Moves == null || read.Moves[0].Name != "wave" || !read.Moves[0].Loop) wrong.Add("skin.json's frames and moves didn't read");
                // A model pack's seat row moves its perch art so its seat sits on hers; her other clips and a pack without one stay.
                ModFile seated = ReadSkin("{\"format\":1,\"id\":\"seated\",\"name\":\"Seated\",\"seat\":228}");
                Clip perchClip = System.Array.Find(Clip.Every(), one => one.Title == "perch");
                float perchWas = perchClip.ShiftY, idleWas = idleClip.ShiftY;
                Retime(new List<Mod> { new Mod { File = seated } });
                if (seated.Seat != 228 || Math.Abs(perchClip.ShiftY - perchWas - 32f / OldIdleHigh) > 0.0001f || idleClip.ShiftY != idleWas)
                    wrong.Add("a pack's seat row didn't move its perch: seat " + seated.Seat + ", perch " + perchWas + " to " + perchClip.ShiftY + ", idle " + idleWas + " to " + idleClip.ShiftY);
                Retime(new List<Mod> { new Mod { File = new ModFile() } });
                if (perchClip.ShiftY != perchWas) wrong.Add("a pack without a seat row moved her perch");
                // A strip drawn the same as another: read from that one, facing left too; one naming a strip she hasn't, or a
                // chain, is refused.
                ModFile alike = ReadSkin("{\"format\":1,\"id\":\"alike\",\"name\":\"Alike\",\"same\":{\"laydown_talk\":\"laydown\"}}");
                Retime(new List<Mod> { new Mod { File = alike } });
                if (SameAs("laydown_talk") != "laydown" || SameAs("Neon.Sprite.laydown_talk_flipped.png") != "laydown" || SameAs("laydown") != null) wrong.Add("same didn't read: " + SameAs("laydown_talk"));
                foreach (string bad in new[] { "{\"laydown_talk\":\"nothing\"}", "{\"laydown_talk\":\"laydown\",\"laydown\":\"idle\"}", "{\"idle\":\"../x\"}" })
                {
                    try { ReadSkin("{\"format\":1,\"id\":\"alike\",\"name\":\"Alike\",\"same\":" + bad + "}"); wrong.Add("same took " + bad); }
                    catch (ModException) { }
                }
                Retime(new List<Mod> { new Mod { File = new ModFile() } });
                if (SameAs("laydown_talk") != null) wrong.Add("same outlived its pack");
            }
            catch (Exception error) { wrong.Add(error.GetType().Name + ": " + error.Message); }
            finally { rates = ratesWas; holds = holdsWas; packSeat = seatWas; sameAs = new Dictionary<string, string>(StringComparer.Ordinal); }
            if (wrong.Count > 0) throw new Exception("His skin frames: " + string.Join("; ", wrong.ToArray()));
            checks.Add("PASS his skin frames: a strip of whole cells up to 240 takes its count, 241 or off her cell or height doesn't, her mouth keeps hers; a skin's fps up to 60 is used, the top skin's first; skin.json reads frames and moves; a pack's seat row moves its perch art onto her seat; a strip drawn the same as another is read from it");
        }
#endif

        // His moves (Lachy, 0.9.7): named strips of a skin's own she plays when asked, up to 16 a skin, 32 shown.
        internal const int MostMoves = 16, MostShownMoves = 32, MoveFps = 12;
        private static readonly Regex MoveWords = new Regex(@"\A[a-z][a-z0-9]*(?:_[a-z0-9]+)*\z");
        private static readonly Regex MoveFile = new Regex(@"\A[a-z0-9][a-z0-9_-]{0,47}\.png\z");
        private static readonly string[] OwnMoveNames = { "idle", "glitch", "grin", "smile", "blink", "dance", "dancing", "stop", "stop_dancing", "chair", "heart", "hearts" };
        private static Size moveCell;

        internal static Size MoveCell
        {
            get
            {
                if (moveCell.Width > 0) return moveCell;
                Size own = Companion.ArtSize("Neon.Sprite.idle.png");
                int frames = OwnFramesOf("idle");
                moveCell = new Size(own.Width / (frames > 0 ? frames : 60), own.Height);
                return moveCell;
            }
        }

        internal static bool OwnMove(string name)
        {
            return Array.IndexOf(OwnMoveNames, name) >= 0 || Companion.HasArt("Neon.Sprite." + name + ".png") || Companion.HasArt("Neon.Sprite." + name);
        }

        internal static string MoveNameTrouble(string name)
        {
            if (string.IsNullOrEmpty(name) || name.Length < 2 || name.Length > 24 || !MoveWords.IsMatch(name)) return "\"" + name + "\" can't be a move's name. Use 2 to 24 lowercase letters or numbers, with _ between words, like happy_wave.";
            if (OwnMove(name)) return "\"" + name + "\" is one of her own animations. Give your move a name of its own.";
            return null;
        }

        private static void CheckMoves(ModFile read)
        {
            if (read.Moves == null) return;
            if (read.Moves.Length > MostMoves) throw new ModException("A model pack can add up to " + MostMoves + " moves.");
            HashSet<string> names = new HashSet<string>(), strips = new HashSet<string>();
            foreach (ModMove move in read.Moves)
            {
                if (move == null) throw new ModException("A move in skin.json is empty.");
                string trouble = MoveNameTrouble(move.Name);
                if (trouble != null) throw new ModException(trouble);
                if (!names.Add(move.Name)) throw new ModException("The model pack has two moves called " + move.Name + ".");
                string strip = string.IsNullOrEmpty(move.Strip) ? move.Name + ".png" : move.Strip;
                if (!MoveFile.IsMatch(strip) || OwnMove(strip)) throw new ModException("\"" + strip + "\" can't be the strip for " + move.Name + ". Call it " + move.Name + ".png and keep it at the top of the zip.");
                if (!strips.Add(strip)) throw new ModException("Two moves can't share " + strip + ".");
                if (move.Fps == 0) move.Fps = MoveFps;
                if (move.Fps < 1 || move.Fps > FastestFps) throw new ModException("\"" + move.Name + "\" needs a speed from 1 to " + FastestFps + " frames a second.");
                move.Strip = strip;
                if (move.Seated && (!move.Name.StartsWith("perch_", StringComparison.Ordinal) || move.When == null || move.When.Length != 1 || move.When[0] != "sitting" || !move.Loop ||
                    move.In != null || move.Out != null || move.Works != null))
                    throw new ModException("Start the pose name with perch_ and give it one looping strip for sitting.");
                if (move.Talk != null && (!move.Seated || !MoveFile.IsMatch(move.Talk) || OwnMove(move.Talk) || !strips.Add(move.Talk)))
                    throw new ModException("Give the seated pose its own speech strip.");
                if (move.Works != null && move.Works.Length > 8) throw new ModException("\"" + move.Name + "\" can pick from up to 8 works.");
                foreach (string part in MoveParts(move))
                    if (part != strip && (!MoveFile.IsMatch(part) || OwnMove(part))) throw new ModException("\"" + part + "\" can't be a strip for " + move.Name + ". Name it like " + move.Name + "_in.png and keep it at the top of the zip.");
                if (move.When != null)
                    foreach (string state in move.When)
                        if (state == null || Array.IndexOf(MoveStates, state.Trim().ToLowerInvariant()) < 0) throw new ModException("\"" + move.Name + "\" can play when " + string.Join(", ", MoveStates) + ", not \"" + state + "\".");
                if (move.Mode != null && move.Mode != "override" && move.Mode != "rotation") throw new ModException("\"" + move.Name + "\" plays as an override or in rotation, not \"" + move.Mode + "\".");
            }
        }

        // Her states a move can fill.
        internal static readonly string[] MoveStates = { "sitting", "lying down", "sleeping", "music", "walking", "idle", "bored" };

        private static void CheckMove(string file, ModMove move)
        {
            byte[] head = new byte[24];
            using (FileStream reading = new FileStream(file, FileMode.Open, FileAccess.Read))
                if (reading.Read(head, 0, 24) != 24) throw new ModException("\"" + move.Strip + "\" isn't a PNG.");
            int width = head[16] << 24 | head[17] << 16 | head[18] << 8 | head[19], height = head[20] << 24 | head[21] << 16 | head[22] << 8 | head[23];
            if (head[0] != 137 || head[1] != 80 || head[2] != 78 || head[3] != 71) throw new ModException("\"" + move.Strip + "\" isn't a PNG.");
            if (MoveFrames(width, height, move.Seated) == 0)
                throw new ModException(move.Seated ? "A seated move needs whole perch cells." : MoveMisfit(move.Strip, width, height));
        }

        internal static int MoveFrames(int width, int height) { return MoveFrames(width, height, false); }

        private static int MoveFrames(int width, int height, bool seated)
        {
            Size cell = MoveCell;
            if (seated)
            {
                Size perch = Companion.ArtSize("Neon.Sprite.perch.png");
                int perchFrames = OwnFramesOf("perch");
                cell = new Size(perch.Width / (perchFrames > 0 ? perchFrames : 60), perch.Height);
            }
            if (cell.Width <= 0 || height != cell.Height || width > WidestStrip || width % cell.Width != 0) return 0;
            int frames = width / cell.Width;
            return frames >= 1 && frames <= MostFrames ? frames : 0;
        }

        internal static string MoveMisfit(string strip, int width, int height)
        {
            Size cell = MoveCell;
            return "\"" + strip + "\" is " + width + " x " + height + ". A move's frames are " + cell.Width + " x " + cell.Height + " each, like her standing frames, side by side, up to " + Math.Min(MostFrames, WidestStrip / Math.Max(1, cell.Width)) + " of them.";
        }

        // Every strip file a move uses: its works (or its strip), its step in and its step out.
        internal static string[] MoveParts(ModMove move)
        {
            List<string> parts = new List<string>();
            if (move.Works != null && move.Works.Length > 0) parts.AddRange(move.Works); else if (!string.IsNullOrEmpty(move.Strip)) parts.Add(move.Strip);
            if (!string.IsNullOrEmpty(move.In)) parts.Add(move.In);
            if (!string.IsNullOrEmpty(move.Out)) parts.Add(move.Out);
            if (!string.IsNullOrEmpty(move.Talk)) parts.Add(move.Talk);
            return parts.ToArray();
        }

        internal sealed class SkinMove
        {
            internal string Name, File, Skin, Talk;
            internal bool Seated;
            internal int Fps, Frames;
            internal bool Loop;
            // When it plays: her states it fills (none: only by name), and whether it takes turns with her own clip.
            internal string[] When = new string[0];
            internal bool Rotation;
            // Its chain: a step in, the works one of which plays each time, a step out; each a file and its frames.
            internal KeyValuePair<string, int> In, Out;
            internal List<KeyValuePair<string, int>> Works = new List<KeyValuePair<string, int>>();
        }

        private static int FramesOfFile(string file, bool seated = false)
        {
            try
            {
                byte[] head = new byte[24];
                using (FileStream reading = new FileStream(file, FileMode.Open, FileAccess.Read))
                    if (reading.Read(head, 0, 24) == 24 && head[0] == 137 && head[1] == 80)
                        return MoveFrames(head[16] << 24 | head[17] << 16 | head[18] << 8 | head[19], head[20] << 24 | head[21] << 16 | head[22] << 8 | head[23], seated);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return 0;
        }

        private static volatile SkinMove[] movesNow = new SkinMove[0];

        internal static SkinMove[] MovesNow { get { return movesNow; } }

        // Each worn move's strips by the titles they play under: its name, "/2" and on for its other works, "/in", "/out".
        internal static List<string> MoveTitles()
        {
            List<string> titles = new List<string>();
            foreach (SkinMove move in movesNow)
            {
                for (int w = 0; w < move.Works.Count; w++) titles.Add(w == 0 ? move.Name : move.Name + "/" + (w + 1));
                if (move.In.Key != null) titles.Add(move.Name + "/in");
                if (move.Out.Key != null) titles.Add(move.Name + "/out");
            }
            return titles;
        }

        // A worn move's strip file by its title, and its frames; null for none.
        internal static string MoveStrip(string title, out int frames)
        {
            frames = 0;
            foreach (SkinMove move in movesNow)
            {
                KeyValuePair<string, int> one = new KeyValuePair<string, int>(null, 0);
                if (title == move.Name + "/in") one = move.In;
                else if (title == move.Name + "/out") one = move.Out;
                else
                    for (int w = 0; w < move.Works.Count; w++)
                        if (title == (w == 0 ? move.Name : move.Name + "/" + (w + 1))) one = move.Works[w];
                if (one.Key != null) { frames = one.Value; return one.Key; }
            }
            return null;
        }

        // The worn skins' moves, the top skin's first when two share a name.
        private void GatherMoves(List<Mod> stack)
        {
            List<SkinMove> found = new List<SkinMove>();
            for (int i = stack.Count - 1; i >= 0 && found.Count < MostShownMoves; i--)
            {
                ModFile skin = stack[i].File;
                if (skin.Moves == null) continue;
                foreach (ModMove move in skin.Moves)
                {
                    if (move == null || found.Count >= MostShownMoves || found.Exists(had => had.Name == move.Name)) continue;
                    string[] parts = MoveParts(move);
                    string file = Path.Combine(SkinHome(skin.Id), parts.Length > 0 ? parts[0] : move.Name + ".png");
                    int frames = 0;
                    try
                    {
                        byte[] head = new byte[24];
                        using (FileStream reading = new FileStream(file, FileMode.Open, FileAccess.Read))
                            if (reading.Read(head, 0, 24) == 24 && head[0] == 137 && head[1] == 80)
                                frames = MoveFrames(head[16] << 24 | head[17] << 16 | head[18] << 8 | head[19], head[20] << 24 | head[21] << 16 | head[22] << 8 | head[23], move.Seated);
                    }
                    catch (IOException) { continue; }
                    catch (UnauthorizedAccessException) { continue; }
                    if (frames <= 0) continue;
                    SkinMove made = new SkinMove { Seated = move.Seated, Name = move.Name, File = file, Skin = skin.Id, Fps = move.Fps > 0 ? move.Fps : MoveFps, Frames = frames, Loop = move.Loop, Rotation = move.Mode == "rotation" };
                    if (move.When != null) made.When = Array.ConvertAll(move.When, state => state.Trim().ToLowerInvariant());
                    string home = SkinHome(skin.Id);
                    foreach (string work in move.Works != null && move.Works.Length > 0 ? move.Works : new[] { move.Strip ?? (move.Name + ".png") })
                    {
                        int count = FramesOfFile(Path.Combine(home, work), move.Seated);
                        if (count > 0) made.Works.Add(new KeyValuePair<string, int>(Path.Combine(home, work), count));
                    }
                    if (!string.IsNullOrEmpty(move.In)) { int count = FramesOfFile(Path.Combine(home, move.In)); if (count > 0) made.In = new KeyValuePair<string, int>(Path.Combine(home, move.In), count); }
                    if (!string.IsNullOrEmpty(move.Out)) { int count = FramesOfFile(Path.Combine(home, move.Out)); if (count > 0) made.Out = new KeyValuePair<string, int>(Path.Combine(home, move.Out), count); }
                    if (made.Works.Count == 0) continue;
                    if (move.Seated && move.Talk != null && FramesOfFile(Path.Combine(home, move.Talk), true) == frames)
                        made.Talk = Path.Combine(home, move.Talk);
                    made.File = made.Works[0].Key;
                    made.Frames = made.Works[0].Value;
                    found.Add(made);
                }
            }
            found.Sort((one, other) => string.CompareOrdinal(one.Name, other.Name));
            movesNow = found.ToArray();
            if (MovesChanged != null) MovesChanged();
        }

        internal static Action MovesChanged;

        internal static string Misfit(string name, int width, int height, Size own)
        {
            string said = "\"" + name + "\" is " + width + " x " + height + ". ";
            int count = OwnFramesOf(name);
            if (!Reframes(name) || count <= 0) return said + "It has to match hers, " + own.Width + " x " + own.Height + ".";
            return said + "It has to match hers: " + own.Height + " px tall, and " + own.Width / count + " px wide for each frame, up to " + Math.Min(MostFrames, WidestStrip / Math.Max(1, own.Width / count)) + " frames (she has " + count + ").";
        }
        // Her own strip to compare a stacked skin's strip against, picked by the skin's size: a 0.8.5 idle.png in the old
        // 3840 by 384 cells against her 0.8.5 strip, anything else against her current one, whichever stand she's on.
        internal static string BaseArt(string name, int width, int height) { return StandArt(name, width == OldIdleWide && height == OldIdleHigh); }
        internal Action SkinChanged;

        // A skin's folder: beside the installed one of that id, else in skinsCapri.
        private string SkinPlace(string id)
        {
            Mod had = All == null ? null : All.Find(one => one.Skin && string.Equals(one.File.Id, id, StringComparison.OrdinalIgnoreCase));
            return had != null && !string.IsNullOrEmpty(had.Path) ? Path.GetDirectoryName(had.Path) : Path.Combine(folder, SkinsCapri);
        }

        internal string SkinHome(string id) { return Path.Combine(SkinPlace(id), id + "-skin"); }

        private Mod LoadSkin(string file, HashSet<string> off)
        {
            string id = Path.GetFileNameWithoutExtension(file);
            string details = Path.Combine(SkinHome(id), SkinDetails);
            if (!File.Exists(details)) Relay(file, id);
            ModFile read = ReadSkin(File.ReadAllText(details));
            if (read.Id != id) throw new ModException("its file name doesn't match its id, " + read.Id + ".");
            Wearing(read, file);
            return new Mod { File = read, Path = file, Skin = true, On = !off.Contains(read.Id) };
        }

        // Its pictures gone but its own file kept: unpacked from that file again, as an import would.
        private void Relay(string file, string id)
        {
            string unpacking = Path.Combine(folder, "skin-import-" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(unpacking);
                ModFile read = Unpack(file, unpacking, new List<string>());
                if (read.Id != id) throw new ModException("its file name doesn't match its id, " + read.Id + ".");
                string home = SkinHome(id);
                if (Directory.Exists(home)) Directory.Delete(home, true);
                Directory.Move(unpacking, home);
                Brain.Log("mods", -1, Path.GetFileName(file) + ": its pictures were missing, so they were unpacked from it again.");
            }
            catch (IOException) { throw new ModException("its pictures are missing. Import it again."); }
            catch (UnauthorizedAccessException) { throw new ModException("its pictures are missing. Import it again."); }
            finally
            {
                try { if (Directory.Exists(unpacking)) Directory.Delete(unpacking, true); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        // The version a mod file says it is, without importing it, or null when it has none or can't be read.
        internal static string VersionIn(string file)
        {
            try
            {
                string extension = Path.GetExtension(file);
                if (PackKind(Kind(file)))
                    using (ZipArchive zip = ZipFile.OpenRead(file))
                    {
                        ZipArchiveEntry details = zip.GetEntry(SkinDetails);
                        if (details == null || details.Length > Largest) return null;
                        using (StreamReader reading = new StreamReader(details.Open(), Encoding.UTF8)) return ReadJson(reading.ReadToEnd()).Version;
                    }
                if (new FileInfo(file).Length > 4 * 1024 * 1024) return null;
                string text = File.ReadAllText(file, Encoding.UTF8);
                if (string.Equals(extension, CodeExtension, StringComparison.OrdinalIgnoreCase)) return ReadCode(text).Version;
                if (string.Equals(extension, SkillExtension, StringComparison.OrdinalIgnoreCase)) return ReadSkill(text).Version;
                if (string.Equals(extension, Extension, StringComparison.OrdinalIgnoreCase)) return ReadJson(text).Version;
            }
            catch (Exception error)
            {
                if (!(error is ModException || error is IOException || error is UnauthorizedAccessException || error is InvalidDataException || error is System.Runtime.Serialization.SerializationException)) throw;
            }
            return null;
        }

        private static ModFile ReadSkin(string text)
        {
            ModFile read = ReadJson(text);
            CheckDetails(read);
            if (read.Frames != null)
            {
                if (read.Frames.Length > MostEntries) throw new ModException("A model pack can set the speed of up to " + MostEntries + " strips.");
                foreach (ModFrames frames in read.Frames)
                {
                    string strip = frames == null ? null : frames.Strip;
                    if (string.IsNullOrEmpty(strip) || strip.IndexOfAny(new[] { '/', '\\', ':', '.' }) >= 0 || !Companion.HasArt("Neon.Sprite." + strip + ".png")) throw new ModException("\"" + strip + "\" in frames isn't one of her sprite strips.");
                    if (Array.IndexOf(FixedFrames, StripOf(strip)) >= 0) throw new ModException("\"" + strip + "\" keeps her own speed.");
                    if (frames.Fps < 1 || frames.Fps > FastestFps) throw new ModException("\"" + strip + "\" needs a speed from 1 to " + FastestFps + " frames a second.");
                    frames.Strip = StripOf(strip);
                }
            }
            CheckMoves(read);
            if (read.Same != null)
            {
                if (read.Same.Count > MostEntries) throw new ModException("A model pack can draw up to " + MostEntries + " strips from another.");
                Dictionary<string, string> same = new Dictionary<string, string>(StringComparer.Ordinal);
                Func<string, bool> strip = one => !string.IsNullOrEmpty(one) && one.IndexOfAny(new[] { '/', '\\', ':', '.' }) < 0 && Companion.HasArt("Neon.Sprite." + StripOf(one) + ".png");
                foreach (KeyValuePair<string, string> one in read.Same)
                {
                    if (!strip(one.Key) || !strip(one.Value)) throw new ModException("\"" + one.Key + "\": \"" + one.Value + "\" in same isn't two of her sprite strips.");
                    if (StripOf(one.Key) == StripOf(one.Value) || read.Same.ContainsKey(one.Value)) throw new ModException("\"" + one.Key + "\" in same needs a strip the pack draws itself.");
                    same[StripOf(one.Key)] = StripOf(one.Value);
                }
                read.Same = same;
            }
            read.WakeNames = new string[0];
            read.HeardAs = new string[0];
            read.Accessory |= read.Overlay;
            return read;
        }

        // quick: her own pack laid on start, read back in alone rather than every mod again (a second second on her window).
        private Mod ImportSkin(string file, bool turnOn, bool quick = false)
        {
            string unpacking = Path.Combine(folder, "skin-import-" + Guid.NewGuid().ToString("N"));
            try
            {
                if (new FileInfo(file).Length > LargestSkin) throw new ModException("That model pack is too big. The limit is " + LargestSkin / (1024 * 1024) + " MB.");
                Directory.CreateDirectory(unpacking);
                List<string> unknown = new List<string>();
                ModFile read = Unpack(file, unpacking, unknown, OursBytes(File.ReadAllBytes(file)));
                if (unknown.Count > 0)
                {
                    if (UnknownAsk == null) throw new ModException("\"" + unknown[0] + "\" isn't one of her sprite strips.");
                    if (!UnknownAsk(read, unknown.ToArray())) return null;
                }
                string home = SkinHome(read.Id), kept = Path.Combine(SkinPlace(read.Id), read.Id + (read.Wearable ? WearExtension : SkinExtension));
                Directory.CreateDirectory(Path.GetDirectoryName(kept));
                if (Directory.Exists(home)) Directory.Delete(home, true);
                Directory.Move(unpacking, home);
                if (!string.Equals(Path.GetFullPath(file), Path.GetFullPath(kept), StringComparison.OrdinalIgnoreCase)) { File.Copy(file, kept, true); LeftLoose(file, kept); }
                if (turnOn)
                {
                    HashSet<string> off = Off();
                    off.Remove(read.Id);
                    WriteOff(off);
                    OnTop(read.Id);
                }
                if (quick)
                {
                    All.RemoveAll(one => string.Equals(one.File.Id, read.Id, StringComparison.OrdinalIgnoreCase) && !one.File.Accessory);
                    All.Add(LoadSkin(kept, Off()));
                }
                else Load();
                Reskin();
                return All.Find(mod => mod.File.Id == read.Id);
            }
            catch (IOException error) { throw new ModException("Couldn't save that model pack: " + error.Message); }
            catch (UnauthorizedAccessException error) { throw new ModException("Couldn't save that model pack: " + error.Message); }
            finally
            {
                try { if (Directory.Exists(unpacking)) Directory.Delete(unpacking, true); }
                catch (IOException error) { Brain.Log("mods", -1, error.Message); }
                catch (UnauthorizedAccessException error) { Brain.Log("mods", -1, error.Message); }
            }
        }

        // A wearables pack is worn over whatever model pack is under it, drawn as it is, and is never her body.
        private static void Wearing(ModFile read, string file)
        {
            read.Wearable = string.Equals(Kind(file), WearExtension, StringComparison.OrdinalIgnoreCase);
            if (read.Wearable) read.Accessory = true;
        }

        private static ModFile Unpack(string file, string into, List<string> unknown, bool hers = false)
        {
            ModFile read = null;
            int pictures = 0;
            bool wear = string.Equals(Kind(file), WearExtension, StringComparison.OrdinalIgnoreCase);
            long total = 0;
            try
            {
                using (ZipArchive zip = ZipFile.OpenRead(file))
                {
                    if (zip.Entries.Count > MostEntries) throw new ModException("That model pack has too many files. It should only hold skin.json and her sprite strips.");
                    List<ZipArchiveEntry> moving = new List<ZipArchiveEntry>();
                    foreach (ZipArchiveEntry entry in zip.Entries)
                    {
                        string name = entry.FullName;
                        if (name.Length == 0 || name.IndexOfAny(new[] { '/', '\\', ':' }) >= 0 || name.Contains("..")) throw new ModException("\"" + name + "\" can't be in a model pack. Keep every file at the top of the zip.");
                        bool isDetails = name == SkinDetails;
                        if (name == PreviewFile)
                        {
                            // The mods repo's listing picture: never asked about and never unpacked, its size still counted.
                            if (entry.Length > LargestPicture) throw new ModException("\"" + name + "\" is too big.");
                            total += entry.Length;
                            if (total > LargestUnpacked) throw new ModException("That model pack unpacks too big.");
                            continue;
                        }
                        if (name == Brain.PersonalityName || !wear && name == Lore.PackName)
                        {
                            // Her personality and stories while this model pack is worn (PackPersonality.cs), never asked about.
                            total += Copy(entry, Path.Combine(into, name), name == Lore.PackName ? LargestLore : Largest);
                            if (total > LargestUnpacked) throw new ModException("That skin unpacks too big.");
                            continue;
                        }
                        if (!isDetails && WearAllowed(name))
                        {
                            // Wearables (Wearables.cs): anchors, the items list and their pictures.
                            string kept = Path.Combine(into, name);
                            total += Copy(entry, kept, name.EndsWith(".png", StringComparison.Ordinal) ? LargestPicture : Largest);
                            if (total > LargestUnpacked) throw new ModException("That model pack unpacks too big.");
                            if (name.EndsWith(".png", StringComparison.Ordinal)) { CheckWearPicture(kept, name); if (wear) pictures++; }
                            continue;
                        }
                        // A wearables pack never carries a strip of hers; anything else it has that her version doesn't use is asked about.
                        if (wear && !isDetails && name.EndsWith(".png", StringComparison.Ordinal) && Companion.HasArt("Neon.Sprite." + name)) throw new ModException("\"" + name + "\" can't be in a wearables pack: it holds skin.json, wear.json and its wear- pictures.");
                        if (wear && !isDetails) { total += Aside(entry, into, unknown, total); continue; }
                        if (!isDetails && !(name.EndsWith(".png", StringComparison.Ordinal) && Companion.HasArt("Neon.Sprite." + name)))
                        {
                            // A move's own strip (his moves, Lachy 0.9.7), checked once skin.json has said which it is.
                            if (MoveFile.IsMatch(name)) { moving.Add(entry); continue; }
                            total += Aside(entry, into, unknown, total); continue;
                        }
                        string target = Path.Combine(into, name);
                        long size = Copy(entry, target, isDetails ? Largest : LargestPicture);
                        total += size;
                        if (total > LargestUnpacked) throw new ModException("That model pack unpacks too big.");
                        if (isDetails) read = ReadSkin(File.ReadAllText(target));
                        else
                        {
                            CheckPicture(target, name);
                            pictures++;
                        }
                    }
                    if (read == null) throw new ModException("A model pack needs a " + SkinDetails + " file.");
                    foreach (ZipArchiveEntry entry in moving)
                    {
                        ModMove move = read.Moves == null ? null : Array.Find(read.Moves, each => Array.IndexOf(MoveParts(each), entry.FullName) >= 0);
                        if (move == null) { total += Aside(entry, into, unknown, total); continue; }
                        string target = Path.Combine(into, entry.FullName);
                        total += Copy(entry, target, LargestPicture);
                        if (total > LargestUnpacked) throw new ModException("That model pack unpacks too big.");
                        CheckMove(target, move);
                        pictures++;
                    }
                    if (read.Moves != null)
                        foreach (ModMove move in read.Moves)
                        {
                            foreach (string part in MoveParts(move))
                                if (!File.Exists(Path.Combine(into, part))) throw new ModException("The move " + move.Name + " needs " + part + " in the model pack.");
                            if (move.Talk != null && FramesOfFile(Path.Combine(into, move.Talk), true) != FramesOfFile(Path.Combine(into, move.Strip), true))
                                throw new ModException("The seated pose and its speech strip need the same number of frames.");
                        }
                }
            }
            catch (InvalidDataException) { throw new ModException(WebPage(file) ? "That's the web page the model pack is on, saved in its place. Download the file itself (Download raw file) and import that." : "That file isn't a valid model pack."); }
            if (read == null) throw new ModException("A model pack needs a " + SkinDetails + " file.");
            if (wear && !File.Exists(Path.Combine(into, WearListFile))) throw new ModException("A wearables pack needs a " + WearListFile + " file.");
            // Her own pack may carry none yet: a strip it lacks is drawn from her art in the exe.
            if (pictures == 0 && (wear || !hers || !string.Equals(read.Id, OwnModel, StringComparison.OrdinalIgnoreCase))) throw new ModException(wear ? "That wearables pack has no pictures in it." : "That model pack has no pictures in it.");
            Wearing(read, file);
            return read;
        }

        // A file this version of her doesn't use: kept in the pack's "unused" folder and named, so the one importing it can
        // say yes to the rest; sizes still count.
        private static long Aside(ZipArchiveEntry entry, string into, List<string> unknown, long total)
        {
            string aside = Path.Combine(into, UnusedFolder);
            Directory.CreateDirectory(aside);
            long size = Copy(entry, Path.Combine(aside, entry.FullName), LargestPicture);
            if (total + size > LargestUnpacked) throw new ModException("That model pack unpacks too big.");
            unknown.Add(entry.FullName);
            return size;
        }

        internal const string UnusedFolder = "unused";

        // A pack's picture for the mods repo's listing, read there beside the pack (ModDirectory), not from inside it.
        internal const string PreviewFile = "preview.png";

        // Asked when a pack holds files her version doesn't use: their names; false leaves it out. Without one set,
        // such a pack is refused as before.
        internal Func<ModFile, string[], bool> UnknownAsk;

        // A page saved from a site in place of the file: it starts as markup, never as a zip.
        internal static bool WebPage(string file)
        {
            try
            {
                byte[] start = new byte[64];
                int read;
                using (FileStream opened = File.OpenRead(file)) read = opened.Read(start, 0, start.Length);
                string text = Encoding.UTF8.GetString(start, 0, read).TrimStart('\uFEFF', ' ', '\r', '\n', '\t');
                return text.StartsWith("<!DOCTYPE html", StringComparison.OrdinalIgnoreCase) || text.StartsWith("<html", StringComparison.OrdinalIgnoreCase);
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        private static long Copy(ZipArchiveEntry entry, string target, long limit)
        {
            byte[] buffer = new byte[81920];
            long written = 0;
            using (Stream from = entry.Open())
            using (FileStream to = new FileStream(target, FileMode.CreateNew, FileAccess.Write))
            {
                int got;
                while ((got = from.Read(buffer, 0, buffer.Length)) > 0)
                {
                    written += got;
                    if (written > limit) throw new ModException("\"" + entry.FullName + "\" is too big.");
                    to.Write(buffer, 0, got);
                }
            }
            return written;
        }

        // Wearables (Wearables.cs): a skin may also carry anchors.json, wear.json and wear-*.png pictures.
        internal const string WearAnchorsFile = "anchors.json", WearListFile = "wear.json";
        internal static readonly System.Text.RegularExpressions.Regex WearPicture = new System.Text.RegularExpressions.Regex(@"\Awear-[a-z0-9][a-z0-9-]{0,47}\.png\z",System.Text.RegularExpressions.RegexOptions.CultureInvariant);
        internal static bool WearAllowed(string name) { return name == WearAnchorsFile || name == WearListFile || name == HouseSheet || WearPicture.IsMatch(name); }
        // Her walking sheet in Neoni's house as the skin draws her: four rows of four cells, 128 px as hers up to 512 for detail
        // zoomed in, or one column of stills (front, back, left, right).
        internal const string HouseSheet = "house_her.png";

#if !CROSS
        // Resolve an enabled model by catalogue identity. The caller cannot
        // choose a path, an accessory, a private document or the worn model.
        private string GuestPicture(Mod pack, string current)
        {
            if (pack == null || !pack.Skin || !pack.On || pack.File == null || pack.File.Accessory ||
                string.Equals(current, pack.File.Id, StringComparison.OrdinalIgnoreCase) ||
                !Regex.IsMatch(pack.File.Id ?? "", @"\A[a-zA-Z0-9_-]{1,80}\z")) return null;
            string home = SkinHome(pack.File.Id), file = Path.Combine(home, HouseSheet);
            if (!File.Exists(file)) return null;
            foreach (string part in new[] { Path.GetDirectoryName(home), home, file })
                if ((File.GetAttributes(part) & FileAttributes.ReparsePoint) != 0) return null;
            if (new FileInfo(file).Length > LargestPicture) return null;
            CheckWearPicture(file, HouseSheet);
            return file;
        }

        internal string[] GuestLooks()
        {
            string current = ModelNow();
            var looks = new List<string>();
            foreach (Mod pack in All)
            {
                try { if (GuestPicture(pack, current) != null) looks.Add(pack.File.Id); }
                catch (Exception) { } // A missing or damaged sheet affects just this candidate.
            }
            return looks.ToArray();
        }

        internal Bitmap GuestSheet(string id)
        {
            try
            {
                Mod pack = All.Find(m => m.Skin && m.File != null && m.File.Id == id);
                string file = GuestPicture(pack, ModelNow());
                if (file == null) return null;
                using (var input = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    if (input.Length > LargestPicture) return null;
                    CheckWearPicture(file, HouseSheet);
                    using (Image image = Image.FromStream(input, false, true)) return new Bitmap(image);
                }
            }
            catch (Exception) { return null; }
        }
#endif

        private static void CheckWearPicture(string file, string name)
        {
            byte[] head = new byte[24];
            using (FileStream reading = new FileStream(file, FileMode.Open, FileAccess.Read))
                if (reading.Read(head, 0, 24) != 24) throw new ModException("\"" + name + "\" isn't a PNG.");
            byte[] mark = { 137, 80, 78, 71, 13, 10, 26, 10 };
            for (int i = 0; i < mark.Length; i++) if (head[i] != mark[i]) throw new ModException("\"" + name + "\" isn't a PNG.");
            int width = head[16] << 24 | head[17] << 16 | head[18] << 8 | head[19], height = head[20] << 24 | head[21] << 16 | head[22] << 8 | head[23];
            bool square = width == height && width % 4 == 0 && width >= 512 && width <= 2048, column = height == width * 4 && width >= 128 && width <= 512;
            if (name == HouseSheet && !square && !column) throw new ModException("\"" + name + "\" should be four rows of four cells, square and 512 to 2048 wide, or one column of four stills, 128 to 512 wide.");
            if (width <= 0 || height <= 0 || width > 16384 || height > 2048) throw new ModException("\"" + name + "\" is too big for something she wears.");
        }

        private static void CheckPicture(string file, string name)
        {
            byte[] head = new byte[24];
            using (FileStream reading = new FileStream(file, FileMode.Open, FileAccess.Read))
                if (reading.Read(head, 0, 24) != 24) throw new ModException("\"" + name + "\" isn't a PNG.");
            byte[] mark = { 137, 80, 78, 71, 13, 10, 26, 10 };
            for (int i = 0; i < mark.Length; i++) if (head[i] != mark[i]) throw new ModException("\"" + name + "\" isn't a PNG.");
            int width = head[16] << 24 | head[17] << 16 | head[18] << 8 | head[19], height = head[20] << 24 | head[21] << 16 | head[22] << 8 | head[23];
            Size own = Companion.ArtSize("Neon.Sprite." + name), wanted = new Size(width, height);
            bool old = name == "idle.png" && width == OldIdleWide && height == OldIdleHigh;
            if (!old && FramesIn(name, width, height, own.Width, own.Height) == 0) throw new ModException(Misfit(name, width, height, own));
#if CROSS
            try { using (Avalonia.Media.Imaging.Bitmap decoded = new Avalonia.Media.Imaging.Bitmap(file)) if (decoded.PixelSize != wanted) throw new ModException("\"" + name + "\" is the wrong size."); }
#else
            try { using (Bitmap decoded = new Bitmap(file)) if (decoded.Size != wanted) throw new ModException("\"" + name + "\" is the wrong size."); }
#endif
            catch (ArgumentException) { throw new ModException("\"" + name + "\" is a damaged picture."); }
            // GDI also reports damaged skin pictures as out of memory or a drawing error.
            catch (OutOfMemoryException error) { Brain.Log("mods", -1, error.Message); throw new ModException("\"" + name + "\" is a damaged picture."); }
#if !CROSS
            catch (System.Runtime.InteropServices.ExternalException error) { Brain.Log("mods", -1, error.Message); throw new ModException("\"" + name + "\" is a damaged picture."); }
#endif
#if CROSS
            catch (InvalidOperationException) { throw new ModException("\"" + name + "\" is a damaged picture."); }
            catch (NotSupportedException) { throw new ModException("\"" + name + "\" is a damaged picture."); }
#endif
        }

        // A wearable on goes on top of the others, off out of the stack. A model pack on is offered in Models, not worn; off,
        // the one taking its place is worn (TakeOver). Wear puts one on.
        private void SetSkin(Mod mod, bool on)
        {
            HashSet<string> off = Off();
            if (!mod.File.Accessory)
            {
                bool worn = string.Equals(ModelNow(), mod.File.Id, StringComparison.OrdinalIgnoreCase);
                bool needed = !on && Needed(mod);
                Mod next = needed ? Successor(mod) : null;
                if (needed && next == null && Hers(mod) && !HerPulled) throw new ModException(NoneTakes(mod));
                if (!on && worn) { KeepOutfit(mod.File.Id); WriteModel(null); }
                if (on) off.Remove(mod.File.Id); else off.Add(mod.File.Id);
                mod.On = on;
                if (!on && worn) WearOutfit(OwnModel, off);
                WriteOff(off);
                if (needed) TakeOver(next);
                Apply();
                if (needed && next == null) throw new ModException(LastModelOn);
                return;
            }
            if (on) off.Remove(mod.File.Id); else off.Add(mod.File.Id);
            mod.On = on;
            WriteOff(off);
            if (on) OnTop(mod.File.Id);
            KeepOutfit(ModelNow());
            Apply();
        }

        // A model worn: one offered (on) by its id, or her own art with null. The one worn before keeps its outfit; this one
        // brings back its own. False when it isn't offered.
        internal bool Wear(string id)
        {
            Mod pick = id == null ? null : All.Find(one => one.Skin && one.On && !one.File.Accessory && string.Equals(one.File.Id, id, StringComparison.OrdinalIgnoreCase));
            if (id != null && pick == null) return false;
            string now = ModelNow(), next = pick == null ? OwnModel : pick.File.Id;
            if (string.Equals(now, next, StringComparison.OrdinalIgnoreCase)) return true;
            KeepOutfit(now);
            WriteModel(pick == null ? null : pick.File.Id);
            HashSet<string> off = Off();
            WearOutfit(next, off);
            WriteOff(off);
            if (pick != null) OnTop(pick.File.Id);
            Apply();
            return true;
        }

        // The model offered and worn, kept by id ("capri" for hers). Before there was one, the model pack on last was worn,
        // so that one stays on.
        private const string ModelFile = "model.txt";

        private string WornModel()
        {
            string file = Path.Combine(folder, ModelFile);
            try { if (File.Exists(file)) { string kept = File.ReadAllText(file).Trim(); return kept.Length == 0 || string.Equals(kept, OwnModel, StringComparison.OrdinalIgnoreCase) ? null : kept; } }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
            List<string> order = StackOrder();
            List<Mod> models = All.FindAll(one => one.Skin && one.On && !one.File.Accessory);
            if (models.Count == 0) { WriteModel(null); return null; }
            models.Sort((a, b) => order.IndexOf(a.File.Id).CompareTo(order.IndexOf(b.File.Id)));
            string was = models[models.Count - 1].File.Id;
            WriteModel(was);
            return was;
        }

        private void WriteModel(string id)
        {
            try
            {
                Directory.CreateDirectory(folder);
                File.WriteAllText(Path.Combine(folder, ModelFile), id ?? OwnModel);
                if (id == null) return;
                List<string> order = WornOrder();
                order.RemoveAll(one => string.Equals(one, id, StringComparison.OrdinalIgnoreCase));
                order.Insert(0, id);
                if (order.Count > 40) order.RemoveRange(40, order.Count - 40);
                File.WriteAllLines(Path.Combine(folder, WornOrderFile), order.ToArray());
            }
            catch (IOException error) { Brain.Log("mods", -1, error.Message); }
            catch (UnauthorizedAccessException error) { Brain.Log("mods", -1, error.Message); }
        }

        // Her own art is the model when no model pack is on; its outfit is kept under this name, which is her pack's id too.
        internal const string OwnModel = "capri";

        // Her own model pack, as every model pack is a mod: carried in the exe for now and laid in, or a newer one.
        internal const string HerPackResource = "Neon.Skin.starter.neon-skin";
        private const string HerPackFile = "neon-pack.txt";

        private static bool Hers(Mod mod) { return mod != null && mod.Skin && !mod.File.Accessory && string.Equals(mod.File.Id, OwnModel, StringComparison.OrdinalIgnoreCase); }

        internal Mod HerPack { get { return All.Find(Hers); } }

        // Her pack pulled by the mods repo's index (D-007): never laid in or switched on; her own art shows in its place.
        private static bool HerPulled { get { return ModsOff.Why(OwnModel) != null; } }

        private string HerKept { get { return Path.Combine(SkinPlace(OwnModel), OwnModel + SkinExtension); } }

        // Her pack worn: on, the model worn, and hers in truth.
        internal bool HerPackWorn
        {
            get
            {
                Mod pack = HerPack;
                return pack != null && pack.On && string.Equals(ModelNow(), OwnModel, StringComparison.OrdinalIgnoreCase) && HerPackOurs;
            }
        }

        // Hers in truth: the kept file is the carried copy or on our signed list, its folder holds no strips and the same
        // files. Read again only when either changes on disk; a pack under her id that isn't is another model, logged once.
        internal bool HerPackOurs
        {
            get
            {
                if (HerPack == null) return false;
                string home = SkinHome(OwnModel), stamp = Stamp(HerKept, home);
                if (stamp == herStamp) return herTrusted;
                byte[] bytes = ReadIf(HerKept);
                bool ours = bytes != null && OursBytes(bytes) && Holds(home, bytes);
                herStamp = stamp;
                herTrusted = ours;
                // Logged once a clash: hers again, the next clash is logged too.
                if (ours) clashSaid = false;
                if (!ours && !clashSaid)
                {
                    clashSaid = true;
#if CHECKS
                    ClashLogs++;
#endif
                    Brain.Log("mods", -1, "A model pack under her id \"" + OwnModel + "\" isn't hers (not this build's and not on our list): worn as another model.");
                }
                return ours;
            }
        }

        private string herStamp;
        private bool herTrusted, clashSaid;
#if CHECKS
        // How often the clash was logged, for the checks.
        internal int ClashLogs;
#endif

        // Her stories in her pack, for her own lore file to take new pieces from; null without her pack in truth.
        internal string HerLore { get { return HerPackOurs ? Path.Combine(SkinHome(OwnModel), Lore.PackName) : null; } }

        // Exact prior full model archive from the installed 0.10.809 core.
        // A local version marker alone is never evidence of ownership.
        private const string PreviousFullModel = "60ef661f8238119d9122634059018e8d10bba1c29505cb93c982833c3ef8a813";

        private static bool OursBytes(byte[] bytes)
        {
            string hash = Sha(bytes);
            return hash == CarriedHash || hash == PreviousFullModel || OnTrustedList(OwnModel, bytes);
        }

        private static string Stamp(string kept, string home)
        {
            StringBuilder said = new StringBuilder();
            try
            {
                if (File.Exists(kept)) { FileInfo one = new FileInfo(kept); said.Append(one.Length).Append('@').Append(one.LastWriteTimeUtc.Ticks).Append('|'); }
                if (Directory.Exists(home))
                    foreach (string file in Directory.GetFiles(home))
                    {
                        FileInfo one = new FileInfo(file);
                        said.Append(one.Name).Append(':').Append(one.Length).Append('@').Append(one.LastWriteTimeUtc.Ticks).Append('|');
                    }
            }
            catch (IOException) { return Guid.NewGuid().ToString("N"); }
            catch (UnauthorizedAccessException) { return Guid.NewGuid().ToString("N"); }
            return said.ToString();
        }

        // House art isn't a desktop strip. Like the pack text, it must match the trusted archive byte for byte.
        private static bool Holds(string home, byte[] pack)
        {
            try
            {
                if (HasStrips(home)) return false;
                using (ZipArchive zip = new ZipArchive(new MemoryStream(pack), ZipArchiveMode.Read))
                    foreach (string name in new[] { SkinDetails, Brain.PersonalityName, Lore.PackName, HouseSheet })
                    {
                        ZipArchiveEntry entry = zip.GetEntry(name);
                        string file = Path.Combine(home, name);
                        if (entry == null) { if (File.Exists(file)) return false; continue; }
                        byte[] packed;
                        using (Stream read = entry.Open())
                        using (MemoryStream copy = new MemoryStream()) { read.CopyTo(copy); packed = copy.ToArray(); }
                        byte[] there = ReadIf(file);
                        if (there == null || !Same(there, packed)) return false;
                    }
                return true;
            }
            catch (InvalidDataException) { return false; }
            catch (IOException) { return false; }
        }

        private static byte[] ReadIf(string file)
        {
            try { return File.Exists(file) ? File.ReadAllBytes(file) : null; }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }

        private static bool Same(byte[] one, byte[] other)
        {
            if (one == null || other == null || one.Length != other.Length) return false;
            for (int at = 0; at < one.Length; at++) if (one[at] != other[at]) return false;
            return true;
        }

        private static string Sha(byte[] bytes)
        {
            using (System.Security.Cryptography.SHA256 sha = System.Security.Cryptography.SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
        }

        // The carried copy's hash, worked out once.
        private static string carriedHash;
        private static string CarriedHash
        {
            get
            {
                if (carriedHash == null) { byte[] carried = CarriedHerPack(); carriedHash = carried == null ? "" : Sha(carried); }
                return carriedHash;
            }
        }

        internal static byte[] CarriedHerPack()
        {
            try
            {
                using (Stream from = typeof(Mods).Assembly.GetManifestResourceStream(HerPackResource))
                {
                    if (from == null) return null;
                    using (MemoryStream copy = new MemoryStream()) { from.CopyTo(copy); return copy.ToArray(); }
                }
            }
            catch (IOException) { return null; }
        }

        // Her pack laid in from the exe: on the first time, then as they left it. Laid again for a newer version, a changed
        // copy of the one laid, no model left on, or a pack under her id that isn't hers; a removed one waits for a newer.
        internal void LayHerPack() { LayHerPack(false); }

        // forced: no other model pack is installed, so hers is laid in now, on.
        private void LayHerPack(bool forced)
        {
            byte[] carried = CarriedHerPack();
            if (carried == null) return;
            string version = PackVersion(carried), hash = CarriedHash, record = Path.Combine(folder, HerPackFile), laidVersion = null, laidHash = null;
            try
            {
                string prior = File.Exists(record) ? record : Path.Combine(folder, "capri-pack.txt");
                if (File.Exists(prior))
                {
                    string[] kept = File.ReadAllText(prior).Trim().Split(' ');
                    laidVersion = kept[0];
                    if (kept.Length > 1) laidHash = kept[1];
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            Mod pack = HerPack;
            bool lay;
            bool none = forced || !All.Exists(one => one.Skin && one.On && !one.File.Accessory);
            // No model pack on (left so by an older build, or switched off by hand): one installed goes on, hers among
            // them, the last worn first; hers is laid in only when none is installed.
            Mod takes = none && !forced ? Successor(null) : null;
            if (takes != null)
            {
                TakeOver(takes);
                none = false;
            }
            if (HerPulled) return;
            // Installed model files survive even if registration failed. This
            // prevents replacement only. It grants no trust to the existing pack.
            string home = SkinHome(OwnModel);
            if (File.Exists(Path.Combine(home, Brain.PersonalityName)) ||
                File.Exists(Path.Combine(home, Lore.PackName))) return;
            if (pack == null) lay = laidVersion == null || NewerVersion(version, laidVersion) || none;
            else
            {
                byte[] installed = ReadIf(HerKept);
                string installedHash = installed == null ? "" : Sha(installed);
                if (installedHash == PreviousFullModel) return;
                if (installed == null || !OursBytes(installed)) lay = true;
                else if (installedHash == laidHash) lay = hash != laidHash;
                else lay = NewerVersion(version, pack.File.Version);
            }
            if (!lay) return;
            string file = Path.Combine(Path.GetTempPath(), "neon-pack-" + Guid.NewGuid().ToString("N"), OwnModel + SkinExtension);
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                File.WriteAllBytes(file, carried);
                ImportSkin(file, laidVersion == null || none, true);
                Directory.CreateDirectory(folder);
                File.WriteAllText(record, version + " " + hash);
                Brain.Log("mods", -1, "Laid in her own pack, " + OwnModel + " " + version + ".");
            }
            catch (ModException error) { Brain.Log("mods", -1, "Her own pack couldn't be laid in: " + error.Message); }
            catch (IOException error) { Brain.Log("mods", -1, "Her own pack couldn't be laid in: " + error.Message); }
            catch (UnauthorizedAccessException error) { Brain.Log("mods", -1, "Her own pack couldn't be laid in: " + error.Message); }
            finally
            {
                try { Directory.Delete(Path.GetDirectoryName(file), true); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        // A model pack going off or out matters when it is worn or the last one on.
        private bool Needed(Mod leaving)
        {
            return string.Equals(ModelNow(), leaving.File.Id, StringComparison.OrdinalIgnoreCase)
                || !All.Exists(one => one.Skin && one.On && !one.File.Accessory && !string.Equals(one.File.Id, leaving.File.Id, StringComparison.OrdinalIgnoreCase));
        }

        // The one taking its place: a model pack on first, then one installed and off, the last worn first in each; never
        // one her list keeps off (ModsOff); null when no other model pack is installed.
        private Mod Successor(Mod leaving)
        {
            List<string> order = WornOrder();
            List<Mod> others = All.FindAll(one => one.Skin && !one.File.Accessory && ModsOff.Why(one.File.Id) == null
                && (leaving == null || !string.Equals(one.File.Id, leaving.File.Id, StringComparison.OrdinalIgnoreCase)));
            Func<Mod, int> place = one => { int at = order.FindIndex(id => string.Equals(id, one.File.Id, StringComparison.OrdinalIgnoreCase)); return at < 0 ? int.MaxValue : at; };
            Mod best = null;
            foreach (Mod one in others)
                if (best == null || one.On && !best.On || one.On == best.On && place(one) < place(best)) best = one;
            return best;
        }

        // The one taking its place switched on and worn; with none, her pack laid in again, on and worn, or her own art
        // when her pack is pulled.
        private void TakeOver(Mod next)
        {
            if (next == null && HerPulled) { Wear(null); return; }
            if (next == null) { LayHerPack(true); Wear(OwnModel); return; }
            if (!next.On)
            {
                HashSet<string> off = Off();
                off.Remove(next.File.Id);
                WriteOff(off);
                next.On = true;
            }
            Wear(next.File.Id);
        }

        // The models worn, the newest first, so the one worn last takes over.
        private const string WornOrderFile = "models-worn.txt";

        private List<string> WornOrder()
        {
            try
            {
                string file = Path.Combine(folder, WornOrderFile);
                if (File.Exists(file)) return new List<string>(File.ReadAllLines(file)).FindAll(line => line.Trim().Length > 0);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return new List<string>();
        }

        internal const string NoOtherModel = "No other model pack is downloaded.";
        internal const string NoneCanTakeOver = "No other model pack can take over.";
        internal const string LastModelOn = "That was the last model pack on.";

        // Why none takes a leaving model pack's place: none other downloaded, or only ones that can't come on.
        private string NoneTakes(Mod leaving)
        {
            return All.Exists(one => one.Skin && !one.File.Accessory && !string.Equals(one.File.Id, leaving.File.Id, StringComparison.OrdinalIgnoreCase)) ? NoneCanTakeOver : NoOtherModel;
        }

        // The version in a pack's skin.json, or "" when it can't be read.
        private static string PackVersion(byte[] pack)
        {
            try
            {
                using (ZipArchive zip = new ZipArchive(new MemoryStream(pack), ZipArchiveMode.Read))
                {
                    ZipArchiveEntry details = zip.GetEntry(SkinDetails);
                    if (details == null) return "";
                    using (Stream read = details.Open())
                    using (MemoryStream copy = new MemoryStream())
                    {
                        read.CopyTo(copy);
                        Match found = Regex.Match(Encoding.UTF8.GetString(copy.ToArray()), "\"version\"\\s*:\\s*\"([^\"]*)\"");
                        return found.Success ? found.Groups[1].Value : "";
                    }
                }
            }
            catch (InvalidDataException) { return ""; }
            catch (IOException) { return ""; }
        }

        private static bool NewerVersion(string version, string than)
        {
            System.Version a, b;
            if (!System.Version.TryParse(version ?? "", out a)) return false;
            return !System.Version.TryParse(than ?? "", out b) || a > b;
        }
        private const string OutfitsFile = "outfits.txt";

#if CHECKS
        // For the checks: a model pack taken in and worn, as picking it after it is offered does.
        internal Mod ImportWorn(string file)
        {
            Mod taken = Import(file, null);
            if (taken != null && taken.Skin && !taken.File.Accessory) Wear(taken.File.Id);
            return taken == null ? null : All.Find(one => one.File.Id == taken.File.Id) ?? taken;
        }
#endif

        // The model pack worn, or hers.
        internal string ModelNow()
        {
            string worn = WornModel();
            Mod on = worn == null ? null : All.Find(one => one.Skin && one.On && !one.File.Accessory && string.Equals(one.File.Id, worn, StringComparison.OrdinalIgnoreCase));
            return on == null ? OwnModel : on.File.Id;
        }

        // The model packs on: each one offered to be worn. Hers is offered as Capri, first, by every list that shows them.
        internal List<Mod> Offered { get { return All.FindAll(one => one.Skin && one.On && !one.File.Accessory && !Hers(one)); } }

        // Each model's wearables, one line a model: its id, a tab, the wearables' ids it had on.
        private Dictionary<string, List<string>> Outfits()
        {
            Dictionary<string, List<string>> read = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            string file = Path.Combine(folder, OutfitsFile);
            try
            {
                if (File.Exists(file))
                    foreach (string line in File.ReadAllLines(file))
                    {
                        string[] parts = line.Split('\t');
                        if (parts.Length == 2 && parts[0].Length > 0) read[parts[0]] = new List<string>(parts[1].Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries));
                    }
            }
            catch (IOException error) { Brain.Log("mods", -1, error.Message); }
            catch (UnauthorizedAccessException error) { Brain.Log("mods", -1, error.Message); }
            return read;
        }

        internal List<string> OutfitOf(string model)
        {
            List<string> worn;
            return Outfits().TryGetValue(model ?? OwnModel, out worn) ? worn : null;
        }

        // What the model wears now, kept under it.
        private void KeepOutfit(string model)
        {
            Dictionary<string, List<string>> all = Outfits();
            all[model ?? OwnModel] = All.FindAll(one => one.Skin && one.On && one.File.Accessory).ConvertAll(one => one.File.Id);
            WriteOutfits(all);
        }

        // The wearables a model has on: what she wears now for the model on, its kept outfit for another.
        internal List<string> WornBy(string model)
        {
            if (string.Equals(model ?? OwnModel, ModelNow(), StringComparison.OrdinalIgnoreCase)) return All.FindAll(one => one.Skin && one.On && one.File.Accessory).ConvertAll(one => one.File.Id);
            return OutfitOf(model) ?? new List<string>();
        }

        // A wearable on or off for a model: through her mods for the model on, in its kept outfit for another.
        internal void SetWorn(string model, string id, bool on)
        {
            Mod pack = All.Find(one => one.Skin && one.File.Wearable && string.Equals(one.File.Id, id, StringComparison.OrdinalIgnoreCase));
            if (pack == null) return;
            if (string.Equals(model ?? OwnModel, ModelNow(), StringComparison.OrdinalIgnoreCase)) { if (pack.On != on) Set(pack, on, null); return; }
            Dictionary<string, List<string>> all = Outfits();
            List<string> worn;
            if (!all.TryGetValue(model, out worn)) all[model] = worn = new List<string>();
            worn.RemoveAll(one => string.Equals(one, id, StringComparison.OrdinalIgnoreCase));
            if (on) worn.Add(pack.File.Id);
            WriteOutfits(all);
        }

        private void WriteOutfits(Dictionary<string, List<string>> all)
        {
            List<string> lines = new List<string>();
            foreach (KeyValuePair<string, List<string>> one in all) lines.Add(one.Key + "\t" + string.Join(",", one.Value.ToArray()));
            try
            {
                Directory.CreateDirectory(folder);
                File.WriteAllLines(Path.Combine(folder, OutfitsFile), lines.ToArray());
            }
            catch (IOException error) { Brain.Log("mods", -1, error.Message); }
            catch (UnauthorizedAccessException error) { Brain.Log("mods", -1, error.Message); }
        }

        // The model's kept wearables on and every other off; a model with none kept wears none.
        private void WearOutfit(string model, HashSet<string> off)
        {
            List<string> worn = OutfitOf(model) ?? new List<string>();
            foreach (Mod one in All)
            {
                if (!one.Skin || !one.File.Accessory) continue;
                bool wear = worn.Exists(id => string.Equals(id, one.File.Id, StringComparison.OrdinalIgnoreCase)) && ModsOff.Why(one.File.Id) == null;
                one.On = wear;
                if (wear) off.Remove(one.File.Id); else off.Add(one.File.Id);
            }
        }

        private const string StackFile = "stack.txt";

        // What she wears, bottom first, in the order it was put on: the model worn and the wearables on.
        internal List<Mod> SkinStack
        {
            get
            {
                List<string> order = StackOrder();
                string worn = ModelNow();
                List<Mod> on = All.FindAll(mod => mod.Skin && mod.On && (mod.File.Accessory || string.Equals(mod.File.Id, worn, StringComparison.OrdinalIgnoreCase)));
                on.Sort(delegate(Mod one, Mod other)
                {
                    int a = order.IndexOf(one.File.Id), b = order.IndexOf(other.File.Id);
                    if (a < 0 && b < 0) return string.CompareOrdinal(one.File.Id, other.File.Id);
                    return a < 0 ? 1 : b < 0 ? -1 : a.CompareTo(b);
                });
                return on;
            }
        }

        private List<string> StackOrder()
        {
            string file = Path.Combine(folder, StackFile);
            try { return File.Exists(file) ? new List<string>(File.ReadAllLines(file)) : new List<string>(); }
            catch (IOException) { return new List<string>(); }
            catch (UnauthorizedAccessException) { return new List<string>(); }
        }

        private void OnTop(string id)
        {
            List<string> order = StackOrder();
            order.Remove(id);
            order.Add(id);
            try
            {
                Directory.CreateDirectory(folder);
                File.WriteAllLines(Path.Combine(folder, StackFile), order.ToArray());
            }
            catch (IOException error) { Brain.Log("mods", -1, error.Message); }
            catch (UnauthorizedAccessException error) { Brain.Log("mods", -1, error.Message); }
        }

        private void RemoveSkin(Mod mod)
        {
            string home = SkinHome(mod.File.Id);
            if (Directory.Exists(home))
            {
                Companion.SkinFolder = null;
                Companion.SkinAccessories = new string[0];
                Directory.Delete(home, true);
            }
        }

        private void ApplySkin()
        {
            Retime(SkinStack);
            GatherMoves(SkinStack);
            string wanted = WantedSkin();
            string colours = string.Join(",", ColoursNow), layers = string.Join("|", WantedAccessories());
            bool hers = HerPackWorn;
            if (wanted != Companion.SkinFolder || lastSkin != wanted || colours != lastColours || layers != string.Join("|", Companion.SkinAccessories) || layers != lastAccessories) Reskin(wanted);
            // Her pack switched or taken away draws the same art; her slang and personality are heard anyway.
            else if (hers != lastHers && SkinChanged != null) SkinChanged();
            lastHers = hers;
        }

        private string lastSkin, lastAccessories = "";
        private bool lastHers;

        // The one model pack on is her body, drawn whole; with none, her own art. Her own pack with no strips of its own
        // is her art as the exe carries it.
        private string WantedSkin()
        {
            Mod model = SkinStack.Find(one => !one.File.Accessory);
            if (model != null && Hers(model) && HerPackOurs && !HasStrips(SkinHome(model.File.Id))) return null;
            return model == null ? null : SkinHome(model.File.Id);
        }

        private static bool HasStrips(string home)
        {
            try { return Directory.Exists(home) && Array.Exists(Directory.GetFiles(home, "*.png"), file => Path.GetFileName(file) != HouseSheet); }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        // Every wearable on, bottom first, each "=" (drawn as it is) over the model.
        private string[] WantedAccessories()
        {
            List<Mod> stack = SkinStack;
            List<string> layers = new List<string>();
            for (int i = 0; i < stack.Count; i++)
            {
                // The model is the body; only wearables go over it.
                if (!stack[i].File.Accessory) continue;
                layers.Add("=" + SkinHome(stack[i].File.Id));
            }
            return layers.ToArray();
        }

        private void Reskin() { Reskin(WantedSkin()); }

        // A model's fit changed (the Anchors tab): her art put together again with it.
        internal void Refit() { Reskin(); }

        private void Reskin(string wanted)
        {
            Companion.SkinFolder = wanted;
            Companion.SkinAccessories = WantedAccessories();
            lastSkin = wanted;
            lastAccessories = string.Join("|", Companion.SkinAccessories);
            string[] now = ColoursNow;
            lastColours = string.Join(",", now);
            ArtColors.Set(now);
            if (SkinChanged != null) SkinChanged();
        }
    }

    // What a whole skin stacked over another changes from her art, shared with Mac and Linux: ARGB pixels,
    // unpremultiplied. Tiny specks dropped, soft edges beside a change kept, enclosed holes filled, so cat ears come
    // out whole and her outline doesn't.
    internal static class SkinLayers
    {
        internal static int[] Changed(int[] top, int[] under, int width, int height)
        {
            int count = width * height;
            byte[] diff = new byte[count];
            bool[] keep = new bool[count];
            for (int i = 0; i < count; i++)
            {
                int a = top[i], b = under[i];
                int alphaA = (a >> 24) & 255, alphaB = (b >> 24) & 255, most = Math.Abs(alphaA - alphaB);
                for (int shift = 0; shift < 24; shift += 8)
                {
                    int one = ((a >> shift) & 255) * alphaA / 255, two = ((b >> shift) & 255) * alphaB / 255;
                    most = Math.Max(most, Math.Abs(one - two));
                }
                diff[i] = (byte)most;
                keep[i] = most > 40;
            }
            int[] queue = new int[count];
            bool[] seen = new bool[count];
            for (int start = 0; start < count; start++)
            {
                if (!keep[start] || seen[start]) continue;
                int head = 0, tail = 0;
                queue[tail++] = start;
                seen[start] = true;
                while (head < tail)
                {
                    int at = queue[head++], x = at % width, y = at / width;
                    for (int dy = -1; dy <= 1; dy++)
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            int nx = x + dx, ny = y + dy;
                            if (nx < 0 || ny < 0 || nx >= width || ny >= height) continue;
                            int next = ny * width + nx;
                            if (keep[next] && !seen[next]) { seen[next] = true; queue[tail++] = next; }
                        }
                }
                if (tail < 24) for (int i = 0; i < tail; i++) keep[queue[i]] = false;
            }
            bool[] strong = (bool[])keep.Clone();
            for (int pass = 0; pass < 2; pass++)
            {
                bool[] senpai = (bool[])keep.Clone();
                for (int at = 0; at < count; at++)
                {
                    if (keep[at] || diff[at] <= 10 || ((top[at] >> 24) & 255) == 0) continue;
                    int x = at % width, y = at / width;
                    for (int dy = -1; dy <= 1 && !senpai[at]; dy++)
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            int nx = x + dx, ny = y + dy;
                            if (nx >= 0 && ny >= 0 && nx < width && ny < height && keep[ny * width + nx]) { senpai[at] = true; break; }
                        }
                }
                keep = senpai;
            }
            Array.Clear(seen, 0, count);
            for (int start = 0; start < count; start++)
            {
                if (strong[start] || seen[start]) continue;
                int head = 0, tail = 0;
                bool edge = false;
                long total = 0;
                queue[tail++] = start;
                seen[start] = true;
                while (head < tail)
                {
                    int at = queue[head++], x = at % width, y = at / width;
                    total += diff[at];
                    if (x == 0 || y == 0 || x == width - 1 || y == height - 1) edge = true;
                    if (x > 0 && !strong[at - 1] && !seen[at - 1]) { seen[at - 1] = true; queue[tail++] = at - 1; }
                    if (x < width - 1 && !strong[at + 1] && !seen[at + 1]) { seen[at + 1] = true; queue[tail++] = at + 1; }
                    if (y > 0 && !strong[at - width] && !seen[at - width]) { seen[at - width] = true; queue[tail++] = at - width; }
                    if (y < height - 1 && !strong[at + width] && !seen[at + width]) { seen[at + width] = true; queue[tail++] = at + width; }
                }
                if (!edge && total > 16L * tail) for (int i = 0; i < tail; i++) keep[queue[i]] = true;
            }
            int[] result = new int[count];
            for (int i = 0; i < count; i++) if (keep[i] && ((top[i] >> 24) & 255) > 0) result[i] = top[i];
            return result;
        }

        // What a whole skin takes away from her art, like her spiky hair under a hair-down sheet: where her own art is solid
        // and the skin is clear, specks dropped, a pixel wider for the soft edge of the look under it, cut before Changed.
        internal static bool[] Removed(int[] top, int[] under, int width, int height)
        {
            int count = width * height;
            bool[] cut = new bool[count], seen = new bool[count];
            for (int i = 0; i < count; i++) cut[i] = ((under[i] >> 24) & 255) >= 64 && ((top[i] >> 24) & 255) < 32;
            int[] queue = new int[count];
            for (int start = 0; start < count; start++)
            {
                if (!cut[start] || seen[start]) continue;
                int head = 0, tail = 0;
                queue[tail++] = start;
                seen[start] = true;
                while (head < tail)
                {
                    int at = queue[head++], x = at % width, y = at / width;
                    for (int dy = -1; dy <= 1; dy++)
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            int nx = x + dx, ny = y + dy;
                            if (nx < 0 || ny < 0 || nx >= width || ny >= height) continue;
                            int next = ny * width + nx;
                            if (cut[next] && !seen[next]) { seen[next] = true; queue[tail++] = next; }
                        }
                }
                if (tail < 24) for (int i = 0; i < tail; i++) cut[queue[i]] = false;
            }
            bool[] wider = (bool[])cut.Clone();
            for (int at = 0; at < count; at++)
            {
                if (cut[at] || ((top[at] >> 24) & 255) >= 32) continue;
                int x = at % width, y = at / width;
                for (int dy = -1; dy <= 1 && !wider[at]; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int nx = x + dx, ny = y + dy;
                        if (nx >= 0 && ny >= 0 && nx < width && ny < height && cut[ny * width + nx]) { wider[at] = true; break; }
                    }
            }
            return wider;
        }
    }

#if !CROSS
    internal sealed partial class Companion
    {
        internal static volatile string SkinFolder;
        internal static volatile string[] SkinAccessories = new string[0];
        internal static volatile bool LegacyArt;

        internal static Size ArtSize(string name)
        {
            using (Stream image = Assembly2.GetManifestResourceStream(name))
            using (Bitmap art = new Bitmap(image))
                return art.Size;
        }

        private static readonly System.Reflection.Assembly Assembly2 = System.Reflection.Assembly.GetExecutingAssembly();

        private const string SpriteLead = "Neon.Sprite.";

        // Her skin's picture for name, or null to use her own, not yet coloured.
        private static Bitmap SkinArt(string name)
        {
            string skin = SkinFolder;
            if (skin == null || !name.StartsWith(SpriteLead, StringComparison.Ordinal)) return null;
            string file = Path.Combine(skin, name.Substring(SpriteLead.Length));
            if (!File.Exists(file))
            {
                // One the pack draws the same as another, facing left as that one does.
                string strip = name.Substring(SpriteLead.Length, name.Length - SpriteLead.Length - 4), left = strip.EndsWith("_flipped", StringComparison.Ordinal) ? "_flipped" : "";
                string from = Mods.SameAs(strip.Substring(0, strip.Length - left.Length));
                if (from != null) file = Path.Combine(skin, from + left + ".png");
            }
            return SkinPicture(file, name);
        }

        private static Bitmap SkinPicture(string file, string name)
        {
            try
            {
                if (!File.Exists(file)) return null;
                using (MemoryStream bytes = new MemoryStream(File.ReadAllBytes(file)))
                using (Bitmap original = new Bitmap(bytes))
                    return new Bitmap(original);
            }
            catch (Exception error)
            {
                // An installed picture can be damaged or replaced before her art is reloaded.
                if (!(error is IOException || error is UnauthorizedAccessException || error is ArgumentException || error is OutOfMemoryException || error is System.Runtime.InteropServices.ExternalException)) throw;
                Brain.Log("mods", -1, "Skin picture " + name + ": " + error.Message);
                return null;
            }
        }

        // Each accessory that has this strip is drawn over it, like cat ears over whichever outfit she has on. Her colours go on after,
        // so an accessory drawn in her hair colour follows My Colors.
        private static Bitmap Dressed(Bitmap original, string name)
        {
            string[] layers = SkinAccessories;
            if (layers.Length == 0 || !name.StartsWith(SpriteLead, StringComparison.Ordinal)) return original;
            Bitmap layered = null;
            foreach (string entry in layers)
            {
                bool whole = entry.StartsWith("~", StringComparison.Ordinal);
                string folder = entry.TrimStart('=', '~');
                byte[] cut = null;
                using (Bitmap layer = whole ? Changes(folder, name, out cut) : SkinPicture(Path.Combine(folder, name.Substring(SpriteLead.Length)), name))
                {
                    if (layer == null || layer.Size != original.Size) continue;
                    if (layered == null)
                    {
                        layered = new Bitmap(original.Width, original.Height, PixelFormat.Format32bppArgb);
                        using (Graphics paper = Graphics.FromImage(layered))
                        {
                            paper.CompositingMode = System.Drawing.Drawing2D.CompositingMode.SourceCopy;
                            paper.DrawImage(original, new Rectangle(0, 0, original.Width, original.Height));
                        }
                    }
                    if (cut != null) Cut(layered, cut);
                    using (Graphics paper = Graphics.FromImage(layered)) paper.DrawImage(layer, new Rectangle(0, 0, layer.Width, layer.Height));
                }
            }
            if (layered == null) return original;
            original.Dispose();
            return layered;
        }

        // What a whole skin stacked over another changes from her own art, worked out once per strip and kept as a small PNG.
        private static readonly Dictionary<string, byte[]> changes = new Dictionary<string, byte[]>();
        // And what it takes away, a bit a pixel; null where it takes nothing.
        private static readonly Dictionary<string, byte[]> cuts = new Dictionary<string, byte[]>();

        private static Bitmap Changes(string folder, string name, out byte[] cut)
        {
            cut = null;
            string file = Path.Combine(folder, name.Substring(SpriteLead.Length));
            string key;
            try { if (!File.Exists(file)) return null; key = file + "|" + File.GetLastWriteTimeUtc(file).Ticks; }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
            byte[] kept;
            lock (changes) { changes.TryGetValue(key, out kept); cuts.TryGetValue(key, out cut); }
            if (kept == null)
            {
                using (Bitmap skin = SkinPicture(file, name))
                using (Stream stream = skin == null ? null : Assembly2.GetManifestResourceStream(Mods.BaseArt(name, skin.Width, skin.Height)))
                {
                    if (skin == null || stream == null) return null;
                    using (Bitmap own = new Bitmap(stream))
                    {
                        if (own.Size != skin.Size) return null;
                        int[] top = Pixels(skin), under = Pixels(own);
                        using (Bitmap made = Changed(top, under, skin.Width, skin.Height))
                        using (MemoryStream png = new MemoryStream())
                        {
                            made.Save(png, ImageFormat.Png);
                            kept = png.ToArray();
                        }
                        bool[] removed = SkinLayers.Removed(top, under, skin.Width, skin.Height);
                        byte[] bits = new byte[(removed.Length + 7) / 8];
                        bool any = false;
                        for (int i = 0; i < removed.Length; i++) if (removed[i]) { bits[i >> 3] |= (byte)(1 << (i & 7)); any = true; }
                        cut = any ? bits : null;
                    }
                }
                lock (changes) { changes[key] = kept; cuts[key] = cut; }
            }
            using (MemoryStream bytes = new MemoryStream(kept))
            using (Bitmap read = new Bitmap(bytes))
                return new Bitmap(read);
        }

        private static int[] Pixels(Bitmap image)
        {
            Rectangle all = new Rectangle(0, 0, image.Width, image.Height);
            int[] pixels = new int[image.Width * image.Height];
            using (Bitmap plain = image.PixelFormat == PixelFormat.Format32bppArgb ? null : new Bitmap(image.Width, image.Height, PixelFormat.Format32bppArgb))
            {
                Bitmap source = image;
                if (plain != null)
                {
                    using (Graphics paper = Graphics.FromImage(plain))
                    {
                        paper.CompositingMode = System.Drawing.Drawing2D.CompositingMode.SourceCopy;
                        paper.DrawImage(image, all);
                    }
                    source = plain;
                }
                BitmapData data = source.LockBits(all, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                try { System.Runtime.InteropServices.Marshal.Copy(data.Scan0, pixels, 0, pixels.Length); }
                finally { source.UnlockBits(data); }
            }
            return pixels;
        }

        // Pixels of skin clearly differing from own: specks under 24 pixels dropped, a two-pixel soft edge kept,
        // enclosed holes filled only where they changed too, so ears over her hair keep the hair inside but a hat near
        // her hair colour stays solid. As the Skin Kit's.
        private static Bitmap Changed(int[] skin, int[] own, int width, int height)
        {
            int count = width * height;
            int[] result = SkinLayers.Changed(skin, own, width, height);
            Bitmap made = new Bitmap(width, height, PixelFormat.Format32bppArgb);
            BitmapData data = made.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            try { System.Runtime.InteropServices.Marshal.Copy(result, 0, data.Scan0, count); }
            finally { made.UnlockBits(data); }
            return made;
        }

        // The pixels a whole skin takes away, cleared from the look under it.
        private static void Cut(Bitmap layered, byte[] cut)
        {
            int count = layered.Width * layered.Height;
            if (cut.Length * 8 < count) return;
            int[] pixels = Pixels(layered);
            for (int i = 0; i < count; i++) if ((cut[i >> 3] & (1 << (i & 7))) != 0) pixels[i] = 0;
            BitmapData data = layered.LockBits(new Rectangle(0, 0, layered.Width, layered.Height), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            try { System.Runtime.InteropServices.Marshal.Copy(pixels, 0, data.Scan0, count); }
            finally { layered.UnlockBits(data); }
        }

        internal static Bitmap Finished(Bitmap original)
        {
            using (Bitmap coloured = ArtColors.Apply(original)) return Premultiplied(coloured ?? original);
        }

        private static Bitmap Premultiplied(Bitmap original)
        {
            Bitmap copy = new Bitmap(original.Width, original.Height, PixelFormat.Format32bppPArgb);
            using (Graphics graphics = Graphics.FromImage(copy))
            {
                graphics.CompositingMode = System.Drawing.Drawing2D.CompositingMode.SourceCopy;
                graphics.DrawImage(original, new Rectangle(0, 0, copy.Width, copy.Height));
            }
            return copy;
        }

        // How she looks standing right now, outfit, accessories and colours included, for her Wardrobe.
        internal Bitmap LookNow()
        {
            Bitmap strip = idle.Strip;
            int width = strip.Width / Math.Max(1, idle.Count);
            return strip.Clone(new Rectangle(0, 0, width, strip.Height), strip.PixelFormat);
        }

        // Her look's colour by part: her skin where her face is, her hair at the crown, then her top, bottom and shoes down
        // the rest of her below the chin, bare skin left out. Each part is its most common colour, as #rrggbb.
        internal static Dictionary<string, string> PartColours(Bitmap look)
        {
            Dictionary<string, string> parts = new Dictionary<string, string>();
            if (look == null || look.Width < 2 || look.Height < 2) return parts;
            int width = look.Width, height = look.Height;
            int[] pixels = Pixels(look);
            int top = height, bottom = -1, left = width, right = -1;
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                    if ((pixels[y * width + x] >> 24 & 0xff) >= 128) { top = Math.Min(top, y); bottom = Math.Max(bottom, y); left = Math.Min(left, x); right = Math.Max(right, x); }
            if (bottom - top < 8) return parts;
            int tall = bottom - top + 1, wide = right - left + 1;
            Func<int, bool> skinLike = delegate(int c)
            {
                int r = c >> 16 & 0xff, g = c >> 8 & 0xff, b = c & 0xff;
                return r >= 120 && r > g && g > b && r - b >= 25 && r - b <= 150;
            };
            // The most common colour in rows from..to (fractions of her height) and the middle of her width, by a coarse
            // colour key, then the true colours under that key averaged.
            Func<double, double, double, Func<int, bool>, string> common = delegate(double from, double to, double middle, Func<int, bool> take)
            {
                Dictionary<int, int[]> keys = new Dictionary<int, int[]>();
                int y0 = top + (int)(from * tall), y1 = Math.Min(bottom, top + (int)Math.Ceiling(to * tall) - 1);
                int x0 = left + (int)((1 - middle) / 2 * wide), x1 = right - (int)((1 - middle) / 2 * wide);
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        int c = pixels[y * width + x];
                        if ((c >> 24 & 0xff) < 128 || !take(c)) continue;
                        int key = (c >> 20 & 0xf) << 8 | (c >> 12 & 0xf) << 4 | (c >> 4 & 0xf);
                        int[] sum;
                        if (!keys.TryGetValue(key, out sum)) keys[key] = sum = new int[4];
                        sum[0]++; sum[1] += c >> 16 & 0xff; sum[2] += c >> 8 & 0xff; sum[3] += c & 0xff;
                    }
                int[] most = null;
                foreach (int[] sum in keys.Values) if (most == null || sum[0] > most[0]) most = sum;
                return most == null ? null : string.Format("#{0:x2}{1:x2}{2:x2}", most[1] / most[0], most[2] / most[0], most[3] / most[0]);
            };
            string skin = common(0, 0.5, 0.6, skinLike);
            if (skin != null) parts["skin"] = skin;
            // Her chin: the last row of her face, where her skin colour still fills a good share of the middle.
            int chin = top + tall / 5;
            if (skin != null)
            {
                Color face = ColorTranslator.FromHtml(skin);
                Func<int, bool> faceLike = c => Math.Abs((c >> 16 & 0xff) - face.R) + Math.Abs((c >> 8 & 0xff) - face.G) + Math.Abs((c & 0xff) - face.B) <= 60;
                int gap = 0, last = -1;
                for (int y = top; y < top + tall * 6 / 10; y++)
                {
                    int count = 0;
                    for (int x = left + wide / 4; x <= right - wide / 4; x++) if (faceLike(pixels[y * width + x])) count++;
                    if (count * 6 >= wide / 2) { last = y; gap = 0; }
                    else if (last >= 0 && ++gap > Math.Max(2, tall / 30)) break;
                }
                if (last > top) chin = last;
            }
            Func<int, bool> notSkin = c => !skinLike(c);
            string hair = common(0, 0.08, 0.8, notSkin);
            if (hair != null) parts["hair"] = hair;
            double below = (double)(chin - top + 1) / tall, rest = 1 - below;
            string[] names = { "top", "bottom", "shoes" };
            double[][] bands = { new[] { 0.08, 0.38 }, new[] { 0.5, 0.85 }, new[] { 0.93, 1.0 } };
            for (int n = 0; n < names.Length; n++)
            {
                string found = common(below + bands[n][0] * rest, below + bands[n][1] * rest, 0.7, notSkin);
                if (found != null) parts[names[n]] = found;
            }
            return parts;
        }

        // A move's own strip from its skin, finished as her art is (his moves, Lachy 0.9.7).
        internal static Bitmap MoveArt(string file, string name)
        {
            using (Bitmap read = SkinPicture(file, "Neon.Sprite." + name + ".png"))
                return read == null ? null : Finished(read);
        }

        private void Reskinned()
        {
            // An update can replace the pictures and bands under the same folder name.
            packBandsFor = null;
            bandsFor = null;
            zonesFor = null;
            WearPersonality();
            Clip.ReloadAll();
            drawnClip = null;
            blinkWith = null;
            if (IsHandleCreated && !IsDisposed) RenderFrame();
        }

#if CHECKS
        private void CheckSkins(List<string> checks, string output)
        {
            Mods mods = ModList;
            Func<string, Color, Dictionary<string, byte[]>, string> pack = delegate(string id, Color paint, Dictionary<string, byte[]> extra)
            {
                string file = Path.Combine(output, id + Mods.SkinExtension);
                if (File.Exists(file)) File.Delete(file);
                using (ZipArchive zip = ZipFile.Open(file, ZipArchiveMode.Create))
                {
                    if (id != "nodetails") Put(zip, "skin.json", Encoding.UTF8.GetBytes("{\"format\":1,\"id\":\"" + id + "\",\"name\":\"" + id + "\"}"));
                    if (paint != Color.Empty)
                        using (Bitmap flat = new Bitmap(idle.Strip.Width, idle.Strip.Height, PixelFormat.Format32bppArgb))
                        using (MemoryStream made = new MemoryStream())
                        {
                            using (Graphics g = Graphics.FromImage(flat)) g.Clear(paint);
                            flat.Save(made, ImageFormat.Png);
                            Put(zip, "idle.png", made.ToArray());
                        }
                    if (extra != null) foreach (KeyValuePair<string, byte[]> entry in extra) Put(zip, entry.Key, entry.Value);
                }
                return file;
            };
            Func<Color> shown = delegate { return idle.Strip.GetPixel(0, 0); };
            Color original = shown();
            string red = pack("skin-red", Color.Red, null), blue = pack("skin-blue", Color.Blue, null);
            // Her own pack in, as on a start: the one left on when the others go.
            if (mods.HerPack == null) mods.LayHerPack();
            try
            {
                // A model pack taken in or turned on is offered, not worn: she stays as she is until one is picked.
                Mod redTaken = mods.Import(red, null);
                if (redTaken == null || !redTaken.On || shown() != original || mods.ModelNow() != Mods.OwnModel) throw new Exception("A model pack taken in was put on, or not offered: on " + (redTaken != null && redTaken.On) + ", worn " + mods.ModelNow());
                if (!mods.Wear("skin-red") || shown().R != 255 || shown().B != 0) throw new Exception("Wearing a model pack didn't change her art.");
                Bitmap untouched = walk.Strip;
                if (untouched.GetPixel(0, 0) == Color.Red) throw new Exception("A skin changed a strip it doesn't hold.");
                if (mods.Import(blue, null) == null || shown().R != 255) throw new Exception("A second model pack taken in took the worn one's place.");
                Mod redMod = mods.All.Find(mod => mod.File.Id == "skin-red"), blueMod = mods.All.Find(mod => mod.File.Id == "skin-blue");
                if (!redMod.On || !blueMod.On || mods.SkinStack.Count != 1 || mods.Offered.Count != 2) throw new Exception("Two model packs weren't both offered with one worn: red on " + redMod.On + ", blue on " + blueMod.On + ", worn " + mods.SkinStack.Count);
                mods.Wear("skin-blue");
                if (shown().B != 255 || mods.ModelNow() != "skin-blue" || mods.SkinStack.Count != 1) throw new Exception("Wearing the other model pack didn't take the first's place.");
                mods.Set(redMod, false, null);
                if (shown().B != 255 || redMod.On) throw new Exception("Turning off a model pack she wasn't wearing changed her.");
                // Red left off, so her own pack is the one left on: the worn one off puts hers on, her own art with it.
                mods.Set(blueMod, false, null);
                if (shown() != original || mods.ModelNow() != Mods.OwnModel) throw new Exception("Turning off the model pack she wore didn't bring her own art back.");
                mods.Set(redMod, true, null);
                if (mods.Wear("skin-blue")) throw new Exception("A model pack not offered was worn.");
                // What she wears is kept per model: a wearable on red stays with red, blue wears none, red brings it back.
                string hatFile = Path.Combine(output, "skin-hat" + Mods.SkinExtension);
                if (File.Exists(hatFile)) File.Delete(hatFile);
                using (ZipArchive zip = ZipFile.Open(hatFile, ZipArchiveMode.Create))
                {
                    Put(zip, "skin.json", Encoding.UTF8.GetBytes("{\"format\":1,\"id\":\"skin-hat\",\"name\":\"skin-hat\",\"accessory\":true}"));
                    using (Bitmap flat = new Bitmap(idle.Strip.Width, idle.Strip.Height, PixelFormat.Format32bppArgb))
                    using (MemoryStream made = new MemoryStream())
                    {
                        using (Graphics g = Graphics.FromImage(flat)) g.FillRectangle(Brushes.Lime, 0, 0, 4, 4);
                        flat.Save(made, ImageFormat.Png);
                        Put(zip, "idle.png", made.ToArray());
                    }
                }
                mods.Wear("skin-red");
                Mod hatMod = mods.Import(hatFile, null);
                bool hatOnRed = hatMod != null && hatMod.On;
                // An import reloads her mods, so the ones held from before are found again.
                redMod = mods.All.Find(mod => mod.File.Id == "skin-red");
                blueMod = mods.All.Find(mod => mod.File.Id == "skin-blue");
                mods.Set(blueMod, true, null);
                mods.Wear("skin-blue");
                hatMod = mods.All.Find(mod => mod.File.Id == "skin-hat");
                bool bareBlue = !hatMod.On && shown().B == 255;
                string blueSaw = "hat on " + hatMod.On + ", pixel " + shown();
                mods.Wear("skin-red");
                hatMod = mods.All.Find(mod => mod.File.Id == "skin-hat");
                bool hatBack = hatMod.On && mods.ModelNow() == "skin-red" && shown().G == 255;
                mods.Remove(hatMod);
                if (!hatOnRed || !bareBlue || !hatBack) throw new Exception("Outfits per model: the hat on red " + hatOnRed + ", blue without it " + bareBlue + ", red with it again " + hatBack + " (kept: red " + string.Join(",", (mods.OutfitOf("skin-red") ?? new List<string>()).ToArray()) + ", blue " + string.Join(",", (mods.OutfitOf("skin-blue") ?? new List<string>()).ToArray()) + "; on blue " + blueSaw + ")");
                mods.Load();
                redMod = mods.All.Find(mod => mod.File.Id == "skin-red");
                blueMod = mods.All.Find(mod => mod.File.Id == "skin-blue");
                if (shown().R != 255 || !redMod.On || !blueMod.On || mods.ModelNow() != "skin-red") throw new Exception("The model pack worn didn't last a reload, or one offered stopped being offered.");
                checks.Add("PASS model packs: taken in or turned on, one is offered, not worn; wearing one puts it on in the last one's place; turning off one not worn leaves her as she is, turning off the one worn with only hers left on brings her own art back, and one not offered can't be worn; a wearable put on with one model stays with it, another model wears none, and switching back brings it; the model worn lasts a reload");
                // Options > Models: hers and each model pack, the one on ticked; picking one puts it on, Capri takes it off.
                FillModels();
                List<string> listed = new List<string>();
                foreach (System.Windows.Forms.ToolStripItem one in modelsItem.DropDownItems) { System.Windows.Forms.ToolStripMenuItem item = one as System.Windows.Forms.ToolStripMenuItem; if (item != null && item.Enabled) listed.Add(item.Text + (item.Checked ? "*" : "")); }
                bool menuRight = listed.Count == 3 && listed[0] == "Capri" && listed.Contains("skin-red*") && listed.Contains("skin-blue");
                PutOnModel("skin-blue");
                bool blueOn = mods.ModelNow() == "skin-blue" && mods.All.Find(mod => mod.File.Id == "skin-red").On;
                PutOnModel(null);
                bool hersOn = mods.ModelNow() == Mods.OwnModel && shown() == original;
                PutOnModel("skin-red");
                redMod = mods.All.Find(mod => mod.File.Id == "skin-red");
                blueMod = mods.All.Find(mod => mod.File.Id == "skin-blue");
                if (!menuRight || !blueOn || !hersOn || mods.ModelNow() != "skin-red") throw new Exception("Options > Models: listed " + string.Join(", ", listed.ToArray()) + ", blue worn " + blueOn + ", Capri back " + hersOn + ", red again " + mods.ModelNow());
                checks.Add("PASS Options > Models lists Capri and each model pack offered with the one worn ticked; picking one wears it and the others stay offered, and Capri takes them off");
                // Its pictures gone and its own file kept, as on a PC where only the folder was lost: a reload unpacks it again.
                string redHome = Path.Combine(Path.GetDirectoryName(redMod.Path), "skin-red-skin");
                if (!Directory.Exists(redHome)) throw new Exception("The red skin's pictures weren't at " + redHome + ".");
                Directory.Delete(redHome, true);
                mods.Load();
                if (!Directory.Exists(redHome) || mods.All.Find(mod => mod.File.Id == "skin-red") == null || mods.Problems.Exists(one => one.StartsWith("skin-red", StringComparison.Ordinal)))
                    throw new Exception("A skin whose pictures were gone wasn't unpacked from its own file again: " + string.Join("; ", mods.Problems.ToArray()));
                redMod = mods.All.Find(mod => mod.File.Id == "skin-red");
                // A site's page saved in place of a skin is named as one, never "import it again".
                string page = Path.Combine(output, "skin-page" + Mods.SkinExtension);
                File.WriteAllText(page, "<!DOCTYPE html><html lang=\"en\"><head><title>skin-page.capri-skin</title></head></html>");
                string pageSaid = null;
                try { mods.Import(page, null); }
                catch (ModException error) { pageSaid = error.Message; }
                if (pageSaid == null || pageSaid.IndexOf("web page", StringComparison.Ordinal) < 0) throw new Exception("A saved web page in place of a skin wasn't named as one: " + (pageSaid ?? "it was taken"));
                checks.Add("PASS skins: one whose pictures were lost is unpacked from its own file again on a reload, and a web page saved in its place is named as a web page");
                // A mod the repo's index pulls: switched off with why on a read, refused when turned on, never offered.
                ModsOff.Pulled(new Dictionary<string, string> { { "better-toolbar-capri", ModsOff.Breaks } });
                string pulledMod = Path.Combine(output, "better-toolbar-capri" + Mods.Extension);
                File.WriteAllText(pulledMod, "{\"format\":1,\"id\":\"better-toolbar-capri\",\"name\":\"Better Toolbar\",\"hearing_log\":true}");
                Mod pulledIn = null;
                try { pulledIn = mods.Import(pulledMod, null); } catch (ModException) { }
                mods.Load();
                pulledIn = mods.All.Find(mod => mod.File.Id == "better-toolbar-capri");
                string heldOff = null;
                if (pulledIn != null) { try { mods.Set(pulledIn, true, null); } catch (ModException error) { heldOff = error.Message; } }
                if (pulledIn == null || pulledIn.On || heldOff == null || heldOff.IndexOf(ModsOff.Breaks, StringComparison.Ordinal) < 0 || !mods.Problems.Exists(one => one.Contains(ModsOff.Breaks)))
                    throw new Exception("A mod that stays off on this DesktopNeon wasn't held off: " + (pulledIn == null ? "not read" : "on " + pulledIn.On) + ", turning it on said " + (heldOff ?? "nothing"));
                List<ModListing> offered = new List<ModListing> { new ModListing { Folder = "better-toolbar-capri", FileName = "better-toolbar-capri.capri-code" }, new ModListing { Folder = "cat-ears", FileName = "cat-ears.capri-skin" } };
                offered.RemoveAll(listing => ModsOff.Why(Path.GetFileNameWithoutExtension(listing.FileName)) != null);
                if (offered.Count != 1 || offered[0].Folder != "cat-ears") throw new Exception("The directory still offered a mod that stays off.");
                mods.Remove(pulledIn);
                ModsOff.Pulled(new Dictionary<string, string>());
                // A model pack the index pulls is passed over when the worn one goes, even worn last: never switched on in
                // its place.
                Mod pulledModel = mods.Import(pack("skin-pulled", Color.Green, null), null);
                bool blueWasOn = mods.All.Exists(mod => mod.File.Id == "skin-blue" && mod.On);
                mods.Wear("skin-pulled");
                mods.Wear("skin-red");
                mods.Set(mods.HerPack, false, null);
                if (blueWasOn) mods.Set(mods.All.Find(mod => mod.File.Id == "skin-blue"), false, null);
                ModsOff.Pulled(new Dictionary<string, string> { { "skin-pulled", ModsOff.Breaks } });
                mods.Load();
                mods.Set(mods.All.Find(mod => mod.File.Id == "skin-red"), false, null);
                pulledModel = mods.All.Find(mod => mod.File.Id == "skin-pulled");
                if (pulledModel == null || pulledModel.On || mods.ModelNow() == "skin-pulled" || mods.ModelNow() == "skin-red")
                    throw new Exception("A pulled model pack took the worn one's place: on " + (pulledModel != null && pulledModel.On) + ", worn " + mods.ModelNow());
                mods.Remove(pulledModel);
                ModsOff.Pulled(new Dictionary<string, string>());
                mods.Set(mods.All.Find(mod => mod.File.Id == "skin-red"), true, null);
                mods.Wear("skin-red");
                mods.Set(mods.All.Find(mod => mod.File.Id == "skin-blue"), blueWasOn, null);
                mods.Set(mods.HerPack, true, null);
                redMod = mods.All.Find(mod => mod.File.Id == "skin-red");
                checks.Add("PASS a model pack the index pulls is passed over when the worn one goes, worn last or not");
                // An update sets aside the fix book's refusals by id, whatever the file's hash, and the ones built into her;
                // an adapted one stays, and she herself holds none of them off.
                Func<Dictionary<string, ModFixes.Fix>> bookWas = ModFixes.Loaded;
                string retired = Path.Combine(output, "retired-mods");
                try
                {
                    Dictionary<string, ModFixes.Fix> book = new Dictionary<string, ModFixes.Fix>(StringComparer.Ordinal)
                    {
                        { "zz-refused", new ModFixes.Fix { File = "zz-refused.capri-code", Sha256 = "00", Verdict = "rejected", Why = "it reaches past her settings." } },
                        { "zz-held", new ModFixes.Fix { File = "zz-held.capri-code", Sha256 = "00", Verdict = "held", Why = "held for now." } },
                        { "zz-adapted", new ModFixes.Fix { File = "zz-adapted.capri-code", Sha256 = "00", Verdict = "adapted" } }
                    };
                    ModFixes.Loaded = delegate { return book; };
                    if (Directory.Exists(retired)) Directory.Delete(retired, true);
                    string other = Path.Combine(retired, "other"), homed = Path.Combine(retired, "intros", "zz-held");
                    Directory.CreateDirectory(other);
                    Directory.CreateDirectory(homed);
                    File.WriteAllText(Path.Combine(other, "zz-refused.capri-code"), "x");
                    Directory.CreateDirectory(Path.Combine(other, "zz-refused-data"));
                    File.WriteAllText(Path.Combine(homed, "zz-held.neon-code"), "x");
                    File.WriteAllText(Path.Combine(other, "zz-adapted.capri-code"), "x");
                    File.WriteAllText(Path.Combine(other, "hearing-log.neon-mod"), "x");
                    File.WriteAllText(Path.Combine(other, "cat-ears.neon-skin"), "x");
                    int moved = RetiredMods.SetAside(retired);
                    string old = Path.Combine(retired, "_old");
                    bool right = moved == 3 && File.Exists(Path.Combine(old, "zz-refused.capri-code")) && Directory.Exists(Path.Combine(old, "zz-refused-data"))
                        && File.Exists(Path.Combine(old, "zz-held", "zz-held.neon-code")) && File.Exists(Path.Combine(old, "hearing-log.neon-mod"))
                        && File.Exists(Path.Combine(other, "zz-adapted.capri-code")) && File.Exists(Path.Combine(other, "cat-ears.neon-skin")) && !Directory.Exists(homed);
                    if (!right || RetiredMods.SetAside(retired) != 0 || ModsOff.Why("zz-refused") != null || ModsOff.Why("hearing-log") != null)
                        throw new Exception("An update didn't set aside the mods it should: moved " + moved + ", " + string.Join(", ", Directory.GetFileSystemEntries(retired, "*", SearchOption.AllDirectories)));
                }
                finally { ModFixes.Loaded = bookWas; }
                checks.Add("PASS mods kept off: one the repo's index pulls is switched off with why, refused when turned on and not offered; an update moves the ones built into her and the fix book's refusals to _old with their folders, an adapted one and any other stay, and she herself holds none off");
                mods.Set(redMod, false, null);
                string patched = Path.Combine(output, "skin-patch" + Mods.SkinExtension);
                if (File.Exists(patched)) File.Delete(patched);
                using (ZipArchive zip = ZipFile.Open(patched, ZipArchiveMode.Create))
                using (Stream own = Assembly2.GetManifestResourceStream("Neon.Sprite.idle.png"))
                using (Bitmap art = new Bitmap(own))
                using (Bitmap copy = new Bitmap(art.Width, art.Height, PixelFormat.Format32bppArgb))
                using (MemoryStream made = new MemoryStream())
                {
                    Put(zip, "skin.json", Encoding.UTF8.GetBytes("{\"format\":1,\"id\":\"skin-patch\",\"name\":\"skin-patch\"}"));
                    using (Graphics paper = Graphics.FromImage(copy))
                    {
                        paper.DrawImage(art, new Rectangle(0, 0, art.Width, art.Height));
                        paper.FillRectangle(Brushes.Lime, 100, 40, 24, 24);
                        // And takes some of her away, as a hair-down skin takes her spiky hair.
                        paper.CompositingMode = System.Drawing.Drawing2D.CompositingMode.SourceCopy;
                        using (Brush clear = new SolidBrush(Color.Transparent)) paper.FillRectangle(clear, 22, 72, 14, 14);
                    }
                    copy.Save(made, ImageFormat.Png);
                    Put(zip, "idle.png", made.ToArray());
                }
                // A whole skin put on over another is a model pack of its own: it replaces the one before, whole, its changes and
                // what it takes away included, rather than laying only what it changes over the model under it.
                Mod patch = mods.ImportWorn(patched);
                Color patchShown = idle.Strip.GetPixel(110, 50), outfit = idle.Strip.GetPixel(0, 0), taken = idle.Strip.GetPixel(29, 79);
                bool replaced = patch != null && mods.ModelNow() == patch.File.Id && mods.SkinStack.Count == 1;
                if (!replaced || patchShown.G != 255 || patchShown.R != 0 || outfit.B == 255 || taken.A != 0) throw new Exception("A whole skin put on over another didn't replace it whole: " + patchShown + " " + outfit + " " + taken + ", models on " + mods.SkinStack.Count);
                mods.Remove(patch);
                { Mod redOffered = mods.All.Find(mod => mod.File.Id == "skin-red"); if (redOffered != null && !redOffered.On) mods.Set(redOffered, true, null); mods.Wear("skin-red"); }
                redMod = mods.All.Find(mod => mod.File.Id == "skin-red");
                if (shown().R != 255 || mods.SkinStack.Count != 1) throw new Exception("Back to one model pack, red, didn't settle: worn " + mods.ModelNow() + ", red on " + (redMod != null && redMod.On) + ", stack " + string.Join(",", mods.SkinStack.ConvertAll(one => one.File.Id).ToArray()) + ", pixel " + shown());
                checks.Add("PASS model packs: a whole skin put on over another replaces it whole, its own changes and what it takes away from her art with it");
                Func<string, Color, string> accessory = delegate(string id, Color paint)
                {
                    string file = Path.Combine(output, id + Mods.SkinExtension);
                    if (File.Exists(file)) File.Delete(file);
                    using (ZipArchive zip = ZipFile.Open(file, ZipArchiveMode.Create))
                    {
                        Put(zip, "skin.json", Encoding.UTF8.GetBytes("{\"format\":1,\"id\":\"" + id + "\",\"name\":\"" + id + "\",\"accessory\":true}"));
                        using (Bitmap clear = new Bitmap(idle.Strip.Width, idle.Strip.Height, PixelFormat.Format32bppArgb))
                        using (MemoryStream made = new MemoryStream())
                        {
                            using (Graphics g = Graphics.FromImage(clear)) using (Brush brush = new SolidBrush(paint)) g.FillRectangle(brush, 0, 0, 8, 8);
                            clear.Save(made, ImageFormat.Png);
                            Put(zip, "idle.png", made.ToArray());
                        }
                    }
                    return file;
                };
                Func<int, Color> at = delegate(int spot) { return idle.Strip.GetPixel(spot, spot); };
                Mod ears = mods.Import(accessory("skin-ears", Color.Lime), null);
                redMod = mods.All.Find(mod => mod.File.Id == "skin-red");
                if (ears == null || !ears.On || !redMod.On || at(1).G != 255 || at(1).R != 0 || at(20).R != 255) throw new Exception("An accessory didn't draw over the outfit under it, or took the outfit off.");
                mods.Wear("skin-blue");
                if (at(1).B != 255 || at(20).B != 255) throw new Exception("Wearing another model over an accessory didn't take the first model's outfit off.");
                Mod earsAgain = mods.All.Find(mod => mod.File.Id == "skin-ears");
                mods.Set(earsAgain, false, null);
                mods.Set(earsAgain, true, null);
                if (at(1).G != 255 || at(20).B != 255) throw new Exception("Turning an accessory on again didn't put it back on top.");
                Mod hat = mods.Import(accessory("skin-hat", Color.Yellow), null);
                if (hat == null || at(1).R != 255 || at(1).G != 255 || at(1).B != 0) throw new Exception("The last accessory isn't on top.");
                mods.Set(hat, false, null);
                // Red off, then blue off: her own pack the one left on, her own art in her own outfit (none kept yet), then the
                // ears put on her.
                mods.Set(mods.All.Find(mod => mod.File.Id == "skin-red"), false, null);
                mods.Set(mods.All.Find(mod => mod.File.Id == "skin-blue"), false, null);
                if (mods.All.Find(mod => mod.File.Id == "skin-ears").On) throw new Exception("Her own art kept the blue model's wearables.");
                mods.Set(mods.All.Find(mod => mod.File.Id == "skin-ears"), true, null);
                if (at(1).G != 255 || at(1).R != 0 || at(20).A == 255 && at(20).B == 255 && at(20).R == 0) throw new Exception("An accessory didn't draw over her own art.");
                mods.Load();
                if (at(1).G != 255 || mods.All.Find(mod => mod.File.Id == "skin-hat").On) throw new Exception("Accessories didn't stay as they were after a reload.");
                foreach (Mod layer in mods.All.ToArray()) if (layer.File.Accessory) mods.Remove(layer);
                if (SkinAccessories.Length != 0 || at(1).G == 255 && at(1).R == 0 || Directory.Exists(Path.Combine(mods.Folder, Mods.SkinsCapri, "skin-ears-skin"))) throw new Exception("Removing accessories left them drawn.");
                { Mod redOffered = mods.All.Find(mod => mod.File.Id == "skin-red"); if (redOffered != null && !redOffered.On) mods.Set(redOffered, true, null); mods.Wear("skin-red"); }
                checks.Add("PASS wearables: one draws as it is over the model pack or her own art, the newest on top; another model wears its own outfit and her own art hers; the order lasts a reload, and removing one takes it away");
                using (Bitmap wrong = new Bitmap(10, 10))
                using (MemoryStream made = new MemoryStream())
                {
                    wrong.Save(made, ImageFormat.Png);
                    string[,] cases = { { "skin-size", "idle.png", "match hers" }, { "skin-unknown", "evil.png", "no pictures" }, { "skin-path", "..\\idle.png", "top of the zip" }, { "skin-deep", "x/idle.png", "top of the zip" } };
                    for (int i = 0; i < cases.GetLength(0); i++)
                    {
                        string bad = pack(cases[i, 0], Color.Empty, new Dictionary<string, byte[]> { { cases[i, 1], made.ToArray() } });
                        try { mods.Import(bad, null); throw new Exception("A bad skin was let in: " + cases[i, 0]); }
                        catch (ModException refused) { if (refused.Message.IndexOf(cases[i, 2], StringComparison.Ordinal) < 0) throw new Exception("A bad skin gave the wrong reason: " + refused.Message); }
                    }
                }
                // A pack with a file her version doesn't use: asked about with its name; no leaves it out, yes lays it in with
                // the file kept aside, unused. Caps and paths stay refusals whatever the answer.
                Func<ModFile, string[], bool> unknownWas = mods.UnknownAsk;
                try
                {
                    string[] askedAbout = null; bool answer = false;
                    mods.UnknownAsk = delegate(ModFile asked, string[] files) { askedAbout = files; return answer; };
                    string newer = pack("skin-newer", Color.Purple, new Dictionary<string, byte[]> { { "future.json", Encoding.UTF8.GetBytes("{}") }, { "later-strip.png", Encoding.UTF8.GetBytes("x") } });
                    if (mods.Import(newer, null) != null || askedAbout == null || Array.IndexOf(askedAbout, "future.json") < 0 || mods.All.Exists(mod => mod.File.Id == "skin-newer"))
                        throw new Exception("A pack with files she doesn't know wasn't asked about, or went in on a no: " + (askedAbout == null ? "not asked" : string.Join(", ", askedAbout)));
                    answer = true;
                    Mod took = mods.Import(newer, null);
                    string unused = Path.Combine(mods.SkinHome("skin-newer"), Mods.UnusedFolder);
                    if (took == null || !File.Exists(Path.Combine(unused, "future.json")) || !File.Exists(Path.Combine(unused, "later-strip.png")) || File.Exists(Path.Combine(mods.SkinHome("skin-newer"), "future.json")))
                        throw new Exception("A pack with files she doesn't know didn't go in on a yes with them kept aside.");
                    mods.Remove(took);
                    string deep = pack("skin-newer-deep", Color.Purple, new Dictionary<string, byte[]> { { "x/future.json", Encoding.UTF8.GetBytes("{}") } });
                    try { mods.Import(deep, null); throw new Exception("A path inside a pack went in on a yes."); }
                    catch (ModException refused) { if (refused.Message.IndexOf("top of the zip", StringComparison.Ordinal) < 0) throw new Exception("A pack's path gave the wrong reason: " + refused.Message); }
                    mods.UnknownAsk = null;
                    try { mods.Import(newer, null); throw new Exception("With nobody to ask, a pack with unknown files went in."); }
                    catch (ModException) { }
                }
                finally { mods.UnknownAsk = unknownWas; }
                checks.Add("PASS skins: a pack with files her version doesn't use is asked about by name; on yes it goes in with them kept aside unused, on no it stays out; paths inside it still refuse");
                string[] refusedOthers = { pack("nodetails", Color.Green, null), pack("skin-empty", Color.Empty, null), pack("skin-fake", Color.Empty, new Dictionary<string, byte[]> { { "idle.png", Encoding.UTF8.GetBytes("this is not a picture at all, sorry") } }) };
                foreach (string bad in refusedOthers)
                {
                    try { mods.Import(bad, null); throw new Exception("A bad skin was let in: " + bad); }
                    catch (ModException) { }
                }
                string junk = Path.Combine(output, "junk" + Mods.SkinExtension);
                File.WriteAllText(junk, "not a zip");
                try { mods.Import(junk, null); throw new Exception("A file that isn't a zip was let in."); }
                catch (ModException) { }
                if (Directory.GetDirectories(mods.Folder, "skin-import-*").Length != 0 || mods.All.FindAll(mod => mod.Skin && !(mod.File.Id == Mods.OwnModel && !mod.File.Accessory)).Count != 2) throw new Exception("A refused skin left something behind.");
                checks.Add("PASS skins: wrong sizes, unknown names, paths out of the folder, fake pictures and broken zips are refused and leave nothing behind");
                mods.Clear();
                if (shown() != original || Directory.Exists(Path.Combine(mods.Folder, Mods.SkinsCapri)) && Directory.GetDirectories(Path.Combine(mods.Folder, Mods.SkinsCapri), "skin-*").Length != 0) throw new Exception("Removing skins left them behind.");
                checks.Add("PASS skins: removing a skin deletes it and restores her art");
                mods.LayHerPack();
                string real = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(System.Windows.Forms.Application.ExecutablePath), "..", "..", "mods", "maid-suit" + Mods.OldKind(Mods.SkinExtension)));
                if (!File.Exists(real)) { checks.Add("LIMIT skins: the Maid Suit file isn't beside this build, so it wasn't imported"); return; }
                Mod maid = mods.ImportWorn(real);
                // The middle of her first cell, in her old 240-wide cells or her new 116-wide ones.
                if (maid == null || shown() == original && idle.Strip.GetPixel(idle.Strip.Width / idle.Count / 2, 240) == original) throw new Exception("The Maid Suit didn't import.");
                using (Bitmap sample = new Bitmap(Width, Height, PixelFormat.Format32bppPArgb))
                using (Graphics paper = Graphics.FromImage(sample))
                {
                    Draw(paper, idle, 0);
                    sample.Save(Path.Combine(output, "maid-in-app.png"), ImageFormat.Png);
                }
                mods.Remove(maid);
                checks.Add("PASS skins: the Maid Suit imports, every strip fits, and it draws in the real renderer");
            }
            finally
            {
                // Every pack it took in taken away; her own stays, the one left on.
                foreach (Mod left in mods.All.ToArray())
                    if (left.Skin && !(left.File.Id == Mods.OwnModel && !left.File.Accessory))
                        try { mods.Remove(left); }
                        catch (ModException) { }
                // Her own code mods it stopped, laid again and running, so no check after it finds them gone.
                ModsBack();
            }
        }
#endif

        private static void Put(ZipArchive zip, string name, byte[] bytes)
        {
            using (Stream into = zip.CreateEntry(name).Open()) into.Write(bytes, 0, bytes.Length);
        }

        // Her drawn body at one cell, in the real renderer, standing still.
        private Bitmap Stood(Clip shown, int cell, int talk = -1)
        {
            Bitmap drawn = new Bitmap(Width, Height, PixelFormat.Format32bppPArgb);
            using (Graphics paper = Graphics.FromImage(drawn)) Draw(paper, shown, cell, talk);
            return drawn;
        }

        // The last row solid pixels reach, and where they balance across, in her window.
        private static void Footing(Bitmap drawn, out int floor, out double middle)
        {
            int[] pixels = new int[drawn.Width * drawn.Height];
            Pixels(drawn, new Rectangle(0, 0, drawn.Width, drawn.Height), pixels, false);
            floor = -1;
            long across = 0, solid = 0;
            for (int i = 0; i < pixels.Length; i++)
            {
                if (((uint)pixels[i] >> 24) <= 128) continue;
                int x = i % drawn.Width;
                floor = Math.Max(floor, i / drawn.Width);
                across += x;
                solid++;
            }
            middle = solid == 0 ? -1 : (double)across / solid;
        }

        // How many of a cell's pixels differ from another's, and the box they sit in, ignoring what palettes round away.
        private static int Changed(Bitmap one, int cellOne, Bitmap two, int cellTwo, int wide, out Rectangle box)
        {
            int[] a = new int[wide * one.Height], b = new int[wide * one.Height];
            Pixels(one, new Rectangle(cellOne * wide, 0, wide, one.Height), a, false);
            Pixels(two, new Rectangle(cellTwo * wide, 0, wide, one.Height), b, false);
            int left = wide, top = one.Height, right = -1, bottom = -1, count = 0;
            for (int i = 0; i < a.Length; i++)
            {
                int far = 0;
                for (int shift = 0; shift < 32; shift += 8) far = Math.Max(far, Math.Abs((int)(((uint)a[i] >> shift) & 255) - (int)(((uint)b[i] >> shift) & 255)));
                if (far <= 40) continue;
                count++;
                left = Math.Min(left, i % wide); right = Math.Max(right, i % wide);
                top = Math.Min(top, i / wide); bottom = Math.Max(bottom, i / wide);
            }
            box = count == 0 ? Rectangle.Empty : Rectangle.FromLTRB(left, top, right + 1, bottom + 1);
            return count;
        }

        private static List<string> Chunks(string resource)
        {
            List<string> kinds = new List<string>();
            using (Stream image = Assembly2.GetManifestResourceStream(resource))
            using (BinaryReader reading = new BinaryReader(image))
            {
                reading.ReadBytes(8);
                while (image.Position < image.Length)
                {
                    byte[] head = reading.ReadBytes(8);
                    int length = head[0] << 24 | head[1] << 16 | head[2] << 8 | head[3];
                    kinds.Add(Encoding.ASCII.GetString(head, 4, 4));
                    image.Seek(length + 4, SeekOrigin.Current);
                }
            }
            return kinds;
        }

        private const string LegacySha = "ed63f8c677afa9c2be8b76e850547882b88fa76ea9206e3d20f758cce65ed2a0";

        // Legacy stand: off to start, her 0.8.5 strip byte for byte, a live swap each way through its row and her tool, saved, drawn
        // the way she stood in 0.8.5, colours on it, and a skin's own idle over it.
#if CHECKS
        private void CheckLegacyStand(List<string> checks, string output)
        {
            Mods mods = ModList;
            if (mods.HerPack == null) mods.LayHerPack();
            bool motionWas = preferences.Motion, leftWas = facingLeft, veiledWas = veiled, legacyWas = preferences.LegacyStand;
            double veilWas = veilUntil, leanWas = leanAngle, glitchWas = nextGlitch;
            Clip clipWas = clip;
            Ledge seatWas = seat;
            bool ridingWas = riding, draggingWas = dragging, walkingWas = walking, fallingWas = falling, busyWas = frontBusy;
            string speechWas = speech;
            try
            {
                seat = null;
                riding = dragging = walking = falling = frontBusy = false;
                speech = null;
                preferences.Motion = false;
                veiled = false;
                veilUntil = -1;
                leanAngle = 0;
                nextGlitch = double.MaxValue;
                facingLeft = false;
                if (preferences.LegacyStand) ToggleLegacyStand();
                Play(idle);

                Preferences older;
                using (MemoryStream saved = new MemoryStream(Encoding.UTF8.GetBytes("{}"))) older = (Preferences)new System.Runtime.Serialization.Json.DataContractJsonSerializer(typeof(Preferences)).ReadObject(saved);
                if (new Preferences().LegacyStand || older.LegacyStand || LegacyStand || mainframe.LegacyStandShown || LegacyArt) throw new Exception("Legacy stand didn't start off.");
                if (idle.Old || dance.Old || idle.Count != 60 || idle.Fps != 24 || idle.ShiftX != IdleShiftX || !idle.HasFlipped) throw new Exception("With Legacy stand off she wasn't on her new stand.");
                using (Stream strip = Assembly2.GetManifestResourceStream("Neon.Sprite.idle_legacy.png"))
                using (System.Security.Cryptography.SHA256 sha = System.Security.Cryptography.SHA256.Create())
                    if (strip == null || BitConverter.ToString(sha.ComputeHash(strip)).Replace("-", "").ToLowerInvariant() != LegacySha) throw new Exception("Legacy stand's strip isn't 0.8.5's, byte for byte.");
                if (mainframe.LegacyStandTip != "Incase it broke your mod, soz!" || mainframe.LegacyStandTip != Mods.LegacyTip) throw new Exception("Legacy stand's tip isn't his line: " + mainframe.LegacyStandTip);
                checks.Add("PASS legacy stand: off by default in new and older settings, 0.8.5's strip byte for byte in the build, and its tip is exactly his line");

                using (Bitmap plain = Stood(idle, 29)) plain.Save(Path.Combine(output, "new-right.png"), ImageFormat.Png);
                int newFloor;
                double newMiddle;
                using (Bitmap plain = Stood(idle, 0)) Footing(plain, out newFloor, out newMiddle);
                System.Diagnostics.Stopwatch swap = System.Diagnostics.Stopwatch.StartNew();
                mainframe.FlipLegacyStand();
                swap.Stop();
                long swapOn = swap.ElapsedMilliseconds;
                if (!LegacyStand || !LegacyArt || !mainframe.LegacyStandShown || !LoadPreferences().LegacyStand) throw new Exception("Legacy stand's row didn't turn it on and save it.");
                // A restart with it on: her clips come up in her own art, then startup puts it back.
                LegacyArt = false;
                Clip.ReloadAll();
                if (idle.Old || idle.Count != 60) throw new Exception("Her clips didn't go back to her own art for the restart.");
                ArtAtStart();
                if (!LegacyArt) throw new Exception("A restart with Legacy stand on lost it.");
                if (!idle.Old || !dance.Old || idle.Count != 16 || idle.Fps != 8 || dance.Count != 16 || dance.Fps != 8 || idle.ShiftX != 0 || idle.ShiftY != 0 || idle.Strip.Width != Mods.OldIdleWide || idle.Strip.Height != Mods.OldIdleHigh)
                    throw new Exception("Legacy stand didn't swap her live to 16 cells at 8 fps: " + idle.Count + " at " + idle.Fps + ".");
                if (drawnClip != null && !IsHandleCreated) throw new Exception("Legacy stand left an old frame up.");
                Color hairOld = idle.Strip.GetPixel(95, 90);
                if (hairOld.A != 255 || hairOld.R != 251 || hairOld.G != 0 || hairOld.B != 72) throw new Exception("Legacy stand wasn't 0.8.5's strip: " + hairOld);
                if (idle.HasFlipped || idle.Flipped != null || idle.FlippedNow != null) throw new Exception("Legacy stand wore her new facing-left art.");
                int oldFloor;
                double oldMiddle;
                Rectangle area;
                using (Bitmap cell = Stood(idle, 5))
                {
                    Footing(cell, out oldFloor, out oldMiddle);
                    area = SpriteBounds(cell, 1);
                    cell.Save(Path.Combine(output, "legacy-right.png"), ImageFormat.Png);
                }
                if (Math.Abs(oldFloor - newFloor) > 2 || Math.Abs(oldMiddle - newMiddle) > 6) throw new Exception("Legacy stand's feet or body moved off her new stand's: " + oldFloor + ", " + oldMiddle + " against " + newFloor + ", " + newMiddle);
                facingLeft = true;
                if (Art(idle) != idle.Strip) throw new Exception("Facing left, Legacy stand didn't draw its own art.");
                using (Bitmap cell = Stood(idle, 5))
                {
                    Rectangle mirrored = SpriteBounds(cell, 1);
                    if (Math.Abs(Width - mirrored.Right - area.Left) > 2) throw new Exception("Facing left, Legacy stand didn't mirror: " + mirrored + " against " + area);
                    cell.Save(Path.Combine(output, "legacy-left.png"), ImageFormat.Png);
                }
                facingLeft = false;
                Play(idle);
                if (Blinks(false) != blink || Blinks(true) != blinkGlitch) throw new Exception("Legacy stand lost her old blink.");
                preferences.Motion = true;
                clipStart = clock.Elapsed.TotalSeconds - (BlinkFrom + 0.5) / idle.Fps;
                blinkWith = blink;
                idleCycle = 0;
                if (Advance(clock.Elapsed.TotalSeconds) != BlinkFrom) throw new Exception("Legacy stand's loop didn't run at 8 fps.");
                preferences.Motion = false;
                using (Bitmap shut = Stood(blink, 1)) shut.Save(Path.Combine(output, "legacy-blink.png"), ImageFormat.Png);
                using (Bitmap quiet = Stood(idle, 5))
                using (Bitmap saying = Stood(idle, 5, 3))
                {
                    Rectangle jaw;
                    if (Changed(quiet, 0, saying, 0, quiet.Width, out jaw) < 20) throw new Exception("Legacy stand lost her old mouth.");
                    int jawRow = PaddingSize + (int)(preferences.Size * (0.5f + (130 - 192) * 1.11f / 384));
                    if (Math.Abs(jaw.Top - jawRow) > 14) throw new Exception("Legacy stand's mouth moved: " + jaw + " against row " + jawRow);
                    saying.Save(Path.Combine(output, "legacy-talk.png"), ImageFormat.Png);
                }
                frontBusy = true;
                if (Resting(clock.Elapsed.TotalSeconds) || FrameInterval(clock.Elapsed.TotalSeconds) != 115) throw new Exception("Legacy stand lost her old pace over a game.");
                frontBusy = false;
                swap.Restart();
                mainframe.FlipLegacyStand();
                swap.Stop();
                if (LegacyStand || LegacyArt || mainframe.LegacyStandShown || LoadPreferences().LegacyStand) throw new Exception("Legacy stand's row didn't turn it off and save it.");
                if (idle.Old || dance.Old || idle.Count != 60 || idle.Fps != 24 || dance.Count != 60 || idle.ShiftX != IdleShiftX || !idle.HasFlipped) throw new Exception("Legacy stand off didn't bring her new stand back: " + idle.Count + " at " + idle.Fps + ".");
                Play(idle);
                if (Blinks(false) != idleBlink || Blinks(true) != idleBlinkGlitch) throw new Exception("Legacy stand off didn't bring her new blink back.");
                checks.Add("PASS legacy stand: its row swaps her live to 16 cells at 8 fps in 0.8.5's place, mirrored facing left, with the old blink, mouth and pace, and back to 60 at 24 fps, saving each way and coming back after a restart, in " + swapOn + " ms on and " + swap.ElapsedMilliseconds + " ms off");

                string turned = Hands.Do("neon_settings", new ToolArguments { Action = "on", Name = "legacy_stand" });
                if (turned != "Turned Legacy stand on." || !LegacyStand || !mainframe.LegacyStandShown || idle.Count != 16) throw new Exception("Her settings tool didn't turn Legacy stand on: " + turned);
                string again = Hands.Do("neon_settings", new ToolArguments { Action = "on", Name = "legacy_stand" });
                string listed = Hands.Do("neon_settings", new ToolArguments { Action = "list", Name = "legacy_stand" });
                turned = Hands.Do("neon_settings", new ToolArguments { Action = "off", Name = "legacy_stand" });
                if (turned != "Turned Legacy stand off." || LegacyStand || mainframe.LegacyStandShown || idle.Count != 60 || again != "Legacy stand was already on." || listed.IndexOf("Legacy stand on", StringComparison.Ordinal) < 0)
                    throw new Exception("Her settings tool didn't read or turn Legacy stand off: " + turned + " / " + again + " / " + listed);
                if (!SelfKnow.Matching("how do I get your old stand back?").StartsWith("Legacy stand:", StringComparison.Ordinal)) throw new Exception("Her help didn't find Legacy stand from plain words.");
                checks.Add("PASS legacy stand: her settings tool turns it on and off, reads it back and keeps Mainframe's row in step, and her help finds it from plain words");

                bool settingsWas = mainframe.SettingsShown;
                string reach = "";
                Action fits = delegate
                {
                    mainframe.ShowSettings(true);
                    reach += mainframe.PageReach + "; ";
                    if (!mainframe.LegacyStandInPage) throw new Exception("Legacy stand's row is off the page: " + reach);
                    string[] parts = mainframe.PageReach.Split('|');
                    if (Math.Max(int.Parse(parts[0].Trim()), int.Parse(parts[1].Trim())) > int.Parse(parts[2].Trim())) throw new Exception("The Settings page runs past its height: " + reach);
                };
                fits();
                mainframe.ShowSettings(settingsWas);
                checks.Add("PASS legacy stand: its row shows in Settings and everything below it still fits the page (" + reach.TrimEnd(' ', ';') + ")");

                mainframe.FlipLegacyStand();
                Color accent = idle.Strip.GetPixel(120, 200);
                ArtColors.Set(new[] { "#0000FF", null, null, null, null });
                Clip.ReloadAll();
                Color tinted = idle.Strip.GetPixel(95, 90), sameAccent = idle.Strip.GetPixel(120, 200);
                if (!idle.Old || idle.Count != 16 || tinted.B < 200 || tinted.R > 30 || Math.Abs(sameAccent.G - accent.G) > 4) throw new Exception("A colour mod didn't reach Legacy stand: " + tinted);
                mainframe.FlipLegacyStand();
                if (idle.Strip.GetPixel(36, 74).B < 200) throw new Exception("A colour mod dropped off when Legacy stand went off.");
                mainframe.FlipLegacyStand();
                if (idle.Strip.GetPixel(95, 90).B < 200) throw new Exception("A colour mod dropped off when Legacy stand came on.");
                ArtColors.Set(new string[ArtColors.Slots]);
                Clip.ReloadAll();
                Color plainHair = idle.Strip.GetPixel(95, 90);
                if (plainHair.R != 251 || plainHair.B != 72) throw new Exception("Taking colours off left Legacy stand coloured: " + plainHair);

                Func<string, int, Color, Mod> wear = delegate(string id, int wide, Color paint)
                {
                    string file = Path.Combine(output, id + Mods.SkinExtension);
                    File.Delete(file);
                    using (ZipArchive zip = ZipFile.Open(file, ZipArchiveMode.Create))
                    using (Bitmap art = new Bitmap(wide, Mods.OldIdleHigh, PixelFormat.Format32bppArgb))
                    using (MemoryStream made = new MemoryStream())
                    {
                        Put(zip, "skin.json", Encoding.UTF8.GetBytes("{\"format\":1,\"id\":\"" + id + "\",\"name\":\"" + id + "\"}"));
                        using (Graphics paper = Graphics.FromImage(art)) paper.Clear(paint);
                        art.Save(made, ImageFormat.Png);
                        Put(zip, "idle.png", made.ToArray());
                    }
                    return mods.ImportWorn(file);
                };
                Mod worn = wear("legacy-old", Mods.OldIdleWide, Color.FromArgb(255, 10, 200, 90));
                try
                {
                    Color skinned = idle.Strip.GetPixel(10, 10);
                    if (worn == null || !idle.Old || skinned.G != 200 || skinned.R != 10) throw new Exception("Legacy stand went over a skin's own old idle: " + skinned);
                    mods.Remove(worn);
                    worn = null;
                    if (!idle.Old || idle.Strip.GetPixel(10, 10).A != 0) throw new Exception("Taking a skin off lost Legacy stand.");
                    worn = wear("legacy-new", Companion.ArtSize("Neon.Sprite.idle.png").Width, Color.FromArgb(255, 20, 40, 220));
                    skinned = idle.Strip.GetPixel(10, 10);
                    if (worn == null || idle.Old || idle.Count != 60 || idle.Fps != 24 || skinned.B != 220 || !LegacyStand) throw new Exception("Legacy stand went over a skin's own new idle: " + idle.Count + ", " + skinned);
                    mods.Remove(worn);
                    worn = null;
                    if (!idle.Old || idle.Count != 16) throw new Exception("Taking a new skin off lost Legacy stand.");

                    // A skin that carries both stands: its idle_legacy.png for Legacy stand, its idle.png for the new one.
                    string both = Path.Combine(output, "legacy-both" + Mods.SkinExtension);
                    File.Delete(both);
                    using (ZipArchive zip = ZipFile.Open(both, ZipArchiveMode.Create))
                    {
                        Put(zip, "skin.json", Encoding.UTF8.GetBytes("{\"format\":1,\"id\":\"legacy-both\",\"name\":\"legacy-both\"}"));
                        foreach (string strip in new[] { "idle.png", "idle_legacy.png" })
                            using (Bitmap art = new Bitmap(strip == "idle.png" ? Companion.ArtSize("Neon.Sprite.idle.png").Width : Mods.OldIdleWide, Mods.OldIdleHigh, PixelFormat.Format32bppArgb))
                            using (MemoryStream made = new MemoryStream())
                            {
                                using (Graphics paper = Graphics.FromImage(art)) paper.Clear(strip == "idle.png" ? Color.FromArgb(255, 20, 40, 220) : Color.FromArgb(255, 10, 200, 90));
                                art.Save(made, ImageFormat.Png);
                                Put(zip, strip, made.ToArray());
                            }
                    }
                    worn = mods.ImportWorn(both);
                    Color legacyPaint = idle.Strip.GetPixel(10, 10);
                    if (worn == null || !LegacyStand || !idle.Old || idle.Count != 16 || idle.Fps != 8 || legacyPaint.G != 200 || legacyPaint.R != 10) throw new Exception("With Legacy stand on, a skin with both stands didn't wear its old one: " + idle.Count + ", " + legacyPaint);
                    mainframe.FlipLegacyStand();
                    Color newPaint = idle.Strip.GetPixel(10, 10);
                    if (LegacyStand || idle.Old || idle.Count != 60 || idle.Fps != 24 || newPaint.B != 220) throw new Exception("With Legacy stand off, a skin with both stands didn't wear its new one: " + idle.Count + ", " + newPaint);
                    mainframe.FlipLegacyStand();
                    legacyPaint = idle.Strip.GetPixel(10, 10);
                    if (!LegacyStand || !idle.Old || idle.Count != 16 || legacyPaint.G != 200) throw new Exception("Turning Legacy stand back on didn't bring a skin's old stand back: " + legacyPaint);
                    mods.Remove(worn);
                    worn = null;
                    if (!idle.Old || idle.Count != 16 || idle.Strip.GetPixel(10, 10).A != 0) throw new Exception("Taking a skin with both stands off lost her own Legacy stand.");
                    checks.Add("PASS legacy stand: a skin with idle_legacy.png wears it while Legacy stand is on and its own new idle while it's off, live both ways, and taking it off gives her own legacy strip back");
                }
                finally { if (worn != null) mods.Remove(worn); }
                string folder = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(System.Windows.Forms.Application.ExecutablePath), "..", "..", "mods"));
                string cyan = Path.Combine(folder, "colors-cyber-cyan" + Mods.Extension), maidFile = Path.Combine(folder, "maid-suit" + Mods.SkinExtension);
                if (File.Exists(cyan))
                {
                    Mod colours = mods.Import(cyan, null);
                    using (Bitmap coloured = Stood(idle, 5)) coloured.Save(Path.Combine(output, "legacy-colour.png"), ImageFormat.Png);
                    mods.Remove(colours);
                }
                else checks.Add("LIMIT legacy stand: the colour preset isn't beside this build, so its preview wasn't drawn");
                if (File.Exists(maidFile))
                {
                    Mod maid = mods.ImportWorn(maidFile);
                    try
                    {
                        if (maid == null || !idle.Old || idle.Strip.GetPixel(95, 90).ToArgb() == plainHair.ToArgb() && idle.Strip.GetPixel(120, 240).ToArgb() == accent.ToArgb()) throw new Exception("The Maid Suit didn't win over Legacy stand.");
                        using (Bitmap dressed = Stood(idle, 0)) dressed.Save(Path.Combine(output, "legacy-maid.png"), ImageFormat.Png);
                    }
                    finally { if (maid != null) mods.Remove(maid); }
                }
                else checks.Add("LIMIT legacy stand: the Maid Suit file isn't beside this build, so a real skin wasn't tried over it");
                mainframe.FlipLegacyStand();
                if (LegacyStand || idle.Old || idle.Count != 60) throw new Exception("Legacy stand stayed on after its row went off.");
                checks.Add("PASS legacy stand: colour mods work on it, either way round, and a skin's own idle wins over it, old cells or new");
            }
            finally
            {
                foreach (Mod left in mods.All.ToArray())
                    if ((left.Skin || left.File.Colors != null) && !string.Equals(left.File.Id, Mods.OwnModel, StringComparison.OrdinalIgnoreCase)) mods.Remove(left);
                ArtColors.Set(new string[ArtColors.Slots]);
                if (preferences.LegacyStand != legacyWas) ToggleLegacyStand();
                preferences.Motion = motionWas;
                facingLeft = leftWas;
                veiled = veiledWas;
                veilUntil = veilWas;
                leanAngle = leanWas;
                nextGlitch = glitchWas;
                seat = seatWas;
                riding = ridingWas;
                dragging = draggingWas;
                walking = walkingWas;
                falling = fallingWas;
                frontBusy = busyWas;
                speech = speechWas;
                Play(clipWas);
            }
        }
#endif

        // Her artist's standing set: its timing, its floor and body line against every clip she moves to and from, facing either
        // way, its blink and mouth, what's left in its files, and skins from before it.
#if CHECKS
        private void CheckStanding(List<string> checks, string output)
        {
            Mods mods = ModList;
            if (mods.HerPack == null) mods.LayHerPack();
            bool motionWas = preferences.Motion, leftWas = facingLeft, veiledWas = veiled;
            double veilWas = veilUntil, leanWas = leanAngle, glitchWas = nextGlitch;
            int saverWas = preferences.PowerSaver;
            Clip clipWas = clip;
            Ledge seatWas = seat;
            bool ridingWas = riding, draggingWas = dragging, walkingWas = walking, fallingWas = falling, busyWas = frontBusy;
            string speechWas = speech;
            try
            {
                seat = null;
                riding = dragging = walking = falling = frontBusy = false;
                speech = null;
                preferences.Motion = false;
                veiled = false;
                veilUntil = -1;
                leanAngle = 0;
                nextGlitch = double.MaxValue;
                int cellWide = idle.Strip.Width / idle.Count;
                if (idle.Old || idle.Count != 60 || idle.Fps != 24 || dance.Count != 60 || dance.Fps != 24 || cellWide != 116 || idle.Strip.Height != 384 || idle.Strip.Width % idle.Count != 0) throw new Exception("Her standing loop isn't 60 cells of 116 x 384 at 24 fps: " + idle.Count + " at " + idle.Fps + ", strip " + idle.Strip.Size);
                foreach (Clip stood in new[] { idle, idleBlink, idleBlinkGlitch })
                    if (stood.FlippedNow == null || stood.FlippedNow.Size != stood.Strip.Size || stood.Strip.Width / stood.Count != cellWide) throw new Exception("A standing clip has no flipped art on the same cells.");
                if (idleMouth.Strip.Width / idleMouth.Count != cellWide || idleMouth.HasFlipped) throw new Exception("Her standing mouth isn't on her standing cells.");
                checks.Add("PASS standing art: 60 frames of 116 x 384 at the pack's 24 fps, facing both ways, with a blink and mouth on the same cells");

                List<string> dirty = new List<string>();
                int listed = 0;
                foreach (string name in Assembly2.GetManifestResourceNames())
                {
                    if (!name.StartsWith("Neon.Sprite.", StringComparison.Ordinal)) continue;
                    listed++;
                    foreach (string kind in Chunks(name))
                        if (kind != "IHDR" && kind != "PLTE" && kind != "tRNS" && kind != "IDAT" && kind != "IEND") dirty.Add(name + " " + kind);
                }
                if (listed < 50 || dirty.Count != 0) throw new Exception("Her sprites carry more than their pictures: " + string.Join(", ", dirty.ToArray()));
                checks.Add("PASS standing art: all " + listed + " sprite files hold only IHDR, PLTE, tRNS, IDAT and IEND chunks");

                // Each clip she moves to or from has its feet and body where her standing loop has them, facing either way.
                Clip[] neighbours = { grin, grin, glitch, walk, walk, arrive, leave, wake };
                int[] neighbourCells = { 0, 15, 9, 0, 6, 13, 0, 12 };
                string[] neighbourNames = { "grin start", "grin end", "glitch end", "walk start", "walk step", "arrive end", "leave start", "wake end" };
                int worstFloor = 0;
                double worstMiddle = 0;
                for (int facing = 0; facing < 2; facing++)
                {
                    facingLeft = facing == 1;
                    int floor = -1;
                    double middle = -1;
                    foreach (int loopCell in new[] { 0, 7, 15, 29, 37, 45, 59 })
                    {
                        int here;
                        double across;
                        using (Bitmap stood = Stood(idle, loopCell)) Footing(stood, out here, out across);
                        if (floor < 0) { floor = here; middle = across; }
                        if (Math.Abs(here - floor) > 1) throw new Exception("Her toes left the floor line in the loop: frame " + loopCell + " ends on row " + here + ", frame 0 on " + floor + ".");
                        if (Math.Abs(across - middle) > 1.5) throw new Exception("Her body drifted across the loop: frame " + loopCell + " at " + across + ", frame 0 at " + middle + ".");
                    }
                    for (int i = 0; i < neighbours.Length; i++)
                    {
                        int there;
                        double across;
                        using (Bitmap other = Stood(neighbours[i], neighbourCells[i])) Footing(other, out there, out across);
                        worstFloor = Math.Max(worstFloor, Math.Abs(there - floor));
                        worstMiddle = Math.Max(worstMiddle, Math.Abs(across - middle));
                        if (Math.Abs(there - floor) > 2) throw new Exception("Her feet jump to " + neighbourNames[i] + ": row " + there + " against " + floor + ".");
                        if (Math.Abs(across - middle) > 3) throw new Exception("Her body jumps to " + neighbourNames[i] + ": " + across + " against " + middle + ".");
                    }
                }
                facingLeft = false;
                checks.Add("PASS standing art: at size " + preferences.Size + " her toes stay on one row through the loop, and grin, glitch, walk, arrive, leave and wake land within " + worstFloor + " px of it and " + worstMiddle.ToString("F1") + " px of her body line, facing either way");

                double began = clock.Elapsed.TotalSeconds;
                preferences.Motion = true;
                Play(idle);
                clipStart = began - 1.01;
                if (Advance(began) != 24) throw new Exception("A second in, she wasn't on frame 24.");
                clipStart = began - 2.51;
                if (Advance(began) != 0) throw new Exception("The loop didn't come round in 2.5 s.");
                preferences.Motion = false;
                checks.Add("PASS standing art: frame 24 at one second and round again at 2.5 s, as stamped");

                foreach (bool left in new[] { false, true })
                {
                    Bitmap loop = left ? idle.FlippedNow : idle.Strip, blinking = left ? idleBlink.FlippedNow : idleBlink.Strip;
                    Rectangle eyes;
                    if (Changed(loop, IdleBlinkFrom, blinking, 0, cellWide, out eyes) > 0 || Changed(loop, IdleBlinkFrom + 7, blinking, 7, cellWide, out eyes) > 0) throw new Exception("Her blink doesn't open on her loop's own frames.");
                    for (int i = 1; i < 7; i++)
                    {
                        int changed = Changed(loop, IdleBlinkFrom + i, blinking, i, cellWide, out eyes);
                        if (changed < 40 || !Rectangle.FromLTRB(50, 100, 82, 128).Contains(eyes)) throw new Exception("Her blink changes more than her eyes: " + changed + " px in " + eyes);
                    }
                }
                Play(idle);
                if (Blinks(false) != idleBlink || Blinks(true) != idleBlinkGlitch) throw new Exception("She didn't pick her standing blink.");
                checks.Add("PASS standing art: the blink is her loop's own frames 25 to 32 with only her eyes shut, facing either way");

                foreach (bool left in new[] { false, true })
                {
                    facingLeft = left;
                    using (Bitmap quiet = Stood(idle, 29))
                        for (int shape = 0; shape < 5; shape++)
                            using (Bitmap saying = Stood(idle, 29, shape))
                            {
                                Rectangle jaw;
                                int changed = Changed(quiet, 0, saying, 0, quiet.Width, out jaw);
                                float across = Width / 2f + (left ? -1 : 1) * preferences.Size * (IdleShiftX + (66 - cellWide / 2f) * 1.11f / 384), down = PaddingSize + preferences.Size * (0.5f + (122 - 192) * 1.11f / 384);
                                if (changed < 3 || Math.Abs(jaw.Left + jaw.Width / 2f - across) > 8 || Math.Abs(jaw.Top + jaw.Height / 2f - down) > 8 || jaw.Width > 24 || jaw.Height > 24) throw new Exception("Mouth " + shape + " isn't on her jaw: " + changed + " px in " + jaw + ", jaw at " + across + ", " + down);
                            }
                }
                facingLeft = false;
                checks.Add("PASS standing art: all five mouths land on her jaw and change nothing else, facing either way");

                nodGain = 1;
                dancePos = 0;
                using (Bitmap nodding = new Bitmap(Width, Height, PixelFormat.Format32bppPArgb))
                using (Bitmap still = Stood(idle, 3))
                {
                    using (Graphics paper = Graphics.FromImage(nodding)) Draw(paper, dance, 3);
                    int stillFloor, nodFloor;
                    double stillMiddle, nodMiddle;
                    Footing(still, out stillFloor, out stillMiddle);
                    Footing(nodding, out nodFloor, out nodMiddle);
                    Rectangle moved;
                    int changed = Changed(still, 0, nodding, 0, still.Width, out moved);
                    if (changed < 200 || nodFloor != stillFloor) throw new Exception("Her beat nod went wrong on her new stand: " + changed + " px moved, floor " + nodFloor + " against " + stillFloor + ".");
                }
                nodGain = 0;
                checks.Add("PASS standing art: her beat nod moves her head on the new stand and leaves her feet where they are");

                preferences.Motion = true;
                preferences.PowerSaver = 2;
                // Earlier sections run on real time, so notes still in the air, a dizzy spell, a sulk or a chat still open (her TYPE box
                // up, talk Online on a slow runner) can outlast them. She starts from standing still, with nothing to say.
                notes.Clear();
                dizzyFrom = dizzyUntil = -1;
                sulkSince = -1;
                CloseTalk();
                Play(idle);
                double restAt = clock.Elapsed.TotalSeconds;
                if (FrameInterval(restAt) != 61 || !Resting(restAt))
                    throw new Exception("Standing still, she didn't rest at Power saver's pace: " + FrameInterval(restAt) + " ms, saving " + Saving + ", docked " + docked + ", exploring " + exploring
                        + ", dizzy " + Dizzy(restAt) + ", speech " + (speech != null) + ", talk " + talkState + ", box " + box.Visible + ", typer " + typer.Visible + ", notes " + notes.Count
                        + ", idle " + (clip == idle) + " at " + clip.Fps + " fps, seat " + (seat != null) + ", moving " + (riding || dragging || walking || falling) + ", sulking " + Sulking + ", outro " + (outro != null) + ".");
                clipStart = restAt - 1.01;
                int heldA = Advance(restAt), heldB = Advance(restAt + 1.0 / 30);
                if (heldA != heldB) throw new Exception("Resting, her loop didn't hold its frames.");
                speech = "hi";
                bool talkingWoke = Resting(restAt);
                speech = null;
                preferences.PowerSaver = 0;
                if (talkingWoke || FrameInterval(restAt) != 33) throw new Exception("Talking or Power saver off didn't give her usual pace back.");
                preferences.PowerSaver = saverWas;
                preferences.Motion = false;
                checks.Add("PASS standing art: Power saver holds her stand at 15 fps while she only stands, and talking or turning it off lifts that");

                // Skins from before her standing set: 16 cells of 240 x 384, each cell its own colour here, so a wrong split shows.
                Color[] marks = new Color[16];
                for (int i = 0; i < 16; i++) marks[i] = Color.FromArgb(255, 40 + i * 13, 240 - i * 13, 90 + i * 7);
                string oldSkin = Path.Combine(output, "old-idle" + Mods.SkinExtension);
                File.Delete(oldSkin);
                using (ZipArchive zip = ZipFile.Open(oldSkin, ZipArchiveMode.Create))
                using (Bitmap oldStrip = new Bitmap(Mods.OldIdleWide, Mods.OldIdleHigh, PixelFormat.Format32bppArgb))
                using (MemoryStream made = new MemoryStream())
                {
                    Put(zip, "skin.json", Encoding.UTF8.GetBytes("{\"format\":1,\"id\":\"old-idle\",\"name\":\"old-idle\"}"));
                    using (Graphics paper = Graphics.FromImage(oldStrip))
                        for (int i = 0; i < 16; i++)
                            using (Brush brush = new SolidBrush(marks[i])) paper.FillRectangle(brush, i * 240 + 31, 17, 181, 347);
                    oldStrip.Save(made, ImageFormat.Png);
                    Put(zip, "idle.png", made.ToArray());
                }
                Mod worn = mods.ImportWorn(oldSkin);
                try
                {
                    if (worn == null || !idle.Old || !dance.Old || idle.Count != 16 || idle.Fps != 8 || dance.Fps != 8 || idle.ShiftX != 0 || idle.ShiftY != 0 || idle.Strip.Width != Mods.OldIdleWide) throw new Exception("An old skin's idle didn't go back to her old cells: " + idle.Count + " at " + idle.Fps + ".");
                    if (idle.HasFlipped || idle.Flipped != null || idle.FlippedNow != null) throw new Exception("An old skin wore the new facing-left art.");
                    int oldFloor;
                    double oldMiddle;
                    using (Bitmap cell = Stood(idle, 5))
                    {
                        Color middle = cell.GetPixel(Width / 2, Height / 2);
                        Footing(cell, out oldFloor, out oldMiddle);
                        if (Math.Abs(middle.R - marks[5].R) > 3 || Math.Abs(middle.G - marks[5].G) > 3) throw new Exception("An old skin's strip didn't split into 16 cells: " + middle + " against " + marks[5]);
                    }
                    Rectangle area;
                    using (Bitmap cell = Stood(idle, 5)) area = SpriteBounds(cell, 1);
                    int expectLeft = PaddingSize + (int)(preferences.Size * (0.5f + (31 - 120) * 1.11f / 384));
                    if (Math.Abs(area.Left - expectLeft) > 2) throw new Exception("An old skin moved in her window: left " + area.Left + " against " + expectLeft + ".");
                    facingLeft = true;
                    if (Art(idle) != idle.Strip) throw new Exception("Facing left, an old skin didn't draw its own art.");
                    using (Bitmap cell = Stood(idle, 5))
                    {
                        Rectangle mirrored = SpriteBounds(cell, 1);
                        if (Math.Abs(Width - mirrored.Right - area.Left) > 2) throw new Exception("Facing left, an old skin didn't mirror: " + mirrored + " against " + area);
                    }
                    facingLeft = false;
                    Play(idle);
                    if (Blinks(false) != blink || Blinks(true) != blinkGlitch) throw new Exception("An old skin lost her old blink.");
                    preferences.Motion = true;
                    clipStart = clock.Elapsed.TotalSeconds - (BlinkFrom + 0.5) / idle.Fps;
                    blinkWith = blink;
                    idleCycle = 0;
                    if (Advance(clock.Elapsed.TotalSeconds) != BlinkFrom) throw new Exception("An old skin's loop didn't run at 8 fps.");
                    preferences.Motion = false;
                    using (Bitmap quiet = Stood(idle, 5))
                    using (Bitmap saying = Stood(idle, 5, 3))
                    {
                        Rectangle jaw;
                        if (Changed(quiet, 0, saying, 0, quiet.Width, out jaw) < 20) throw new Exception("An old skin lost her old mouth.");
                        int jawRow = PaddingSize + (int)(preferences.Size * (0.5f + (130 - 192) * 1.11f / 384));
                        if (Math.Abs(jaw.Top - jawRow) > 14) throw new Exception("An old skin's mouth moved: " + jaw + " against row " + jawRow);
                    }
                    frontBusy = true;
                    if (Saving != (preferences.PowerSaver != 0) || Resting(clock.Elapsed.TotalSeconds) || FrameInterval(clock.Elapsed.TotalSeconds) != 115) throw new Exception("An old skin lost her old pace over a game.");
                    frontBusy = false;
                    mods.Load();
                    if (!idle.Old) throw new Exception("An old skin didn't stay in its cells after a reload.");
                    ArtColors.Set(new[] { "#0000FF", null, null, null, null });
                    Clip.ReloadAll();
                    if (!idle.Old || idle.Count != 16) throw new Exception("Colours moved an old skin out of its cells.");
                    ArtColors.Set(new string[ArtColors.Slots]);
                    Clip.ReloadAll();
                }
                finally
                {
                    ArtColors.Set(new string[ArtColors.Slots]);
                    if (worn != null) mods.Remove(worn);
                }
                if (idle.Old || idle.Count != 60 || idle.Fps != 24 || idle.ShiftX != IdleShiftX || !idle.HasFlipped) throw new Exception("Taking an old skin off didn't bring her new stand back.");
                checks.Add("PASS old skins: a 3840 x 384 idle.png imports and draws its 16 cells at 8 fps where they always sat, mirrors its own art facing left, keeps the old blink, mouth, pace and reload, and off brings her new stand back");

                using (Bitmap wrong = new Bitmap(Mods.OldIdleWide, 100))
                using (MemoryStream made = new MemoryStream())
                {
                    wrong.Save(made, ImageFormat.Png);
                    string bad = Path.Combine(output, "old-wrong" + Mods.SkinExtension);
                    File.Delete(bad);
                    using (ZipArchive zip = ZipFile.Open(bad, ZipArchiveMode.Create))
                    {
                        Put(zip, "skin.json", Encoding.UTF8.GetBytes("{\"format\":1,\"id\":\"old-wrong\",\"name\":\"old-wrong\"}"));
                        Put(zip, "idle.png", made.ToArray());
                    }
                    try { mods.Import(bad, null); throw new Exception("A strip of the wrong height got in on the old width."); }
                    catch (ModException refused) { if (refused.Message.IndexOf("match hers", StringComparison.Ordinal) < 0) throw new Exception("A wrong strip gave the wrong reason: " + refused.Message); }
                }

                string folder = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(System.Windows.Forms.Application.ExecutablePath), "..", "..", "mods"));
                string maidFile = Path.Combine(folder, "maid-suit" + Mods.SkinExtension), cyan = Path.Combine(folder, "colors-cyber-cyan" + Mods.Extension);
                using (Bitmap plain = Stood(idle, 29)) plain.Save(Path.Combine(output, "new-right.png"), ImageFormat.Png);
                facingLeft = true;
                using (Bitmap plain = Stood(idle, 29)) plain.Save(Path.Combine(output, "new-left.png"), ImageFormat.Png);
                facingLeft = false;
                using (Bitmap shut = Stood(idleBlink, 3)) shut.Save(Path.Combine(output, "new-blink.png"), ImageFormat.Png);
                using (Bitmap talking = Stood(idle, 29, 3)) talking.Save(Path.Combine(output, "new-talk.png"), ImageFormat.Png);
                if (File.Exists(cyan))
                {
                    Mod colours = mods.Import(cyan, null);
                    using (Bitmap coloured = Stood(idle, 29)) coloured.Save(Path.Combine(output, "new-colour.png"), ImageFormat.Png);
                    facingLeft = true;
                    using (Bitmap coloured = Stood(idle, 29)) coloured.Save(Path.Combine(output, "new-colour-left.png"), ImageFormat.Png);
                    facingLeft = false;
                    mods.Remove(colours);
                }
                else checks.Add("LIMIT standing art: the colour preset isn't beside this build, so its preview wasn't drawn");
                if (!File.Exists(maidFile)) { checks.Add("LIMIT old skins: the Maid Suit file isn't beside this build, so a real old skin wasn't tried"); return; }
                Mod maid = mods.ImportWorn(maidFile);
                // The Maid Suit came in her old cells, and since 2.1.0 it has her new stand too, so either is right here.
                bool oldMaid = maid != null && idle.Old;
                try
                {
                    if (maid == null || (oldMaid ? idle.Count != 16 || idle.Strip.Width != Mods.OldIdleWide : idle.Count != 60 || idle.Fps != 24 || !idle.HasFlipped))
                        throw new Exception("The Maid Suit didn't stand in the cells its idle.png is in: " + (maid == null ? "not imported" : idle.Count + " at " + idle.Fps));
                    using (Bitmap dressed = Stood(idle, 0)) dressed.Save(Path.Combine(output, "maid-right.png"), ImageFormat.Png);
                    facingLeft = true;
                    using (Bitmap dressed = Stood(idle, 0)) dressed.Save(Path.Combine(output, "maid-left.png"), ImageFormat.Png);
                    facingLeft = false;
                    using (Bitmap dressed = Stood(oldMaid ? blink : idleBlink, oldMaid ? 1 : 3)) dressed.Save(Path.Combine(output, "maid-blink.png"), ImageFormat.Png);
                    using (Bitmap dressed = Stood(idle, oldMaid ? 8 : 29, 3)) dressed.Save(Path.Combine(output, "maid-talk.png"), ImageFormat.Png);
                    int maidFloor, stillFloor;
                    double maidMiddle, stillMiddle;
                    using (Bitmap dressed = Stood(idle, 0)) Footing(dressed, out maidFloor, out maidMiddle);
                    mods.Remove(maid);
                    maid = null;
                    using (Bitmap plain = Stood(idle, 0)) Footing(plain, out stillFloor, out stillMiddle);
                    if (Math.Abs(maidFloor - stillFloor) > 2 || Math.Abs(maidMiddle - stillMiddle) > 6) throw new Exception("The Maid Suit's feet or body sit off her new stand: " + maidFloor + ", " + maidMiddle + " against " + stillFloor + ", " + stillMiddle);
                }
                finally { if (maid != null) mods.Remove(maid); }
                checks.Add("PASS old skins: the real Maid Suit stands in " + (oldMaid ? "her old cells" : "her new cells") + ", facing either way, on the same floor row as her new art");
            }
            finally
            {
                foreach (Mod left in mods.All.ToArray())
                    if ((left.Skin || left.File.Colors != null) && !string.Equals(left.File.Id, Mods.OwnModel, StringComparison.OrdinalIgnoreCase)) mods.Remove(left);
                preferences.Motion = motionWas;
                preferences.PowerSaver = saverWas;
                facingLeft = leftWas;
                veiled = veiledWas;
                veilUntil = veilWas;
                leanAngle = leanWas;
                nextGlitch = glitchWas;
                nodGain = 0;
                seat = seatWas;
                riding = ridingWas;
                dragging = draggingWas;
                walking = walkingWas;
                falling = fallingWas;
                frontBusy = busyWas;
                speech = speechWas;
                Play(clipWas);
            }
        }
#endif
    }
#endif
}
