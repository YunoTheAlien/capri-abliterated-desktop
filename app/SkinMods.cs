using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using System.IO.Compression;
using System.Text;
#if CROSS
using Companion = CapriDesktop.Pet;
using Size = Avalonia.PixelSize;
#else
using System.Drawing;
using System.Drawing.Imaging;
#endif

namespace CapriDesktop
{
    internal sealed partial class Mods
    {
        internal const string SkinExtension = ".neon-skin";
        private const long LargestSkin = 96L * 1024 * 1024;
        private const long LargestUnpacked = 256L * 1024 * 1024;
        private const long LargestPicture = 32L * 1024 * 1024;
        private const int MostEntries = 64;
        private const string SkinDetails = "skin.json";
        // Skins made before her artist's standing set hold idle.png in her old 16 cells of 240 by 384, and they still draw in those.
        internal const int OldIdleWide = 3840, OldIdleHigh = 384;
        // Legacy stand's hover tip, the same on every platform: Lachy's line, his spelling, and nothing else.
        internal const string LegacyTip = "Incase it broke your mod, soz!";
        // Legacy stand's art is her own strip from 0.8.5, in those same old cells. Skins are read first: a skin's idle_legacy.png
        // for Legacy stand, so one skin can carry both stands, then its idle.png, which wins over hers either way.
        internal static string StandArt(string name, bool legacy) { return legacy && name == "Capri.Sprite.idle.png" ? "Capri.Sprite.idle_legacy.png" : name; }

        // His frames (Lachy, 0.9.7): a skin's strip can be any whole number of her cells wide, up to 240, at its own fps up to
        // 60; her mouth, idle mouth, form and click keep her counts.
        internal const int MostFrames = 240, WidestStrip = 32767, FastestFps = 60;
        internal static readonly string[] FixedFrames = { "mouth", "idle_mouth", "form", "click" };
        private static readonly Dictionary<string, int> ownFrames = new Dictionary<string, int>();
        private static volatile Dictionary<string, int> rates = new Dictionary<string, int>();
        private static volatile Dictionary<string, int[]> holds = new Dictionary<string, int[]>();

        internal static string StripOf(string name)
        {
            string strip = name ?? "";
            if (strip.StartsWith("Capri.Sprite.", StringComparison.Ordinal)) strip = strip.Substring("Capri.Sprite.".Length);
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
        }

#if CHECKS
        // His frames: a strip of whole cells up to 240 takes its count, one past it or off a cell doesn't, her fixed strips
        // keep their size; a skin's fps from 1 to 60 is used, the top skin's over the one under; skin.json reads both lists.
        internal static void CheckFrames(List<string> checks)
        {
            List<string> wrong = new List<string>();
            Dictionary<string, int> ratesWas = rates;
            Dictionary<string, int[]> holdsWas = holds;
            try
            {
                int own = OwnFramesOf("idle");
                Size idle = Companion.ArtSize("Capri.Sprite.idle.png");
                if (own <= 0 || idle.Width <= 0) throw new Exception("her idle strip's own count wasn't known: " + own);
                int cell = idle.Width / own;
                if (FramesIn("idle", idle.Width, idle.Height, idle.Width, idle.Height) != own) wrong.Add("her own size didn't read as her count");
                if (FramesIn("idle", cell * 120, idle.Height, idle.Width, idle.Height) != 120) wrong.Add("120 cells didn't read as 120 frames");
                if (FramesIn("idle", cell * 8, idle.Height, idle.Width, idle.Height) != 8) wrong.Add("8 cells didn't read as 8 frames");
                if (FramesIn("idle", cell * (MostFrames + 1), idle.Height, idle.Width, idle.Height) != 0) wrong.Add("241 frames were taken");
                if (FramesIn("idle", cell * 8 + 1, idle.Height, idle.Width, idle.Height) != 0) wrong.Add("a strip off her cell was taken");
                if (FramesIn("idle", cell * 8, idle.Height + 1, idle.Width, idle.Height) != 0) wrong.Add("a strip of another height was taken");
                int mouth = OwnFramesOf("mouth");
                Size mouthSize = Companion.ArtSize("Capri.Sprite.mouth.png");
                if (mouth > 0 && mouthSize.Width > 0 && FramesIn("mouth", mouthSize.Width / mouth * (mouth + 1), mouthSize.Height, mouthSize.Width, mouthSize.Height) != 0) wrong.Add("her mouth took another count");
                ModFile under = new ModFile { Frames = new[] { new ModFrames { Strip = "idle", Fps = 12 }, new ModFrames { Strip = "walk", Fps = 20 } } };
                ModFile top = new ModFile { Frames = new[] { new ModFrames { Strip = "idle", Fps = 30 }, new ModFrames { Strip = "perch", Fps = 61 } } };
                Retime(new List<Mod> { new Mod { File = under }, new Mod { File = top } });
                if (RateOf("idle") != 30 || RateOf("Capri.Sprite.walk.png") != 20 || RateOf("perch") != 0) wrong.Add("speeds read as idle " + RateOf("idle") + ", walk " + RateOf("walk") + ", perch " + RateOf("perch"));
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
            }
            catch (Exception error) { wrong.Add(error.GetType().Name + ": " + error.Message); }
            finally { rates = ratesWas; holds = holdsWas; }
            if (wrong.Count > 0) throw new Exception("His skin frames: " + string.Join("; ", wrong.ToArray()));
            checks.Add("PASS his skin frames (chapter 49): a strip of whole cells up to 240 takes its count, 241 or off her cell or height doesn't, her mouth keeps hers; a skin's fps up to 60 is used, the top skin's first; skin.json reads frames and moves");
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
                Size own = Companion.ArtSize("Capri.Sprite.idle.png");
                int frames = OwnFramesOf("idle");
                moveCell = new Size(own.Width / (frames > 0 ? frames : 60), own.Height);
                return moveCell;
            }
        }

        internal static bool OwnMove(string name)
        {
            return Array.IndexOf(OwnMoveNames, name) >= 0 || Companion.HasArt("Capri.Sprite." + name + ".png") || Companion.HasArt("Capri.Sprite." + name);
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
            if (read.Moves.Length > MostMoves) throw new ModException("A skin can add up to " + MostMoves + " moves.");
            HashSet<string> names = new HashSet<string>(), strips = new HashSet<string>();
            foreach (ModMove move in read.Moves)
            {
                if (move == null) throw new ModException("A move in skin.json is empty.");
                string trouble = MoveNameTrouble(move.Name);
                if (trouble != null) throw new ModException(trouble);
                if (!names.Add(move.Name)) throw new ModException("The skin has two moves called " + move.Name + ".");
                string strip = string.IsNullOrEmpty(move.Strip) ? move.Name + ".png" : move.Strip;
                if (!MoveFile.IsMatch(strip) || OwnMove(strip)) throw new ModException("\"" + strip + "\" can't be the strip for " + move.Name + ". Call it " + move.Name + ".png and keep it at the top of the zip.");
                if (!strips.Add(strip)) throw new ModException("Two moves can't share " + strip + ".");
                if (move.Fps == 0) move.Fps = MoveFps;
                if (move.Fps < 1 || move.Fps > FastestFps) throw new ModException("\"" + move.Name + "\" needs a speed from 1 to " + FastestFps + " frames a second.");
                move.Strip = strip;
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
            if (MoveFrames(width, height) == 0) throw new ModException(MoveMisfit(move.Strip, width, height));
        }

        internal static int MoveFrames(int width, int height)
        {
            Size cell = MoveCell;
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
            return parts.ToArray();
        }

        internal sealed class SkinMove
        {
            internal string Name, File, Skin;
            internal int Fps, Frames;
            internal bool Loop;
            // When it plays: her states it fills (none: only by name), and whether it takes turns with her own clip.
            internal string[] When = new string[0];
            internal bool Rotation;
            // Its chain: a step in, the works one of which plays each time, a step out; each a file and its frames.
            internal KeyValuePair<string, int> In, Out;
            internal List<KeyValuePair<string, int>> Works = new List<KeyValuePair<string, int>>();
        }

        private static int FramesOfFile(string file)
        {
            try
            {
                byte[] head = new byte[24];
                using (FileStream reading = new FileStream(file, FileMode.Open, FileAccess.Read))
                    if (reading.Read(head, 0, 24) == 24 && head[0] == 137 && head[1] == 80)
                        return MoveFrames(head[16] << 24 | head[17] << 16 | head[18] << 8 | head[19], head[20] << 24 | head[21] << 16 | head[22] << 8 | head[23]);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return 0;
        }

        private static volatile SkinMove[] movesNow = new SkinMove[0];

        internal static SkinMove[] MovesNow { get { return movesNow; } }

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
                                frames = MoveFrames(head[16] << 24 | head[17] << 16 | head[18] << 8 | head[19], head[20] << 24 | head[21] << 16 | head[22] << 8 | head[23]);
                    }
                    catch (IOException) { continue; }
                    catch (UnauthorizedAccessException) { continue; }
                    if (frames <= 0) continue;
                    SkinMove made = new SkinMove { Name = move.Name, File = file, Skin = skin.Id, Fps = move.Fps > 0 ? move.Fps : MoveFps, Frames = frames, Loop = move.Loop, Rotation = move.Mode == "rotation" };
                    if (move.When != null) made.When = Array.ConvertAll(move.When, state => state.Trim().ToLowerInvariant());
                    string home = SkinHome(skin.Id);
                    foreach (string work in move.Works != null && move.Works.Length > 0 ? move.Works : new[] { move.Strip ?? (move.Name + ".png") })
                    {
                        int count = FramesOfFile(Path.Combine(home, work));
                        if (count > 0) made.Works.Add(new KeyValuePair<string, int>(Path.Combine(home, work), count));
                    }
                    if (!string.IsNullOrEmpty(move.In)) { int count = FramesOfFile(Path.Combine(home, move.In)); if (count > 0) made.In = new KeyValuePair<string, int>(Path.Combine(home, move.In), count); }
                    if (!string.IsNullOrEmpty(move.Out)) { int count = FramesOfFile(Path.Combine(home, move.Out)); if (count > 0) made.Out = new KeyValuePair<string, int>(Path.Combine(home, move.Out), count); }
                    if (made.Works.Count == 0) continue;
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

        private string SkinHome(string id) { return Path.Combine(SkinPlace(id), id + "-skin"); }

        private Mod LoadSkin(string file, HashSet<string> off)
        {
            string id = Path.GetFileNameWithoutExtension(file);
            string details = Path.Combine(SkinHome(id), SkinDetails);
            if (!File.Exists(details)) Relay(file, id);
            ModFile read = ReadSkin(File.ReadAllText(details));
            if (read.Id != id) throw new ModException("its file name doesn't match its id, " + read.Id + ".");
            return new Mod { File = read, Path = file, Skin = true, On = !off.Contains(read.Id) };
        }

        // Its pictures gone but its own file kept: unpacked from that file again, as an import would.
        private void Relay(string file, string id)
        {
            string unpacking = Path.Combine(folder, "skin-import-" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(unpacking);
                ModFile read = Unpack(file, unpacking);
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
                if (string.Equals(extension, SkinExtension, StringComparison.OrdinalIgnoreCase))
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
                if (read.Frames.Length > MostEntries) throw new ModException("A skin can set the speed of up to " + MostEntries + " strips.");
                foreach (ModFrames frames in read.Frames)
                {
                    string strip = frames == null ? null : frames.Strip;
                    if (string.IsNullOrEmpty(strip) || strip.IndexOfAny(new[] { '/', '\\', ':', '.' }) >= 0 || !Companion.HasArt("Capri.Sprite." + strip + ".png")) throw new ModException("\"" + strip + "\" in frames isn't one of her sprite strips.");
                    if (Array.IndexOf(FixedFrames, StripOf(strip)) >= 0) throw new ModException("\"" + strip + "\" keeps her own speed.");
                    if (frames.Fps < 1 || frames.Fps > FastestFps) throw new ModException("\"" + strip + "\" needs a speed from 1 to " + FastestFps + " frames a second.");
                    frames.Strip = StripOf(strip);
                }
            }
            CheckMoves(read);
            read.WakeNames = new string[0];
            read.HeardAs = new string[0];
            read.Accessory |= read.Overlay;
            return read;
        }

        private Mod ImportSkin(string file, bool turnOn)
        {
            string unpacking = Path.Combine(folder, "skin-import-" + Guid.NewGuid().ToString("N"));
            try
            {
                if (new FileInfo(file).Length > LargestSkin) throw new ModException("That skin is too big. The limit is " + LargestSkin / (1024 * 1024) + " MB.");
                Directory.CreateDirectory(unpacking);
                ModFile read = Unpack(file, unpacking);
                string home = SkinHome(read.Id), kept = Path.Combine(SkinPlace(read.Id), read.Id + SkinExtension);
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
                Load();
                Reskin();
                return All.Find(mod => mod.File.Id == read.Id);
            }
            catch (IOException error) { throw new ModException("Couldn't save that skin: " + error.Message); }
            catch (UnauthorizedAccessException error) { throw new ModException("Couldn't save that skin: " + error.Message); }
            finally
            {
                try { if (Directory.Exists(unpacking)) Directory.Delete(unpacking, true); }
                catch (IOException error) { Brain.Log("mods", -1, error.Message); }
                catch (UnauthorizedAccessException error) { Brain.Log("mods", -1, error.Message); }
            }
        }

        private static ModFile Unpack(string file, string into)
        {
            ModFile read = null;
            int pictures = 0;
            long total = 0;
            try
            {
                using (ZipArchive zip = ZipFile.OpenRead(file))
                {
                    if (zip.Entries.Count > MostEntries) throw new ModException("That skin has too many files. It should only hold skin.json and her sprite strips.");
                    List<ZipArchiveEntry> moving = new List<ZipArchiveEntry>();
                    foreach (ZipArchiveEntry entry in zip.Entries)
                    {
                        string name = entry.FullName;
                        if (name.Length == 0 || name.IndexOfAny(new[] { '/', '\\', ':' }) >= 0 || name.Contains("..")) throw new ModException("\"" + name + "\" can't be in a skin. Keep every file at the top of the zip.");
                        bool isDetails = name == SkinDetails;
                        if (!isDetails && !(name.EndsWith(".png", StringComparison.Ordinal) && Companion.HasArt("Capri.Sprite." + name)))
                        {
                            // A move's own strip (his moves, Lachy 0.9.7), checked once skin.json has said which it is.
                            if (MoveFile.IsMatch(name)) { moving.Add(entry); continue; }
                            throw new ModException("\"" + name + "\" isn't one of her sprite strips.");
                        }
                        string target = Path.Combine(into, name);
                        long size = Copy(entry, target, isDetails ? Largest : LargestPicture);
                        total += size;
                        if (total > LargestUnpacked) throw new ModException("That skin unpacks too big.");
                        if (isDetails) read = ReadSkin(File.ReadAllText(target));
                        else
                        {
                            CheckPicture(target, name);
                            pictures++;
                        }
                    }
                    if (read == null) throw new ModException("A skin needs a " + SkinDetails + " file.");
                    foreach (ZipArchiveEntry entry in moving)
                    {
                        ModMove move = read.Moves == null ? null : Array.Find(read.Moves, each => Array.IndexOf(MoveParts(each), entry.FullName) >= 0);
                        if (move == null) throw new ModException("\"" + entry.FullName + "\" isn't one of her sprite strips, or a move's strip in skin.json.");
                        string target = Path.Combine(into, entry.FullName);
                        total += Copy(entry, target, LargestPicture);
                        if (total > LargestUnpacked) throw new ModException("That skin unpacks too big.");
                        CheckMove(target, move);
                        pictures++;
                    }
                    if (read.Moves != null)
                        foreach (ModMove move in read.Moves)
                            foreach (string part in MoveParts(move))
                                if (!File.Exists(Path.Combine(into, part))) throw new ModException("The move " + move.Name + " needs " + part + " in the skin.");
                }
            }
            catch (InvalidDataException) { throw new ModException(WebPage(file) ? "That's the web page the skin is on, saved in its place. Download the file itself (Download raw file) and import that." : "That file isn't a valid skin zip."); }
            if (read == null) throw new ModException("A skin needs a " + SkinDetails + " file.");
            if (pictures == 0) throw new ModException("That skin has no pictures in it.");
            return read;
        }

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

        private static void CheckPicture(string file, string name)
        {
            byte[] head = new byte[24];
            using (FileStream reading = new FileStream(file, FileMode.Open, FileAccess.Read))
                if (reading.Read(head, 0, 24) != 24) throw new ModException("\"" + name + "\" isn't a PNG.");
            byte[] mark = { 137, 80, 78, 71, 13, 10, 26, 10 };
            for (int i = 0; i < mark.Length; i++) if (head[i] != mark[i]) throw new ModException("\"" + name + "\" isn't a PNG.");
            int width = head[16] << 24 | head[17] << 16 | head[18] << 8 | head[19], height = head[20] << 24 | head[21] << 16 | head[22] << 8 | head[23];
            Size own = Companion.ArtSize("Capri.Sprite." + name), wanted = new Size(width, height);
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

        // Skins stack: turning one on puts it on top of the others, and off takes it out of the stack.
        private void SetSkin(Mod mod, bool on)
        {
            HashSet<string> off = Off();
            if (on) off.Remove(mod.File.Id); else off.Add(mod.File.Id);
            WriteOff(off);
            if (on) OnTop(mod.File.Id);
            mod.On = on;
            Apply();
        }

        private const string StackFile = "stack.txt";

        // Her skins that are on, bottom first, in the order they were put on.
        internal List<Mod> SkinStack
        {
            get
            {
                List<string> order = StackOrder();
                List<Mod> on = All.FindAll(mod => mod.Skin && mod.On);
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
            if (wanted != Companion.SkinFolder || lastSkin != wanted || colours != lastColours || layers != string.Join("|", Companion.SkinAccessories) || layers != lastAccessories) Reskin(wanted);
        }

        private string lastSkin, lastAccessories = "";

        // The bottom of her stack is her outfit, drawn whole, unless it's an accessory, which goes over her own look.
        private string WantedSkin()
        {
            List<Mod> stack = SkinStack;
            return stack.Count == 0 || stack[0].File.Accessory ? null : SkinHome(stack[0].File.Id);
        }

        // Every skin above it, bottom first: "=" before an accessory, drawn as it is, and "~" before a whole skin, of which
        // only what it changes from her own art is drawn, so its cat ears or hat go on over the outfit below.
        private string[] WantedAccessories()
        {
            List<Mod> stack = SkinStack;
            List<string> layers = new List<string>();
            for (int i = 0; i < stack.Count; i++)
            {
                if (i == 0 && !stack[0].File.Accessory) continue;
                layers.Add((stack[i].File.Accessory ? "=" : "~") + SkinHome(stack[i].File.Id));
            }
            return layers.ToArray();
        }

        private void Reskin() { Reskin(WantedSkin()); }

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

        private const string SpriteLead = "Capri.Sprite.";

        // Her skin's picture for name, or null to use her own, not yet coloured.
        private static Bitmap SkinArt(string name)
        {
            string skin = SkinFolder;
            if (skin == null || !name.StartsWith(SpriteLead, StringComparison.Ordinal)) return null;
            return SkinPicture(Path.Combine(skin, name.Substring(SpriteLead.Length)), name);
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

        // A move's own strip from its skin, finished as her art is (his moves, Lachy 0.9.7).
        internal static Bitmap MoveArt(string file, string name)
        {
            using (Bitmap read = SkinPicture(file, "Capri.Sprite." + name + ".png"))
                return read == null ? null : Finished(read);
        }

        private void Reskinned()
        {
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
            try
            {
                if (mods.Import(red, null) == null || shown().R != 255 || shown().B != 0) throw new Exception("Importing a skin didn't change her art.");
                Bitmap untouched = walk.Strip;
                if (untouched.GetPixel(0, 0) == Color.Red) throw new Exception("A skin changed a strip it doesn't hold.");
                if (mods.Import(blue, null) == null || shown().B != 255) throw new Exception("A second skin didn't go on top.");
                Mod redMod = mods.All.Find(mod => mod.File.Id == "skin-red"), blueMod = mods.All.Find(mod => mod.File.Id == "skin-blue");
                if (!redMod.On || !blueMod.On || mods.SkinStack.Count != 2 || mods.SkinStack[1] != blueMod) throw new Exception("Two skins didn't stack, newest on top.");
                mods.Set(redMod, false, null);
                if (shown().B != 255 || mods.SkinStack.Count != 1) throw new Exception("Turning the bottom skin off didn't leave the other.");
                mods.Set(redMod, true, null);
                if (shown().R != 255 || mods.SkinStack[1] != redMod) throw new Exception("Turning a skin on again didn't put it on top.");
                mods.Set(redMod, false, null);
                mods.Set(blueMod, false, null);
                if (shown() != original) throw new Exception("Turning every skin off didn't bring her art back.");
                mods.Set(blueMod, true, null);
                mods.Set(redMod, true, null);
                mods.Load();
                redMod = mods.All.Find(mod => mod.File.Id == "skin-red");
                blueMod = mods.All.Find(mod => mod.File.Id == "skin-blue");
                if (shown().R != 255 || mods.SkinStack.Count != 2 || mods.SkinStack[1] != redMod) throw new Exception("The stack's order didn't last a reload.");
                checks.Add("PASS skins: several stack with the newest on top, on again moves one to the top, off leaves the rest, and the order lasts a reload");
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
                // A mod that stays off on this Capri: switched off with why on a read, refused when turned on, never offered.
                string pulledMod = Path.Combine(output, "better-toolbar-capri" + Mods.Extension);
                File.WriteAllText(pulledMod, "{\"format\":1,\"id\":\"better-toolbar-capri\",\"name\":\"Better Toolbar\",\"hearing_log\":true}");
                Mod pulledIn = null;
                try { pulledIn = mods.Import(pulledMod, null); } catch (ModException) { }
                mods.Load();
                pulledIn = mods.All.Find(mod => mod.File.Id == "better-toolbar-capri");
                string heldOff = null;
                if (pulledIn != null) { try { mods.Set(pulledIn, true, null); } catch (ModException error) { heldOff = error.Message; } }
                if (pulledIn == null || pulledIn.On || heldOff == null || heldOff.IndexOf(ModsOff.Breaks, StringComparison.Ordinal) < 0 || !mods.Problems.Exists(one => one.Contains(ModsOff.Breaks)))
                    throw new Exception("A mod that stays off on this Capri wasn't held off: " + (pulledIn == null ? "not read" : "on " + pulledIn.On) + ", turning it on said " + (heldOff ?? "nothing"));
                List<ModListing> offered = new List<ModListing> { new ModListing { Folder = "better-toolbar-capri", FileName = "better-toolbar-capri.capri-code" }, new ModListing { Folder = "cat-ears", FileName = "cat-ears.capri-skin" } };
                offered.RemoveAll(listing => ModsOff.Why(Path.GetFileNameWithoutExtension(listing.FileName)) != null);
                if (offered.Count != 1 || offered[0].Folder != "cat-ears") throw new Exception("The directory still offered a mod that stays off.");
                mods.Remove(pulledIn);
                // The fix book's refusals count by id too, whatever the file's hash; an adapted one doesn't.
                Func<Dictionary<string, ModFixes.Fix>> bookWas = ModFixes.Loaded;
                try
                {
                    Dictionary<string, ModFixes.Fix> book = new Dictionary<string, ModFixes.Fix>(StringComparer.Ordinal)
                    {
                        { "zz-refused", new ModFixes.Fix { File = "zz-refused.capri-code", Sha256 = "00", Verdict = "rejected", Why = "it reaches past her settings." } },
                        { "zz-held", new ModFixes.Fix { File = "zz-held.capri-code", Sha256 = "00", Verdict = "held", Why = "held for now." } },
                        { "zz-adapted", new ModFixes.Fix { File = "zz-adapted.capri-code", Sha256 = "00", Verdict = "adapted" } }
                    };
                    ModFixes.Loaded = delegate { return book; };
                    if (ModsOff.Why("zz-refused") != "it reaches past her settings" || ModsOff.Why("zz-held") == null || ModsOff.Why("zz-adapted") != null)
                        throw new Exception("The fix book's refusals didn't keep a mod off by its id: " + ModsOff.Why("zz-refused") + " / " + ModsOff.Why("zz-adapted"));
                }
                finally { ModFixes.Loaded = bookWas; }
                checks.Add("PASS mods that stay off on this Capri: switched off with why on a read, refused when turned on, and not offered in the directory; one the fix book refuses or holds stays off by its id, an adapted one doesn't");
                mods.Set(redMod, false, null);
                string patched = Path.Combine(output, "skin-patch" + Mods.SkinExtension);
                if (File.Exists(patched)) File.Delete(patched);
                using (ZipArchive zip = ZipFile.Open(patched, ZipArchiveMode.Create))
                using (Stream own = Assembly2.GetManifestResourceStream("Capri.Sprite.idle.png"))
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
                Mod patch = mods.Import(patched, null);
                Color patchShown = idle.Strip.GetPixel(110, 50), outfit = idle.Strip.GetPixel(0, 0), hair = idle.Strip.GetPixel(95, 90), taken = idle.Strip.GetPixel(29, 79);
                if (patch == null || patchShown.G != 255 || patchShown.R != 0 || outfit.B != 255 || hair.B != 255 || hair.R != 0) throw new Exception("A whole skin stacked over another didn't add only what it changes: " + patchShown + " " + outfit + " " + hair);
                if (taken.A != 0) throw new Exception("A whole skin stacked over another left the outfit under it where it takes her away: " + taken);
                mods.Remove(patch);
                mods.Set(mods.All.Find(mod => mod.File.Id == "skin-blue"), false, null);
                mods.Set(mods.All.Find(mod => mod.File.Id == "skin-red"), true, null);
                redMod = mods.All.Find(mod => mod.File.Id == "skin-red");
                if (shown().R != 255 || mods.SkinStack.Count != 1) throw new Exception("The stack didn't settle back to one skin.");
                checks.Add("PASS skins: a whole skin stacked over another adds only what it changes from her own art and takes away what it takes from her, so the outfit under it shows everywhere else");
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
                mods.Set(mods.All.Find(mod => mod.File.Id == "skin-blue"), true, null);
                if (at(1).B != 255 || at(20).B != 255) throw new Exception("A skin turned on over an accessory didn't go on top of it.");
                Mod earsAgain = mods.All.Find(mod => mod.File.Id == "skin-ears");
                mods.Set(earsAgain, false, null);
                mods.Set(earsAgain, true, null);
                if (at(1).G != 255 || at(20).B != 255) throw new Exception("Turning an accessory on again didn't put it back on top.");
                Mod hat = mods.Import(accessory("skin-hat", Color.Yellow), null);
                if (hat == null || at(1).R != 255 || at(1).G != 255 || at(1).B != 0) throw new Exception("The last accessory isn't on top.");
                mods.Set(hat, false, null);
                mods.Set(mods.All.Find(mod => mod.File.Id == "skin-blue"), false, null);
                if (at(1).G != 255 || at(1).R != 0 || at(20).A == 255 && at(20).B == 255 && at(20).R == 0) throw new Exception("An accessory didn't draw over her own art.");
                mods.Load();
                if (at(1).G != 255 || mods.All.Find(mod => mod.File.Id == "skin-hat").On) throw new Exception("Accessories didn't stay as they were after a reload.");
                foreach (Mod layer in mods.All.ToArray()) if (layer.File.Accessory) mods.Remove(layer);
                if (SkinAccessories.Length != 0 || at(1).G == 255 && at(1).R == 0 || Directory.Exists(Path.Combine(mods.Folder, Mods.SkinsCapri, "skin-ears-skin"))) throw new Exception("Removing accessories left them drawn.");
                mods.Set(mods.All.Find(mod => mod.File.Id == "skin-red"), true, null);
                checks.Add("PASS skins: an accessory draws as it is over whatever is under it in the stack, or her own art, the newest is on top, the order lasts a reload, and removing it takes it away");
                using (Bitmap wrong = new Bitmap(10, 10))
                using (MemoryStream made = new MemoryStream())
                {
                    wrong.Save(made, ImageFormat.Png);
                    string[,] cases = { { "skin-size", "idle.png", "match hers" }, { "skin-unknown", "evil.png", "sprite strips" }, { "skin-path", "..\\idle.png", "top of the zip" }, { "skin-deep", "x/idle.png", "top of the zip" } };
                    for (int i = 0; i < cases.GetLength(0); i++)
                    {
                        string bad = pack(cases[i, 0], Color.Empty, new Dictionary<string, byte[]> { { cases[i, 1], made.ToArray() } });
                        try { mods.Import(bad, null); throw new Exception("A bad skin was let in: " + cases[i, 0]); }
                        catch (ModException refused) { if (refused.Message.IndexOf(cases[i, 2], StringComparison.Ordinal) < 0) throw new Exception("A bad skin gave the wrong reason: " + refused.Message); }
                    }
                }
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
                if (Directory.GetDirectories(mods.Folder, "skin-import-*").Length != 0 || mods.All.FindAll(mod => mod.Skin).Count != 2) throw new Exception("A refused skin left something behind.");
                checks.Add("PASS skins: wrong sizes, unknown names, paths out of the folder, fake pictures and broken zips are refused and leave nothing behind");
                foreach (Mod left in mods.All.ToArray()) mods.Remove(left);
                if (shown() != original || Directory.Exists(Path.Combine(mods.Folder, Mods.SkinsCapri)) && Directory.GetDirectories(Path.Combine(mods.Folder, Mods.SkinsCapri), "skin-*").Length != 0) throw new Exception("Removing skins left them behind.");
                checks.Add("PASS skins: removing a skin deletes it and restores her art");
                string real = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(System.Windows.Forms.Application.ExecutablePath), "..", "..", "mods", "maid-suit" + Mods.OldKind(Mods.SkinExtension)));
                if (!File.Exists(real)) { checks.Add("LIMIT skins: the Maid Suit file isn't beside this build, so it wasn't imported"); return; }
                Mod maid = mods.Import(real, null);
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
                foreach (Mod left in mods.All.ToArray()) if (left.Skin) mods.Remove(left);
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
                using (Stream strip = Assembly2.GetManifestResourceStream("Capri.Sprite.idle_legacy.png"))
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

                string turned = Hands.Do("capri_settings", new ToolArguments { Action = "on", Name = "legacy_stand" });
                if (turned != "Turned Legacy stand on." || !LegacyStand || !mainframe.LegacyStandShown || idle.Count != 16) throw new Exception("Her settings tool didn't turn Legacy stand on: " + turned);
                string again = Hands.Do("capri_settings", new ToolArguments { Action = "on", Name = "legacy_stand" });
                string listed = Hands.Do("capri_settings", new ToolArguments { Action = "list", Name = "legacy_stand" });
                turned = Hands.Do("capri_settings", new ToolArguments { Action = "off", Name = "legacy_stand" });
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
                    return mods.Import(file, null);
                };
                Mod worn = wear("legacy-old", Mods.OldIdleWide, Color.FromArgb(255, 10, 200, 90));
                try
                {
                    Color skinned = idle.Strip.GetPixel(10, 10);
                    if (worn == null || !idle.Old || skinned.G != 200 || skinned.R != 10) throw new Exception("Legacy stand went over a skin's own old idle: " + skinned);
                    mods.Remove(worn);
                    worn = null;
                    if (!idle.Old || idle.Strip.GetPixel(10, 10).A != 0) throw new Exception("Taking a skin off lost Legacy stand.");
                    worn = wear("legacy-new", Companion.ArtSize("Capri.Sprite.idle.png").Width, Color.FromArgb(255, 20, 40, 220));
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
                            using (Bitmap art = new Bitmap(strip == "idle.png" ? Companion.ArtSize("Capri.Sprite.idle.png").Width : Mods.OldIdleWide, Mods.OldIdleHigh, PixelFormat.Format32bppArgb))
                            using (MemoryStream made = new MemoryStream())
                            {
                                using (Graphics paper = Graphics.FromImage(art)) paper.Clear(strip == "idle.png" ? Color.FromArgb(255, 20, 40, 220) : Color.FromArgb(255, 10, 200, 90));
                                art.Save(made, ImageFormat.Png);
                                Put(zip, strip, made.ToArray());
                            }
                    }
                    worn = mods.Import(both, null);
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
                    Mod maid = mods.Import(maidFile, null);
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
                foreach (Mod left in mods.All.ToArray()) if (left.Skin || left.File.Colors != null) mods.Remove(left);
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
                    if (!name.StartsWith("Capri.Sprite.", StringComparison.Ordinal)) continue;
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
                Mod worn = mods.Import(oldSkin, null);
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
                Mod maid = mods.Import(maidFile, null);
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
                foreach (Mod left in mods.All.ToArray()) if (left.Skin || left.File.Colors != null) mods.Remove(left);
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
