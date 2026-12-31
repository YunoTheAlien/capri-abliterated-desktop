#if !CROSS
using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using DesktopNeon.Choices;

namespace DesktopNeon
{
    // The caller supplies a fixed app-owned file outside game saves. Never use a spoken name.
    // A competing writer, an unreadable file or an interrupted write must not become an empty history.
    internal sealed class SeedFile
    {
        private readonly string path;
        private readonly byte[] purpose;
        private const int Limit = 512 * 1024;

        internal SeedFile(string file)
        {
            if (string.IsNullOrWhiteSpace(file) || !Path.IsPathRooted(file)) throw new ArgumentException("Expected an absolute path.");
            path = Path.GetFullPath(file);
            purpose = Encoding.UTF8.GetBytes("Seed local 1\n" + path.ToUpperInvariant());
        }

        private byte[] Read()
        {
            try
            {
                using (var input = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete))
                {
                    if (input.Length == 0 || input.Length > Limit) throw new InvalidDataException();
                    using (var reader = new StreamReader(input, Encoding.ASCII))
                    {
                        byte[] data = MachineSeal.Unseal(reader.ReadToEnd(), purpose);
                        if (data == null || data.Length == 0) throw new InvalidDataException();
                        return data;
                    }
                }
            }
            catch (FileNotFoundException) { return null; }
        }

        internal bool TryRead(out byte[] data)
        {
            data = null;
            try { data = Read(); return true; }
            catch (Exception e) { if (!Unavailable(e)) throw; return false; }
        }

        private static bool Unavailable(Exception e)
        {
            return e is IOException || e is InvalidDataException || e is UnauthorizedAccessException ||
                e is CryptographicException || e is FormatException || e is System.Security.SecurityException;
        }

        // Readers see only the last committed file. The caller can decline by returning null.
        internal bool Change(Func<byte[], byte[]> update)
        {
            for (int attempt = 0; ; attempt++)
            {
                try { return Commit(update); }
                catch (IOException e)
                {
                    int code = e.HResult & 65535;
                    if (attempt >= 2 || (code != 32 && code != 33)) return false;
                    System.Threading.Thread.Sleep(15 * (attempt + 1));
                }
            }
        }

        private bool Commit(Func<byte[], byte[]> update)
        {
            try
            {
                using (new FileStream(path + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
                {
                    byte[] old;
                    if (!TryRead(out old)) return false;
                    byte[] data = update(old);
                    if (data == null || data.Length == 0 || data.Length > 300 * 1024) return false;
                    byte[] sealedData = Encoding.ASCII.GetBytes(MachineSeal.Seal(data, purpose));
                    if (sealedData.Length > Limit) return false;
                    string staging = path + ".pending";
                    using (var stream = new FileStream(staging, FileMode.Create, FileAccess.Write, FileShare.None))
                    {
                        stream.Write(sealedData, 0, sealedData.Length);
                        stream.Flush(true);
                    }
                    if (old == null) File.Move(staging, path);
                    else File.Replace(staging, path, null);
                    return true;
                }
            }
            catch (IOException) { throw; }
            catch (Exception e) { if (!Unavailable(e)) throw; return false; }
        }
    }

    // Seed's private request index is usable with no House installed. One date per
    // category, never a transcript, screen, mod prompt, permission or queued action.
    internal sealed class SeedRequests
    {
        internal readonly string PathName;
        private readonly SeedFile file;
        private const int Count = (int)HouseWish.Studio + 1;

        internal SeedRequests(string folder, string model, bool side)
        {
            using (var hash = SHA256.Create())
            {
                string id = BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(model))).Replace("-", "");
                PathName = Path.Combine(folder, "requests-" + (side ? "b-" : "a-") + id + ".dat");
            }
            file = new SeedFile(PathName);
        }

        private static DateTime[] Decode(byte[] bytes)
        {
            var days = new DateTime[Count];
            if (bytes == null) return days;
            if (bytes.Length != Count * 8 || BitConverter.ToInt64(bytes, 0) != 1) return null;
            for (int i = 1; i < Count; i++)
            {
                long ticks = BitConverter.ToInt64(bytes, i * 8);
                if (ticks < 0 || ticks > DateTime.MaxValue.Ticks || ticks % TimeSpan.TicksPerDay != 0) return null;
                days[i] = new DateTime(ticks);
            }
            return days;
        }

        internal DateTime[] Days()
        {
            byte[] bytes;
            return file.TryRead(out bytes) ? Decode(bytes) ?? new DateTime[0] : new DateTime[0];
        }

        private static bool Free(DateTime[] days, DateTime now)
        {
            return days != null && days.Length == Count && !Array.Exists(days, day => day >= now.Date);
        }

        internal bool Available(DateTime now) { return Free(Days(), now); }

        internal bool Record(HouseWish wish, DateTime now)
        {
            if ((int)wish <= 0 || (int)wish >= Count) return false;
            try
            {
                return file.Change(delegate(byte[] previous)
                {
                    DateTime[] days = Decode(previous);
                    if (!Free(days, now)) return null;
                    days[(int)wish] = now.Date;
                    byte[] bytes = new byte[Count * 8];
                    BitConverter.GetBytes(1L).CopyTo(bytes, 0);
                    for (int i = 1; i < Count; i++) BitConverter.GetBytes(days[i].Ticks).CopyTo(bytes, i * 8);
                    return bytes;
                });
            }
            catch (IOException) { return false; }
        }
    }

    // Commit the numeric cursor with the snapshot for this file. The caller supplies current identity,
    // permission and revocation generation independently.
    internal sealed class SeedStore
    {
        private readonly SeedFile file;

        private readonly SeedFile authority;

        internal SeedStore(string ownerFile)
        {
            file = new SeedFile(ownerFile);
            authority = new SeedFile(ownerFile + ".owner");
        }

        // The second file seals the approved checkpoint separately. Keep both files out of game saves.
        // Require current scope and permission even after a profile restore.
        private static byte[] Stamp(SeedScope scope, byte[] data)
        {
            long issued, through;
            return Stamp(scope, data, out issued, out through);
        }

        private static byte[] Stamp(SeedScope scope, byte[] data, out long issued, out long through)
        {
            SeedReplay replay = Unpack(scope, data, out issued);
            through = replay == null ? 0 : replay.Through;
            if (replay == null) return null;
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream))
            using (var hash = SHA256.Create())
            {
                writer.Write(1);
                writer.Write(scope.Generation);
                writer.Write(issued);
                writer.Write(replay.Through);
                writer.Write(hash.ComputeHash(data));
                return stream.ToArray();
            }
        }

        private static bool Matches(byte[] stamp, SeedScope scope, byte[] data)
        {
            if (data == null) return stamp == null;
            if (stamp == null) return false;
            byte[] expected = Stamp(scope, data);
            return expected != null && System.Linq.Enumerable.SequenceEqual(stamp, expected);
        }

        // The companion file only establishes integrity. Consent belongs to
        // this instance and the exact snapshot presented for review.
        internal sealed class Review
        {
            internal readonly SeedScope Scope;
            internal readonly long Through, Issued;

            internal readonly int Retained;
            internal readonly bool Unfinished;

            internal Review(SeedScope scope, long through, long issued, int retained, bool unfinished)
            {
                Scope = scope;
                Through = through;
                Issued = issued;
                Retained = retained;
                Unfinished = unfinished;
            }
        }

        private Review offered;
        private byte[] offeredStamp, approved;
        private SeedScope authorised;
        // A fresh approval of identical bytes starts a different read session.
        // No replay, callback or approval is kept by this flag.
        private SeedReplay.ReadVersion reads;

        private void RetireReads()
        {
            if (reads != null) reads.Retire();
            reads = null;
        }

        internal void CloseAccess()
        {
            lock (file)
            {
                offered = null;
                offeredStamp = approved = null;
                RetireReads();
                pending = default(SeedDecision);
                pendingId = Guid.Empty;
                pendingRequest = null;
            }
        }

        // The local caller presents counts only, then returns this exact
        // review with a fresh answer. Restarting cannot recreate the offer.
        internal Review RequestAccess(SeedScope scope, bool permitted)
        {
            Review result;
            Recheck(scope, permitted, 0, 0, out result);
            return result;
        }

        internal enum Access { Denied, Empty, Unavailable, Incomplete, Mismatch, Behind, Ready }

        // Recheck after restoring both files from one backup.
        // Never repair by trusting one file, or count withdrawn events as examples.
        internal Access Recheck(SeedScope scope, bool permitted, long minimumThrough, long minimumIssued, out Review result)
        {
            lock (file)
            {
                CloseAccess();
                result = null;
                if (!permitted || !scope.Valid || minimumThrough < 0 || minimumIssued < 0) return Access.Denied;
                byte[] data, stamp;
                if (!file.TryRead(out data) || !authority.TryRead(out stamp)) return Access.Unavailable;
                if (data == null && stamp == null)
                    return minimumThrough > 0 || minimumIssued > 0 || highestGeneration > 0 ? Access.Behind : Access.Empty;
                if (data == null || stamp == null) return Access.Incomplete;
                if (!Matches(stamp, scope, data)) return Access.Mismatch;
                long issued;
                Guid attempt;
                var replay = Unpack(scope, data, out issued, out attempt);
                if (replay == null) return Access.Mismatch;
                if (scope.Generation < highestGeneration || issued < Math.Max(minimumIssued, highestIssue) ||
                    replay.Through < Math.Max(minimumThrough, highestThrough)) return Access.Behind;
                // A declined review grants nothing. Keep the observed positions
                // in this store so an older backup cannot replace a newer review.
                highestIssue = issued;
                highestThrough = replay.Through;
                highestGeneration = scope.Generation;
                offeredStamp = stamp;
                result = offered = new Review(scope, replay.Through, issued, replay.Inspect(scope, true).Length,
                    attempt != Guid.Empty);
                return Access.Ready;
            }
        }

        internal bool Answer(Review review, SeedScope current, bool permitted, bool accepted)
        {
            lock (file)
            {
                if (review == null || review != offered) return false;
                var expected = offeredStamp;
                offered = null;
                offeredStamp = null;
                byte[] data, stamp;
                if (!permitted || !accepted || !current.Equals(review.Scope) ||
                    !file.TryRead(out data) || data == null || !authority.TryRead(out stamp) ||
                    !Matches(stamp, current, data) || !System.Linq.Enumerable.SequenceEqual(expected, stamp)) return false;
                approved = stamp;
                authorised = current;
                return true;
            }
        }

        private bool Current(SeedScope scope, byte[] stamp)
        {
            if (approved != null && authorised.Equals(scope) && stamp != null &&
                System.Linq.Enumerable.SequenceEqual(approved, stamp)) return true;
            CloseAccess();
            return false;
        }

        // Create requires explicit first use. Withdrawal works while locked.
        // Commit the companion last and advance consent only on success.
        private enum Write { Update, Create, Withdraw }

        private bool Change(SeedScope before, SeedScope after, Func<byte[], byte[]> update, Write mode = Write.Update)
        {
            lock (file)
            {
                if (mode == Write.Withdraw) CloseAccess();
                byte[] nextStamp = null;
                long nextIssued = 0, nextThrough = 0;
                bool committed = authority.Change(stamp => {
                    if (mode == Write.Update && !Current(before, stamp)) return null;
                    bool written = file.Change(old => {
                        if (!Matches(stamp, before, old))
                        {
                            CloseAccess();
                            return null;
                        }
                        byte[] next = update(old);
                        if (next == null) return null;
                        nextStamp = Stamp(after, next, out nextIssued, out nextThrough);
                        return nextStamp == null ? null : next;
                    });
                    if (written) RetireReads();
                    return written ? nextStamp : null;
                });
                if (committed)
                {
                    highestIssue = Math.Max(highestIssue, nextIssued);
                    highestThrough = Math.Max(highestThrough, nextThrough);
                    highestGeneration = Math.Max(highestGeneration, after.Generation);
                }
                if (committed && mode != Write.Withdraw)
                {
                    offered = null;
                    offeredStamp = null;
                    approved = nextStamp;
                    authorised = after;
                }
                return committed;
            }
        }

        // A process can earn a result for its own last issue only. Recovery keeps the
        // number but never rebuilds the authority to dispatch or confirm an old request.
        private SeedDecision pending;
        // A restored pair can reuse an occurrence number. Match this issue
        // to the exact writer as well. Reopening never reloads pendingId.
        private Guid pendingId;
        private object pendingRequest;
        private long highestIssue, highestThrough, highestGeneration;
        private const long WithIssued = -1, WithAttempt = -2;

        private static byte[] Pack(SeedReplay replay, SeedScope scope, long issued = 0, Guid attempt = default(Guid))
        {
            byte[] snapshot = replay.Save(scope, true);
            if (snapshot == null) return null;
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream))
            {
                writer.Write(attempt == Guid.Empty ? WithIssued : WithAttempt);
                writer.Write(Math.Max(issued, replay.Through));
                writer.Write(replay.Through);
                if (attempt != Guid.Empty) writer.Write(attempt.ToByteArray());
                writer.Write(snapshot);
                return stream.ToArray();
            }
        }

        private static SeedReplay Unpack(SeedScope scope, byte[] bytes, out long issued)
        {
            Guid ignored;
            return Unpack(scope, bytes, out issued, out ignored);
        }

        private static SeedReplay Unpack(SeedScope scope, byte[] bytes, out long issued, out Guid attempt)
        {
            attempt = Guid.Empty;
            issued = 0;
            if (bytes == null || bytes.Length <= 8 || bytes.Length > 256 * 1024 + 40) return null;
            using (var reader = new BinaryReader(new MemoryStream(bytes, false)))
            {
                long through = reader.ReadInt64();
                bool tagged = through == WithAttempt;
                if (tagged || through == WithIssued)
                {
                    if (bytes.Length <= 24) return null;
                    issued = reader.ReadInt64();
                    through = reader.ReadInt64();
                    if (tagged)
                    {
                        if (bytes.Length <= 40 || issued <= through) return null;
                        attempt = new Guid(reader.ReadBytes(16));
                        if (attempt == Guid.Empty) return null;
                    }
                }
                else issued = through; // Earlier records held only the confirmed cursor.
                if (through < 0 || issued < through) return null;
                return SeedReplay.Restore(scope, true, through, reader.ReadBytes(bytes.Length - (int)reader.BaseStream.Position));
            }
        }

        // Only an explicit first-use decision may initialise a stream. Reads never create it.
        internal bool Create(SeedScope current, bool permitted)
        {
            lock (file)
                return permitted && current.Valid && highestGeneration == 0 &&
                    Change(current, current, old => old == null ? Pack(new SeedReplay(current), current) : null, Write.Create);
        }

        internal SeedReplay Read(SeedScope current, bool permitted, long minimumThrough)
        {
            long issued;
            return Read(current, permitted, minimumThrough, 0, out issued);
        }

        internal SeedReplay Read(SeedScope current, bool permitted, long minimumThrough, long minimumIssued, out long issued)
        {
            lock (file)
            {
                issued = 0;
                byte[] data, stamp;
                if (!permitted || !current.Valid || minimumThrough < 0 || minimumIssued < 0 ||
                    approved == null) return null;
                if (!authority.TryRead(out stamp) || !Current(current, stamp) ||
                    !file.TryRead(out data) || data == null || !Matches(stamp, current, data))
                {
                    CloseAccess();
                    return null;
                }
                long last;
                SeedReplay result = Unpack(current, data, out last);
                if (result == null || result.Through < minimumThrough || last < minimumIssued) return null;
                if (reads == null) reads = new SeedReplay.ReadVersion();
                result.BindRead(reads);
                issued = last;
                return result;
            }
        }

        // The caller checks focus and stop before dispatch. Persist first.
        // Pass the same request object back with its result. Gaps earn no credit.
        internal bool Issue(SeedScope current, bool permitted, long through, long issued, SeedDecision proposal, Idea[] eligible,
            object request = null)
        {
            if (!permitted || !current.Valid || through < 0 || issued < through || eligible == null ||
                proposal.Occurrence <= issued || !proposal.Valid()) return false;
            var ticket = proposal.Copy();
            lock (file)
            {
                if (issued < highestIssue) return false;
                var id = Guid.NewGuid();
                bool saved = Change(current, current, old => {
                    long last;
                    SeedReplay replay = Unpack(current, old, out last);
                    if (replay == null || replay.Through != through || last != issued ||
                        !replay.CanAct(ticket, current, true, eligible)) return null;
                    return Pack(replay, current, ticket.Occurrence, id);
                });
                if (saved)
                {
                    highestIssue = ticket.Occurrence;
                    pending = ticket;
                    pendingId = id;
                    pendingRequest = request;
                }
                return saved;
            }
        }

        internal bool Complete(SeedScope current, bool permitted, SeedDecision observation, object request = null)
        {
            lock (file)
            {
                var result = pending;
                if (result.Occurrence <= 0 || observation.Occurrence != result.Occurrence) return false;
                if (!object.ReferenceEquals(request, pendingRequest)) return false;
                pendingRequest = null;
                var id = pendingId;
                pendingId = Guid.Empty;
                pending = default(SeedDecision);
                if (!permitted || !current.Equals(result.Scope) || !current.Equals(observation.Scope) ||
                    observation.Action != result.Action || observation.ObservedAt <= result.ObservedAt ||
                    observation.Outcome == SeedOutcome.Untried) return false;
                result.ObservedAt = observation.ObservedAt;
                result.Observed = observation.Observed;
                result.Outcome = observation.Outcome;
                result.Responsible = observation.Responsible;
                result.Intervention = observation.Intervention;
                result.Origin = observation.Origin;
                result.ElapsedMs = observation.ElapsedMs;
                return Change(current, current, old => {
                    long last;
                    Guid stored;
                    SeedReplay replay = Unpack(current, old, out last, out stored);
                    if (replay == null || stored == Guid.Empty || stored != id ||
                        last != result.Occurrence || !replay.Record(result, current, true)) return null;
                    return Pack(replay, current);
                });
            }
        }

        internal bool Record(SeedScope current, bool permitted, long expectedThrough, SeedDecision decision)
        {
            if (!permitted || !current.Valid || expectedThrough < 0) return false;
            return Change(current, current, old => {
                long issued;
                SeedReplay replay = Unpack(current, old, out issued);
                if (replay == null || decision.Occurrence <= issued || replay.Through != expectedThrough ||
                    !replay.Record(decision, current, true)) return null;
                return Pack(replay, current);
            });
        }

        // Retire the old generation before publishing the next. Forgetting must work after permission is withdrawn.
        internal bool Forget(SeedScope previous, long expectedThrough, long occurrence, long generation)
        {
            if (!previous.Valid || generation <= previous.Generation || occurrence <= 0) return false;
            var fresh = previous;
            fresh.Generation = generation;
            return Change(previous, fresh, old => {
                long issued;
                SeedReplay replay = Unpack(previous, old, out issued);
                if (replay == null || previous.Generation < highestGeneration || issued < highestIssue ||
                    replay.Through < highestThrough || replay.Through != expectedThrough ||
                    !replay.Forget(occurrence, generation)) return null;
                return Pack(replay, fresh, issued);
            }, Write.Withdraw);
        }
    }
}
#endif
