using System;
using System.IO;
using System.Text.RegularExpressions;

namespace DesktopNeon
{
    internal sealed partial class Companion
    {
#if !CROSS
        private readonly Guid musicSession = Guid.NewGuid();
        private MusicContinuation savedMusic;
        private string savedMusicPath;
        private bool startupMusicChecked;
        private int musicOfferTurn = -1;
        private int musicOfferGeneration;
        private readonly object resumeGate = new object();

        private bool MusicPrivate()
        {
            return !quitting && !Brain.OnAir && !StreamSafe.On && !Computer.Streaming && !CallModeOn &&
                remoteJobPhone == null && Security.Holding == null;
        }

        // Bind the first question, any spelling turn and the answer to the
        // same private session. Do not capture the transcript in this guard.
        private Func<bool> SearchTurnGuard(int ticket, DateTime started)
        {
            int epoch = musicEpoch, generation = SkillsExamples.Generation;
            string owner = SkillsPaths.Data;
            return delegate {
                DateTime current = SimTime.UtcNow;
                return ticket != escAsk && epoch == musicEpoch && generation == SkillsExamples.Generation &&
                    !string.IsNullOrEmpty(owner) && owner == SkillsPaths.Data && MusicPrivate() &&
                    current >= started && current - started <= Hands.PushWindow &&
                    RemoteAskerFor(asking, false) == null;
            };
        }

        // The normal reply can invite a decision. Only the user's next
        // complete answer to an actual question can finish the saved attempt.
        private const string SearchHint =
            "Answer naturally. Ignore the previous music search unless the latest message drops it. First identify the object: ending another task, changing playback, a local file job, a question, negation or keeping results needs an ordinary reply. Only when abandoning the current web search or generally done with it, ask one question, without acting." +
            "\nIndependent examples:" +
            "\nUser: Drop the painting job." +
            "\nAssistant: Which painting?" +
            "\nUser: I am finished here." +
            "\nAssistant: Should I stop the music search?" +
            "\nUser: Cancel the backup, keep finding tracks." +
            "\nAssistant: Which backup?" +
            "\nUser: Forget finding those songs." +
            "\nAssistant: Should I stop the music search?" +
            "\nUser: Nice weather." +
            "\nAssistant: Are you heading out?";

        private sealed class SearchQuestion
        {
            internal int Ticket;
            internal Guid Attempt;
            internal MusicContinuation Owner;
            internal Func<bool> Current;
            internal bool Shown, Voice;
        }
        private SearchQuestion searchQuestion;

        private bool SameSearch(SearchQuestion check)
        {
            return check.Current() && musicOfferTurn < 0 && !Hands.Finder.Busy && job == null &&
                check.Attempt == musicFocus.UnansweredSearch(check.Ticket, SimTime.UtcNow) &&
                check.Owner == CurrentSearch() && check.Owner.CurrentAttempt() == check.Attempt;
        }

        private string SearchAdvice(int ticket, string text, bool voice)
        {
            lock (musicFocus)
            {
                DateTime now = SimTime.UtcNow;
                Guid attempt = musicFocus.UnansweredSearch(ticket, now);
                if (attempt == Guid.Empty || ticket != asking || escAsk == ticket - 1 ||
                    !MusicPrivate() || Security.FromMod(text) || MusicFocus.Question(text) ||
                    RemoteAskerFor(ticket, false) != null) return null;
                var owner = CurrentSearch();
                if (owner == null) return null;
                var check = new SearchQuestion { Ticket = ticket, Attempt = attempt, Owner = owner,
                    Voice = voice, Current = SearchTurnGuard(ticket, now) };
                if (!SameSearch(check)) return null;
                searchQuestion = check;
                return SearchHint;
            }
        }

        private static bool StopQuestion(string said)
        {
            return Regex.IsMatch((said ?? "").Trim(),
                @"\A(?:should I|shall I|do you want me to|want me to) (?:stop|cancel) (?:the|that|this) (?:music|song) search\?\z",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        }

        private bool AskedAboutSearch(int ticket, string said, bool voice)
        {
            lock (musicFocus)
            {
                var check = searchQuestion;
                if (check == null || ticket != asking || ticket != check.Ticket) return false;
                if (check.Shown || check.Voice != voice)
                {
                    searchQuestion = null;
                    return false;
                }
                // Don't let a quotation, another question or a later bubble borrow a yes.
                check.Shown = StopQuestion(said) && SameSearch(check);
                if (!check.Shown) searchQuestion = null;
                return check.Shown;
            }
        }

        // General tool approval accepts some prefixes. Here "good, find
        // another song" must reach the normal caller with all its words.
        private static int SearchDecision(string text)
        {
            if (MusicFocus.Question(text)) return 0;
            string answer = (text ?? "").Trim().TrimEnd(' ', '.', '!', ',').Replace('’', '\'');
            const RegexOptions ignore =
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
            if (Regex.IsMatch(answer,
                @"\A(?:yes+|yeah|yea|yep|yup|sure|ok(?:ay)?|good|sounds good|go ahead|do it|absolutely|correct|that's right|stop (?:it|the (?:music|song) search))(?:[ ,]+(?:please|thanks|thank you))?\z", ignore)) return 1;
            return Regex.IsMatch(answer,
                @"\A(?:no+|nah|nope|don't|do not)(?:[ ,]+(?:please|thanks|thank you))?\z", ignore) ? -1 : 0;
        }

        private string AnswerSearch(int ticket, ref string text, ref bool followingSearch)
        {
            var check = searchQuestion;
            if (check == null || ticket <= check.Ticket) return null;
            searchQuestion = null;
            if (!check.Shown || ticket != check.Ticket + 1 || ticket != asking || ticket == escAsk ||
                Security.FromMod(text)) return null;
            int decision = SearchDecision(text);
            if (!SameSearch(check)) return null;
            if (decision == 0)
            {
                followingSearch = !MusicFocus.Question(text);
                // Acknowledgement before a new music request is a lead-in.
                // No permission to infer a destination for other commands.
                if (followingSearch)
                {
                    Match lead = Regex.Match(text, @"\A([^,.!]+)[,.!]\s+(?:now )?(?=(?:find|search for|look up) (?:me )?" +
                        @"(?:another|a different|one more) (?:track|song|tune)\b)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
                    if (lead.Success && SearchDecision(lead.Groups[1].Value) == 1) text = text.Substring(lead.Length);
                }
                return null;
            }
            if (decision < 0) return "I'll leave the search open.";
            bool cleared = check.Owner.Finish(check.Attempt);
            ResetMusicCommands();
            return cleared ? "I'll stop looking." : "I couldn't dismiss that saved search.";
        }

        // Keep the draft in this profile's active side. No query goes into the shared chooser.
        private MusicContinuation CurrentSearch()
        {
#if MUSIC_TRIAL
            if (testing && musicTest != null) return savedMusic;
#endif
            if (testing || string.IsNullOrEmpty(Brain.MemoriesPath)) return null;
            string folder = Path.GetDirectoryName(Brain.MemoriesPath);
            if (string.IsNullOrEmpty(folder) || !Path.IsPathRooted(folder)) return null;
            string path = Path.Combine(folder, "music-resume.dat");
            lock (resumeGate)
            {
                if (savedMusic == null || savedMusicPath != path)
                {
                    if (savedMusic != null) savedMusic.Interrupt();
                    savedMusic = new MusicContinuation(path, musicSession);
                    savedMusicPath = path;
                }
                return savedMusic;
            }
        }

        private void CheckMusicOffer(long quiet)
        {
            if (musicOfferTurn >= 0 && (musicOfferTurn != asking || escAsk == musicOfferTurn || !MusicPrivate()))
            {
                if (savedMusic != null) savedMusic.Interrupt();
                musicOfferTurn = -1;
            }
            if (startupMusicChecked || !greetTried || newsPending || !MusicPrivate() || NewsBusy(quiet) ||
                speech != null || talkState != TalkState.Off || LineBusy || conversing || !string.IsNullOrEmpty(Probes.PendingKey)) return;
            string line = StartupMusicLine();
            if (line == null) return;
            heard = "music search";
            box.Prompt = "> sys: ";
            Answer(musicOfferTurn, line, TalkState.Talking);
        }

        private string StartupMusicLine()
        {
            if (startupMusicChecked || !MusicPrivate()) return null;
            startupMusicChecked = true;
            MusicContinuation previous = CurrentSearch();
            if (previous == null) return null;
            int ticket = asking;
            string line = previous.Offer(ticket + 1, SimTime.UtcNow);
            if (line == null) return null;
            if (asking != ticket || !MusicPrivate() || previous != CurrentSearch())
            {
                previous.Interrupt();
                return null;
            }
            musicOfferGeneration = SkillsExamples.Generation;
            musicOfferTurn = ++asking;
            return line;
        }

        // A private carry-over goes only to the named search endpoint. Never
        // translate it to a mouse task, bookmark or default engine.
        private void PinSearch(int ticket, ToolArguments args, Func<bool> allowed)
        {
            string site = args.Site, query = args.Search, browser = args.Browser;
            args.SiteRetry = true;
            args.ResumeAllowed = () => ticket == asking && allowed() && args.Site == site &&
                args.Search == query && args.Browser == browser;
        }

        private void ForgetMusicSearch()
        {
            MusicContinuation previous = CurrentSearch();
            if (previous != null) previous.Clear();
            musicOfferTurn = -1;
        }

        private Guid SaveMusicAttempt(int ticket, string tool, ToolArguments args, out MusicContinuation owner)
        {
            owner = null;
            if ((tool != "open_website" && tool != "play_music") || args == null || args.FromFriend || args.Current != null ||
                ticket != asking || ticket == escAsk || !MusicPrivate() || RemoteAskerFor(ticket, false) != null) return Guid.Empty;
            if (tool == "play_music")
            {
                owner = CurrentSearch();
                return owner == null ? Guid.Empty : owner.CurrentAttempt();
            }
            int option, tried;
            // Pinning an endpoint does not make a general query a music draft.
            if (args.SessionSearch || !musicFocus.SearchProgress(ticket, args.Search, out option, out tried) ||
                !MusicContinuation.CanResume(args.Site, args.Search) ||
                (!MusicFocus.IsMusic(args.Search) && args.ResumeAllowed == null)) return Guid.Empty;
            owner = CurrentSearch();
            if (owner == null || args.ResumeAllowed != null && !args.ResumeAllowed()) return Guid.Empty;
            Guid attempt = owner.BeginSearch(args.Site, args.Browser, args.Search, SimTime.UtcNow, option, tried);
            return AttachMusicSearch(owner, ticket, args.SearchProfile, attempt);
        }

        private Guid AttachMusicSearch(MusicContinuation owner, int ticket, string profile, Guid attempt)
        {
            if (attempt == Guid.Empty) return attempt;
            // Saving can wait for another writer. Expose the ID to the next
            // turn before dispatch, even if the site has not yet answered.
            lock (musicFocus)
            {
                if (CurrentMusic(ticket) && MusicPrivate() && owner == CurrentSearch() &&
                    musicFocus.BindSearch(ticket, profile, attempt, SimTime.UtcNow)) return attempt;
            }
            owner.Finish(attempt);
            return Guid.Empty;
        }
#endif

        private bool RouteLocalMusic(int ticket, string text, DateTime now, bool playlist,
            out string tool, out ToolArguments args, out string question)
        {
#if !CROSS
            if (musicOfferTurn >= 0)
            {
                int offer = musicOfferTurn, generation = musicOfferGeneration;
                Func<bool> guard = SearchTurnGuard(ticket, now);
                Func<bool> allowed = () => ticket == asking && generation == SkillsExamples.Generation && guard();
                musicOfferTurn = -1;
                MusicContinuation previous = CurrentSearch();
                if (previous != null && MusicPrivate() && !Security.FromMod(text) &&
                    RemoteAskerFor(ticket, false) == null && ticket == offer + 1 && ticket == asking &&
                    ticket != escAsk && escAsk != offer && generation == SkillsExamples.Generation)
                {
                    MusicContinuation.Search search;
                    string answer = Hands.Asked(text);
                    string command = MusicFocus.CommandText(text);
                    if (MusicFocus.SearchStop(command, false))
                        answer = MusicFocus.SearchStop(command, Hands.Finder.Busy) ? "cancel" : "";
                    else if (MusicFocus.Cancelled(command)) answer = "cancel";
                    if (previous.Turn(ticket, answer, now, out search, out question, MusicFocus.Question(text), allowed))
                    {
                        tool = null;
                        args = null;
                        if (search != null)
                        {
                            tool = "open_website";
                            args = new ToolArguments { Site = search.Site, Browser = search.Browser.ToLowerInvariant(),
                                Search = search.Query, Asked = text, SiteRetry = true };
                            PinSearch(ticket, args, () => allowed() && previous == CurrentSearch());
                            musicFocus.ResumeSearch(ticket, args, search);
                        }
                        return true;
                    }
                }
                else if (previous != null) previous.Interrupt();
            }
#endif
            lock (musicFocus)
            {
                bool followingSearch = false;
#if !CROSS
                string profile = musicFocus.PrivateProfile;
                if (profile != null && (profile != SkillsPaths.Data || musicFocus.DraftExpired || !MusicPrivate() ||
                    Security.FromMod(text) || RemoteAskerFor(ticket, false) != null))
                {
                    ResetMusicCommands(true);
                    profile = null;
                }
                question = AnswerSearch(ticket, ref text, ref followingSearch);
                if (question != null)
                {
                    tool = null;
                    args = null;
                    return true;
                }
                Guid stopping;
                if (ticket == asking && ticket != escAsk && musicFocus.SearchToStop(ticket, now, out stopping) &&
                    MusicPrivate() && !Security.FromMod(text) && RemoteAskerFor(ticket, false) == null &&
                    MusicFocus.SearchStop(MusicFocus.CommandText(text), Hands.Finder.Busy))
                {
                    tool = null;
                    args = null;
                    if (MusicFocus.Question(text))
                        question = "I've left the search alone.";
                    else
                    {
                        MusicContinuation owner = CurrentSearch();
                        bool cleared = stopping == Guid.Empty || owner != null && owner.Finish(stopping);
                        question = cleared ? "I'll stop looking." : "I've stopped looking, but couldn't dismiss that saved search.";
                    }
                    // A question interrupts pending input without withdrawing
                    // the saved search. A later answer cannot revive this turn.
                    ResetMusicCommands();
                    return true;
                }
                Guid finished;
                if (ticket == asking && ticket != escAsk && escAsk != ticket - 1 && MusicPrivate() &&
                    !Security.FromMod(text) && RemoteAskerFor(ticket, false) == null &&
                    musicFocus.PlaybackReply(ticket, text, now, SkillsPaths.Data, out finished, out question))
                {
                    tool = null;
                    args = null;
                    if (finished != Guid.Empty)
                    {
                        MusicContinuation owner = CurrentSearch();
                        if (owner != null && ticket == asking && MusicPrivate()) owner.Finish(finished);
                    }
                    return true;
                }
#endif
                Func<bool> keepSearch = null;
#if !CROSS
                if (ticket == asking && ticket != escAsk && MusicPrivate() && !Security.FromMod(text) &&
                    RemoteAskerFor(ticket, false) == null)
                    keepSearch = SearchTurnGuard(ticket, now);
                Guid rejected;
                if (profile != null && escAsk != ticket - 1 && musicFocus.WrongSite(ticket, text, now, keepSearch, out rejected))
                {
                    MusicContinuation owner = CurrentSearch();
                    bool cleared = owner != null && keepSearch() && owner.Finish(rejected);
                    tool = null;
                    args = null;
                    if (!cleared) musicFocus.DropSiteQuestion();
                    question = cleared ? "Which site should I search instead? You can say its name or spell it." :
                        "I couldn't dismiss that saved search. Please tell me the full request again.";
                }
                else
#endif
                if (!musicFocus.Route(ticket, text, now, playlist, out tool, out args, out question, keepSearch, followingSearch)) return false;
#if !CROSS
                if (tool == "open_website" && args != null && args.SiteRetry && args.PrivateSearchAllowed != null)
                    PinSearch(ticket, args, args.PrivateSearchAllowed);
                // The user can start streaming while a request waits in the queue.
                if (profile != null && args != null && (tool == "open_website" || tool == "play_music"))
                {
                    int epoch = musicEpoch;
                    Func<bool> held = args.PrivateSearchAllowed;
                    args.PrivateSearchAllowed = () => (held == null || held()) && epoch == musicEpoch && profile == SkillsPaths.Data &&
                        MusicPrivate() && RemoteAskerFor(asking, false) == null;
                }
#endif
                // A new local request supersedes the old shortcut even when we need
                // clarification or permission before we can dispatch the new one.
                if (ticket == asking)
                {
                    againTool = null;
                    againArgs = null;
                    againMusic = againFailed = false;
                }
                Brain.Log("command", -1, question != null ? "Waiting for clarification." : "Local request selected " + tool + ".");
                return true;
            }
        }
    }
}
