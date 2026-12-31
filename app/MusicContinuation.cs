#if !CROSS
using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace DesktopNeon
{
    // One optional, private draft. It has no access to tools, chat history or Seed preferences.
    internal sealed class MusicContinuation
    {
        internal sealed class Search
        {
            internal string Site, Browser, Query;
            internal int Option, Tried;
            internal long Started;
            internal string Topic
            {
                get
                {
                    if (Option == 0) return Tried == 0 ? Query : null;
                    string suffix = Hands.MusicSuffix(Option);
                    if (suffix == null || (Tried & ~3) != 0 || (Tried & Option) == 0 ||
                        !Query.EndsWith(suffix, StringComparison.Ordinal)) return null;
                    return Query.Substring(0, Query.Length - suffix.Length);
                }
            }
            internal Guid Attempt, Session;

            internal bool Valid()
            {
                return !string.IsNullOrWhiteSpace(Query) &&
                    Query.Length <= 256 && !Regex.IsMatch(Query, @"[\p{Cc}]") && CanResume(Site, Query) &&
                    !string.IsNullOrWhiteSpace(Topic) &&
                    (string.IsNullOrEmpty(Browser) || Hands.BrowserName(Browser) == Browser) &&
                    Attempt != Guid.Empty && Session != Guid.Empty && Started > 0;
            }

            internal byte[] Encode()
            {
                using (var stream = new MemoryStream())
                using (var writer = new BinaryWriter(stream))
                {
                    writer.Write(Option == 0 ? 1 : 2);
                    writer.Write(Attempt.ToByteArray());
                    writer.Write(Session.ToByteArray());
                    writer.Write(Started);
                    writer.Write(Site);
                    writer.Write(Browser ?? "");
                    writer.Write(Query);
                    if (Option != 0)
                    {
                        writer.Write((byte)Option);
                        writer.Write((byte)Tried);
                    }
                    return stream.ToArray();
                }
            }

            internal static Search Decode(byte[] bytes)
            {
                try { return Read(bytes); }
                catch (IOException) { return null; }
                catch (FormatException) { return null; }
                catch (ArgumentException) { return null; }
            }

            private static Search Read(byte[] bytes)
            {
                if (bytes == null || bytes.Length < 47 || bytes.Length > 2048) return null;
                using (var reader = new BinaryReader(new MemoryStream(bytes), new UTF8Encoding(false, true)))
                {
                    int version = reader.ReadInt32();
                    if (version != 1 && version != 2) return null;
                    Search result = new Search {
                        Attempt = new Guid(reader.ReadBytes(16)), Session = new Guid(reader.ReadBytes(16)),
                        Started = reader.ReadInt64(), Site = reader.ReadString(),
                        Browser = reader.ReadString(), Query = reader.ReadString()
                    };
                    if (version == 2)
                    {
                        result.Option = reader.ReadByte();
                        result.Tried = reader.ReadByte();
                        if (result.Option == 0) return null;
                    }
                    return result.Valid() && reader.BaseStream.Position == bytes.Length ? result : null;
                }
            }
        }

        // Only a routed music search can start a draft. Search-only sites
        // also carry unrelated requests such as tracking issues or a watch band.
        internal static bool CanResume(string site, string query)
        {
            return Hands.SearchLabel(site) != null && (Hands.HasMusicPlayer(site) || MusicWords(query));
        }

        internal static bool MusicWords(string query)
        {
            return Regex.IsMatch(query ?? "", @"\b(?:music|songs?|tunes?|albums?|playlists?)\b",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        }

        private readonly SeedFile file;
        private readonly Guid session;
        private Guid offered;
        private bool checkedStartup;
        private DateTime askedAt;
        private int askedTurn;
        private static readonly byte[] Empty = { 0 };

        internal MusicContinuation(string path, Guid session)
        {
            this.session = session;
            file = new SeedFile(path);
        }

        internal Guid CurrentAttempt()
        {
            byte[] data;
            if (!file.TryRead(out data)) return Guid.Empty;
            var item = Search.Decode(data);
            return item == null ? Guid.Empty : item.Attempt;
        }

        internal Guid Begin(string site, string browser, string query, DateTime now, Guid? expected = null)
        {
            return BeginSearch(site, browser, query, now, 0, 0, expected);
        }

        internal Guid BeginSearch(string site, string browser, string query, DateTime now, int option, int tried,
            Guid? expected = null)
        {
            var search = new Search {
                Site = site, Browser = Hands.BrowserName(browser), Query = query, Option = option, Tried = tried,
                Started = now.Ticks, Attempt = Guid.NewGuid(), Session = session
            };
            lock (this)
            {
                offered = Guid.Empty;
                return search.Valid() && file.Change(old => {
                    if (expected.HasValue)
                    {
                        var current = Search.Decode(old);
                        if ((current == null ? Guid.Empty : current.Attempt) != expected.Value) return null;
                    }
                    return search.Encode();
                }) ? search.Attempt : Guid.Empty;
            }
        }

        // A late completion must not clear the next attempt.
        internal bool Finish(Guid attempt)
        {
            if (attempt == Guid.Empty) return false;
            return file.Change(old => {
                var search = Search.Decode(old);
                return search != null && search.Attempt == attempt ? Empty : null;
            });
        }

        internal void Clear()
        {
            lock (this)
            {
                offered = Guid.Empty;
                byte[] bytes;
                if (file.TryRead(out bytes) && bytes != null && bytes.Length > 1)
                    file.Change(old => old != null && old.Length > 1 ? Empty : null);
            }
        }

        internal void Interrupt() { lock (this) offered = Guid.Empty; }

        private static bool Fresh(Search item, DateTime now)
        {
            return now.Ticks >= item.Started && now.Ticks - item.Started <= TimeSpan.FromHours(24).Ticks;
        }

        internal string Offer(int ticket, DateTime now)
        {
            lock (this)
            {
                if (checkedStartup) return null;
                checkedStartup = true;
                byte[] data;
                if (!file.TryRead(out data)) return null;
                Search item = Search.Decode(data);
                if (item == null || item.Session == session) return null;
                if (!Fresh(item, now)) { Finish(item.Attempt); return null; }
                askedAt = now;
                askedTurn = ticket;
                offered = item.Attempt;
                return "I didn't confirm playback last time. Should I continue your " +
                    Hands.SearchLabel(item.Site) + " search" +
                    (string.IsNullOrEmpty(item.Browser) ? "" : " in " + item.Browser) + "?";
            }
        }

        // The next turn can accept a single offer. A new task always goes back to normal routing.
        internal bool Turn(int ticket, string text, DateTime now, out Search resume, out string reply,
            bool question = false, Func<bool> allowed = null)
        {
            resume = null;
            reply = null;
            lock (this)
            {
                const RegexOptions ignore = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
                Guid previous = offered;
                offered = Guid.Empty;
                if (previous != Guid.Empty)
                {
                    if (ticket != askedTurn + 1 || now < askedAt || now - askedAt > Hands.PushWindow) return false;
                    bool decline = Regex.IsMatch(text, @"^(?:no|nah|no thanks|no thank you|nope|cancel(?: that| it| the search)?|never ?mind|forget (?:it|that)|leave it|stop)$", ignore);
                    bool accept = Regex.IsMatch(text, @"^(?:yes|yeah|yep|sure|go ahead|resume it|continue)(?: please)?$", ignore);
                    // A question consumes only this offer. It cannot dismiss or
                    // reopen the saved search, even if a stray yes follows it.
                    if (question && (accept || decline))
                    {
                        reply = "I've left the search closed. You can ask me to search again.";
                        return true;
                    }
                    if (decline)
                    {
                        reply = Finish(previous) ? "I'll leave that search closed." :
                            "I left it closed, but I couldn't dismiss the saved search.";
                        return true;
                    }
                    if (accept)
                    {
                        Search accepted = null;
                        bool claimed = file.Change(old => {
                                var current = Search.Decode(old);
                                if (current == null || current.Session == session || current.Attempt != previous || !Fresh(current, now))
                                    return null;
                                // Opening the sealed draft can wait behind another writer.
                                // The original private turn must still own this answer.
                                if (allowed != null && !allowed()) return null;
                                accepted = current;
                                return Empty;
                            });
                        if (claimed && (allowed == null || allowed())) resume = accepted;
                        else reply = "That offer expired. Which search do you want?";
                        return true;
                    }
                }
                return false;
            }
        }
    }
}
#endif
