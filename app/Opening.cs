using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using DesktopNeon.Choices;

namespace DesktopNeon
{
    // Opening what they named when it isn't what she first took it for: an app that isn't installed may be a website, and
    // "do it" soon after a failed opening tries the other way.
    internal sealed partial class Companion
    {
        private readonly MusicFocus musicFocus = new MusicFocus();
        private volatile int musicEpoch;

#if !CROSS
        private int windowInputs;

        // Attach the right to ask only to a direct local shortcut. A tool
        // supplied by a model, mod or call cannot create a pending choice.
        private void OfferWindowSwitch(int ticket, string text, string tool, ToolArguments args)
        {
            if (tool != "app_window" || args == null || args.Action != "switch_to" || args.FromFriend ||
                ticket != asking || ticket == escAsk || !MusicPrivate() || !Security.On(Security.Windows) ||
                Security.FromMod(text) || RemoteAskerFor(ticket, false) != null) return;
            Func<bool> sameSession = SearchTurnGuard(ticket, SimTime.UtcNow);
            int input = windowInputs;
            // Before the shortcut is queued. Its Windows snapshot can block.
            musicFocus.StartSwitch(ticket);
            args.SwitchOffer = new Hands.SwitchQuestion(ticket, turn =>
                turn == asking && turn != escAsk && windowInputs - input == turn - ticket &&
                sameSession() && Security.On(Security.Windows));
        }
#endif

        private void CancelMusic(string input)
        {
            string answer = MusicFocus.CommandText(input);
            if (!MusicFocus.Cancelled(answer)) return;
#if !CROSS
            // Check who requested the stop before a named withdrawal reaches the file finder.
            if (MusicFocus.SearchStop(answer, false)) return;
            lock (musicFocus)
            {
                Guid attempt;
                if (!MusicFocus.Question(input) && musicOfferTurn < 0 && MusicPrivate() &&
                    !Security.FromMod(input) && RemoteAskerFor(asking, false) == null &&
                    musicFocus.SearchToStop(asking, SimTime.UtcNow, out attempt) && attempt != Guid.Empty)
                {
                    MusicContinuation owner = CurrentSearch();
                    if (owner != null) owner.Finish(attempt);
                }
            }
#endif
            ResetMusicCommands();
        }

        private void ResetMusicCommands(bool leavingProfile = false)
        {
            lock (musicFocus)
            {
                musicEpoch++;
#if !CROSS
                searchQuestion = null;
#endif
                musicFocus.Clear(leavingProfile);
                // The general "again" shortcut also remembers a search before it finishes.
                if (againMusic || againTool == "play_music")
                {
                    againTool = null;
                    againArgs = null;
                    againMusic = againFailed = false;
                }
            }
        }

        // Both shortcut paths can wait behind another turn before they reach the tool.
        private string DispatchMusic(int ticket, string tool, ToolArguments args)
        {
            if (ticket != asking || ticket == escAsk || !musicFocus.Claim(ticket, args)) return "";
            if (args.ResumeAllowed != null && !args.ResumeAllowed()) return "";
            return DoTool(tool, args, ticket, musicCommand: true);
        }

        private bool CurrentMusic(int ticket)
        {
            return ticket == asking && ticket != escAsk && musicFocus.Routed(ticket);
        }

        // Only the local speaker's current turn may supply evidence. Keep the last destination
        // available for an explicit return after a detour, but stop inferring it on a topic change.
        private sealed class MusicFocus
        {
#if MUSIC_TRIAL
            internal MusicReplay Fixture;
            internal SeedOutcome SkipEvidence { get { return skipResult; } }
            internal SeedOutcome PlaybackEvidence { get { return selectionOutcome; } }
#endif
            private int turn = -1, routed = -1, angle;
            private ToolArguments offered;
            private bool resultSeen;
            private SeedOutcome skipResult;
            private int triedAngles;
            private string site, browser, subject;
            private string failedSite, failedQuery, failedBrowser;
            private string lastSearchSite, lastSearchBrowser;
            private DateTime lastSearchAt;
            private int lastSearchTurn = -1;
            private string pendingTopic, pendingSite, pendingBrowser;
            private bool pendingPlay;
            private Func<bool> pendingAlternative;
            private sealed class SiteQuestion
            {
                internal string Query, Browser, TabSite;
                internal int Turn;
                internal DateTime At;
                internal bool Spelling, Correcting, NewTab, SessionSearch;
#if !CROSS
                internal string ReturningTopic, ReturnSite, OtherSite;
                internal Hands.SwitchedPage MusicPage;
                internal Websites.SearchExample Example;
                internal SiteLessons.Entry SearchDraft;
                internal string ResultChoice, ResultWords;
                internal Job.ResultVisit Visit;
                internal string Prompt;
                internal bool PromptShown;
                internal string[] Candidates;
                internal int[] BrowserTasks;
                internal int Option, Tried, ReturningTask;
#endif
                internal Func<bool> Current;
            }
            private SiteQuestion unclearSite;
            private int selectionTurn = -1;
            private object approval;
            private DateTime approvalAt;
            private DateTime selectionAt;
            private string selectionBrowser, selectionChoice, selectionWords;
            private bool selectionRetry, selectionLesson;
            private string lessonDestination, lessonProfile, priorDestination, priorProfile;
            private string selectionSite, selectionAction;
#if !CROSS
            private bool ReturnSearch(int ticket, DateTime now, string said, string returnSite, string app, bool newTab,
                Func<bool> keepSearch, out string tool, out ToolArguments args, out string question,
                string fresh = null, int selected = 0)
            {
                tool = question = null;
                args = null;
                routed = ticket;
                if (Question(said) || keepSearch == null || !keepSearch() ||
                    DraftExpired || (PrivateProfile != null && PrivateProfile != SkillsPaths.Data) ||
                    (PrivateProfile == null && fresh == null))
                {
                    question = "What should I search for on that site?";
                    return true;
                }
                var tasks = recentSearches.FindAll(s => s.Site == returnSite);
                var earlier = selected != 0 ? tasks.Find(s => s.Id == selected) :
                    app == null ? null : tasks.Find(s => OnRoute(s, returnSite, app));
                // After losing one of two tasks, do not move the surviving
                // topic into the former browser just because it is now alone.
                if (selected == 0 && earlier == null && tasks.Count == 1 &&
                    (app == null || !tasks[0].SharedSite)) earlier = tasks[0];
                if (earlier == null && selected == 0 && tasks.Count > 1 && (fresh == null || app == null))
                {
                    // The browser can identify the source task, the new
                    // destination, or both. Keep an explicit destination.
                    unclearSite = new SiteQuestion { Turn = ticket, At = now, Current = keepSearch,
                        ReturnSite = returnSite, Browser = app, NewTab = newTab, Query = fresh,
                        BrowserTasks = tasks.ConvertAll(s => s.Id).ToArray() };
                    question = "Which search do you mean, " + string.Join(" or ",
                        tasks.ConvertAll(s => Hands.BrowserName(s.Browser) ?? "the default browser").ToArray()) + "?";
                    return true;
                }
                if ((selected != 0 && earlier == null) || (fresh == null && (earlier == null || earlier.Topic == null)))
                {
                    question = "What should I search for on that site?";
                    return true;
                }
                ResetSearch();
                string next = fresh;
                if (fresh == null)
                {
                    triedAngles = earlier.Tried;
                    next = Alternative(earlier.Topic, earlier.Page, SeedFollowUp.More);
                    if (next == null)
                    {
                        question = "I've tried both searches there. What should I search for instead?";
                        return true;
                    }
                    returningTopic = earlier.Topic;
                    returningTask = earlier.Id;
                }
                tool = "open_website";
                offered = args = new ToolArguments { Site = returnSite, Browser = app ?? (earlier == null ? null : earlier.Browser),
                    Search = next, Asked = said, SiteRetry = true, NewSearchTab = newTab,
                    SessionSearch = fresh != null && !MusicContinuation.MusicWords(fresh),
                    PrivateSearchAllowed = keepSearch };
                return true;
            }

            // A switch only supplies the destination. Never use a window
            // caption or the previous page's query as a search topic.
            private bool SearchAfterSwitch(int ticket, string said, string text, DateTime now,
                Hands.SwitchedPage page, SiteQuestion prompt, string browserName, bool freshTab, Func<bool> keepSearch,
                out string tool, out ToolArguments args, out string question)
            {
                tool = question = null;
                args = null;
                const RegexOptions ignore = RegexOptions.IgnoreCase;
                if (prompt != null)
                {
                    // Treat a short style answer as a search only in response
                    // to the exact private question that actually reached them.
                    if (!prompt.PromptShown) return false;
                    page = prompt.MusicPage;
                    freshTab |= prompt.NewTab;
                    string action, level;
                    bool spotify;
                    if (Hands.Loudness(text, out action, out level, out spotify)) return false;
                    string suggestion = Regex.Replace(text, @"^try ", "", ignore);
                    bool trying = suggestion != text;
                    // A topic fragment can include a style or artist. Do not
                    // turn a correction, instruction or retry into a title.
                    bool fragment = Regex.IsMatch(suggestion, @"^[\p{L}\d'’-]+(?: [\p{L}\d'’-]+){0,3}$", ignore) &&
                        !Regex.IsMatch(suggestion, @"^(?:i|you|he|she|we|they|is|was|what|how|why|when|where|can|please|yes|no|not|stop|play|open|switch|run|click|find|look|search|send|delete|cancel|turn|use|go|do|don['’]?t)\b", ignore) &&
                        !Regex.IsMatch(suggestion, @"\b(?:again|different|another|other|instead|same|this|that|next|previous)\b", ignore);
                    if (Hands.RepeatRequest(said, text, true) || SearchOrPlaylist(suggestion) != null ||
                        Hands.BrowserName(suggestion) != null || trying && (!fragment ||
                        Hands.Loudness(suggestion, out action, out level, out spotify)))
                    {
                        routed = ticket;
                        question = "Please tell me the site and what to search for.";
                        return true;
                    }
                    if (trying || fragment && Regex.IsMatch(text, @" (?:music|songs|tunes)$", ignore))
                        text = "search for " + suggestion;
                }
                string key = page == null ? null : page.SearchSite;
                string command = Regex.Replace(text, @"^search (?:there|here|on there|on (?:the )?same site) for ", "search for ", ignore);
                if (command == text)
                    command = Regex.Replace(command, @" (?:on there|on (?:the )?same site)$", "", ignore);
                string namedText = Regex.Replace(command, @"^search ([\w.]+) for ", "on $1 search for ", ignore);
                var named = Hands.SpokenSearch(namedText, browserName);
                var verb = Regex.Match(command, @"^(?:search for|look up|look for|find)(?: me)?[ ,]+(?:some )?(?<query>.+)$", ignore);
                string words = named != null ? named.Search : verb.Success ? verb.Groups["query"].Value.Trim() : command;
                bool more = MoreMusic(words, false);
                if (!more && !verb.Success && named == null) return false;
                // Unrelated local instructions keep their normal route.
                bool path = Files.PathIn(words) != null;
                bool local = path || FileFinder.Request("find " + words, false, false) != null ||
                    Regex.IsMatch(words, @"[\\/@:]|\.[\p{L}\d]{1,12}\b|\b(?:my|local|files?|folders?|documents?|passwords?|settings|playlist)\b", ignore);
                if (Question(said) || DeclinedSearch(said))
                {
                    routed = ticket;
                    question = "I left the page alone.";
                    return true;
                }
                if (named != null && named.Site != key && command == text) return false;
                if (local && command == text && named == null && browserName == null && !freshTab &&
                    (path || FileFinder.Request(command, false, false) != null ||
                    Regex.IsMatch(words, @"\b(?:my|the) playlist\b", ignore))) return false;
                routed = ticket;
                if (local || named != null && named.Site != key || words.Length > 180 ||
                    Regex.IsMatch(words, @"\b(?:then|using|via|instead|except)\b|\b(?:on|in|from|with) [\w.]+$|^(?:it|that|this|another one|something similar)$", ignore))
                {
                    question = "Which site and search words should I use?";
                    return true;
                }
                var source = page == null ? null : page.Source;
                if (source == null || keepSearch == null || !keepSearch() ||
                    (prompt == null ? !page.Current : !prompt.Current()) ||
                    !source.CurrentSwitch(SkillsPaths.Data, now) || !Security.On(Security.Mouse) ||
                    browserName != null && Hands.BrowserName(browserName) != Hands.BrowserName(source.Browser))
                {
                    question = "I couldn't verify the page after switching. Can you show me the right tab?";
                    return true;
                }
                if (key == null)
                {
                    if (freshTab || more || !Websites.SearchExample.SafeWords(words))
                    {
                        question = "I don't know this site's search yet. Please show me a specific search in the current tab.";
                        return true;
                    }
                    bool exists;
                    var card = SiteLessons.SearchMethod(source.SearchHost, out exists);
                    if (card != null)
                    {
                        var example = new Websites.SearchExample(source, words, card);
                        tool = "open_website";
                        offered = args = ExampleRequest(example, null, keepSearch);
                    }
                    else if (exists) question = "Please review the search card for this site in Apps and sites.";
                    else
                    {
                        question = Websites.SearchExample.Invite;
                        unclearSite = new SiteQuestion { Turn = ticket, At = now, Current = keepSearch, Prompt = question,
                            Example = new Websites.SearchExample(source, words) };
                    }
                    return true;
                }
                var prior = more ? recentSearches.Find(s => OnRoute(s, key, source.Browser)) : null;
                if (more && (prior == null || prior.Topic == null))
                {
                    question = "What music should I search for on " + Hands.SearchLabel(key) + "?";
                    if (prompt == null)
                        unclearSite = new SiteQuestion { Turn = ticket, At = now, Current = keepSearch, NewTab = freshTab,
                            MusicPage = page, Prompt = question };
                    return true;
                }
                ReturnSearch(ticket, now, said, key, source.Browser, freshTab, keepSearch,
                    out tool, out args, out question, more ? null : words, more ? prior.Id : 0);
                if (args != null) args.ExpectedSource = source;
                return true;
            }

            private static ToolArguments ExampleRequest(Websites.SearchExample example, string words, Func<bool> current)
            {
                return new ToolArguments {
                    Site = "current tab", Browser = example.Start.Browser, SiteRetry = true, SessionSearch = true,
                    SearchExample = example, ExampleWords = words, Search = words == null ? example.Goal : null,
                    PrivateSearchAllowed = () => current() && example.Current()
                };
            }

            private bool AnswerExample(SiteQuestion offer, int ticket, string said, string text, Func<bool> keepSearch,
                out string tool, out ToolArguments args, out string question)
            {
                tool = question = null;
                args = null;
                var example = offer.Example;
                var answer = Regex.Match(text, @"^(?:i (?:just )?searched for|my test search was) (.+)$", RegexOptions.IgnoreCase);
                bool yes = Regex.IsMatch(text, @"^(?:yes|yeah|yep|sure|go ahead|run (?:that|the|my original) search)(?:[, ]+(?:please|go ahead))?$",
                    RegexOptions.IgnoreCase);
                if (offer.SearchDraft != null)
                {
                    bool review = Regex.IsMatch(text, @"^(?:(?:yes|yeah|yep|sure|go ahead)(?:[, ]+(?:please|go ahead))?|(?:offer|make|create|draft) (?:the |a )?(?:search )?card)$", RegexOptions.IgnoreCase);
                    if (!review && !yes && !DeclinedSearch(said)) return false;
                    routed = ticket;
                    // The card decision isn't a new destination. Carry the
                    // original fingerprint and deadline through this reply.
                    if (sourceTurn == ticket - 1 && nextSource != null) sourceTurn = ticket;
                    else detachedTurn = ticket + 1;
                    if (!review || !offer.PromptShown || Question(said) || DeclinedSearch(said) ||
                        !offer.Current() || keepSearch == null || !keepSearch())
                        question = "I didn't create a search card.";
                    else question = SiteLessons.OfferSearch(offer.SearchDraft, SimTime.UtcNow) ?
                        "Open Apps and sites in Blueprints to review the draft. Save it, then enable it separately." :
                        "I couldn't prepare that draft. Check Apps and sites for an earlier example.";
                    return true;
                }
                if (!yes && !answer.Success && !Regex.IsMatch(text, @"^(?:no|nope|nah|not now|skip it|leave it)$", RegexOptions.IgnoreCase))
                    return false;
                bool checking = offer.Prompt == Websites.SearchExample.Invite;
                string words = answer.Groups[1].Value;
                routed = ticket;
                if (!offer.PromptShown || (checking ? !answer.Success : !yes) || Question(said) || DeclinedSearch(said) ||
                    checking && !Websites.SearchExample.SafeWords(words) || !example.Current() ||
                    keepSearch == null || !keepSearch() || !offer.Current())
                {
                    question = "I left the page alone.";
                    return true;
                }
                tool = "open_website";
                offered = args = ExampleRequest(example, checking ? words : null, () => keepSearch() && offer.Current());
                return true;
            }

            private Websites.SelectionSource nextSource;

            // The shared memory sees only opaque IDs for delivered work. Private
            // words, the selected browser and spent alternatives stay with this
            // conversation. An old result never supplies permission to click.
            private sealed class RecentSearch
            {
                internal string Site, Browser, Topic;
                internal int Id, Tried;
                internal bool SharedSite;
                internal SeedOutcome Page;
            }

            private readonly List<RecentSearch> recentSearches = new List<RecentSearch>();
            private SeedMemory searchMemory;
            private int searchNumber;
            private string returningTopic;
            private int returningTask;

            // Browser names are catalogue choices. An unnamed browser is its
            // own route, never a wildcard for every window on this site.
            private static bool OnRoute(RecentSearch prior, string destination, string app)
            {
                return prior.Site == destination && string.Equals(prior.Browser, app, StringComparison.OrdinalIgnoreCase);
            }

            private void ForgetSearches()
            {
                if (searchMemory != null) searchMemory.Clear();
                searchMemory = null;
                recentSearches.Clear();
                returningTask = 0;
                returningTopic = null;
                searchNumber = 0;
            }

            private void TrimSearches(DateTime now)
            {
                if (searchMemory == null) return;
                int[] live = searchMemory.Cues(1, now.Ticks, Origin.Witnessed, true, false);
                recentSearches.RemoveAll(s => Array.IndexOf(live, s.Id) < 0);
                if (recentSearches.Count == 0) ForgetSearches();
            }

            // Sent to the browser and observed in a tab are different outcomes.
            // This evidence describes the search page only, never playback.
            private static SeedOutcome SearchPage(ToolArguments args)
            {
                if (args.OpenedPage == null || !args.OpenedPage.IsAbsoluteUri || args.SearchWindow == IntPtr.Zero ||
                    string.IsNullOrWhiteSpace(args.SearchTab) || string.IsNullOrEmpty(args.SearchDestination) ||
                    args.SearchDestination != Hands.SearchKey(args.Site) ||
                    !Websites.SearchMatches(args.SearchDestination, args.Search, args.OpenedPage.AbsoluteUri))
                    return SeedOutcome.Delivered;
                return SeedOutcome.Confirmed;
            }

            private void RememberSearch(DateTime now, SeedOutcome page, string destination, string app, string topic, bool shared)
            {
                // A new search outside music needs the route only. Never retain
                // its query, use it for a variation or offer it after restart.
                if (string.IsNullOrEmpty(destination) || PrivateProfile != SkillsPaths.Data ||
                    draftGeneration != SkillsExamples.Generation || topic != null &&
                    (topic.Length > 180 || !IsMusic(topic) || !MusicContinuation.CanResume(destination, topic))) return;
                TrimSearches(now);
                if (searchMemory == null) searchMemory = new SeedMemory(1, 1, 1, 1, 1);
                int id = ++searchNumber;
                if (!searchMemory.Remember(1, 1, 1, 1, 1, id, id, Origin.Witnessed, 0,
                    true, false, now.Ticks, now.AddMinutes(4).Ticks)) return;
                foreach (var task in recentSearches)
                    if (task.Site == destination) shared = task.SharedSite = true;
                if (recentSearches.Count == 4) recentSearches.RemoveAt(0);
                recentSearches.Add(new RecentSearch { Id = id, Site = destination, Browser = app, SharedSite = shared,
                    Topic = topic, Tried = topic == null ? 0 : triedAngles, Page = page });
            }
            private sealed class MusicChoice
            {
                internal string Site, Profile;
                internal Guid Attempt;
            }
            private MusicChoice choiceMusic;
            private Guid draftAttempt, pendingAttempt;
            private DateTime draftAt;
            private bool draftMusic;
            private int draftTurn = -1;
            private int? draftGeneration;
            // Session ownership is independent of a successful disk write.
            internal bool DraftExpired { get { return draftGeneration.HasValue && draftGeneration != SkillsExamples.Generation; } }
            internal string PrivateProfile { get; private set; }
            private bool selectionIssued, askedPlayback;
            // Only the current sequence of visible choices. Never save labels
            // or evict an earlier failed pick just to make room for another.
            private const int ChoiceLimit = 8;
            private SeedAttempts triedChoices = new SeedAttempts(ChoiceLimit);
            private string heldChoice;
            private DateTime previousChoiceAt;

            private void ForgetChoices()
            {
                triedChoices = new SeedAttempts(ChoiceLimit);
                heldChoice = null;
            }
            private int sourceTurn = -1, detachedTurn = -1;
            // No query, window, approval, callback or tool arguments survive here.
            private sealed class StoppedSearch
            {
                internal Websites.SearchStep Step;
                internal DateTime At;
                internal int Generation;
                internal string Profile;
            }
            private StoppedSearch stoppedSearch;
            private SiteLessons.Progress progress;

            // Keep only a verified pause through conversation. A return still
            // needs a new command and the job must verify the foreground again.
            private sealed class PausedBlueprint
            {
                internal SiteLessons.Progress Task;
                internal string Browser, Profile;
            }
            private PausedBlueprint pausedBlueprint;

            // Keep the original wording. CommandText can drop a leading "no".
            private static SiteLessons.Assistance HelpReport(string said, bool asked, out bool unfinished)
            {
                unfinished = false;
                if (Question(said)) return SiteLessons.Assistance.None;
                string answer = WithoutWakeName(said).Trim().TrimEnd('.', '!').ToLowerInvariant();
                if (Regex.IsMatch(answer, @"^i (?:finished|completed|did) (?:it|that|the task|the rest|the blueprint) (?:myself|on my own)$"))
                    return SiteLessons.Assistance.UserFinished;
                if (asked)
                {
                    if (Regex.IsMatch(answer, @"^(?:yes|yeah|yep|done|finished|(?:yes[, ]+)?(?:it's|it is|that's) (?:done|finished))$"))
                        return SiteLessons.Assistance.Together;
                    unfinished = Regex.IsMatch(answer, @"^(?:no|nope|not yet|no[, ]+not yet|(?:it's|it is) not (?:done|finished))$");
                }
                if (unfinished || Regex.IsMatch(answer, @"^i (?:helped(?: you)?|had to help(?: you)?|did part of (?:it|that|the task))$"))
                    return SiteLessons.Assistance.Helped;
                return SiteLessons.Assistance.None;
            }

            private SiteLessons.Finished finishedTask;
            private int finishedTurn = -1;
            private const string HelpQuestion = "Thanks for helping. Is the task finished?";
            private SiteLessons.ItemScope missedItem;
            private int itemTurn = -1;
            private bool askedForSelection, askedForTitle, selectedCorrection;
            private SiteLessons.ExampleRead example;
            private SiteLessons.StepOffer invitation;
            private int invitationTurn;
            private DateTime invitedAt;
            private bool namingStep;

            internal void Invite(int ticket, SiteLessons.StepOffer step, DateTime now)
            {
                lock (this)
                {
                    invitation = step;
                    invitedAt = now;
                    invitationTurn = ticket;
                    namingStep = false;
                }
            }
#endif
            private SeedOutcome selectionOutcome;
            private bool active, uncertain, choosing, searched, player, failedPlayer, retriedPlayer;
            private DateTime last;
            private readonly Func<int> draw;
            private readonly Seed seed = new Seed();
            private long revision, evidence;
            // A clarification is evidence about this local conversation only. It can settle
            // another ambiguous turn, never overrule a named destination or a playlist command.
            private SeedMemory choices;
            private long conversation;
            private const int Website = 10, Playlist = 12;
            private string confirmedSite, confirmingSite;
            private bool canPlay;

            private void ConfirmRoute(int destination, DateTime now)
            {
                confirmedSite = destination == Website ? site : null;
                if (choices != null) choices.Clear();
                choices = new SeedMemory(1, 1, 1, 1, ++conversation);
                choices.Remember(1, 1, 1, 1, conversation, ++evidence, destination, Origin.Witnessed,
                    0, true, false, now.Ticks, now.AddMinutes(4).Ticks);
            }

            internal MusicFocus(Func<int> next = null) { draw = next ?? new Func<int>(new Random().Next); }

            private void ForgetMusicSite()
            {
                site = subject = browser = confirmedSite = null;
                active = searched = player = canPlay = false;
            }

            private void ResetSearch()
            {
                angle = triedAngles = 0;
                seed.Clear();
                seed.Begin(1, ++revision);
            }

            // The caller owns the goal, site, permissions and attempt limit. The shared chooser
            // sees only legal search angles. A retry excludes the angle that didn't help.
            private string Alternative(string topic, SeedOutcome outcome, SeedFollowUp request)
            {
                var response = SeedEvaluation.Next(outcome, request, triedAngles != 3);
                if (response != SeedResponse.Vary && response != SeedResponse.Recover) return null;
                // Retire spent options for this search. Asking for variety does not
                // mean the last search failed, and delivery never proves playback.
                if (angle != 0 && outcome == SeedOutcome.Failed)
                    seed.Note(1, revision, ++evidence, angle, Feedback.Failed);
                int roll = draw();
#if MUSIC_TRIAL
                if (Fixture != null) roll = 0;
#endif
                Idea? pick = seed.Pick(1, revision, new[] {
                    new Idea(1, (triedAngles & 1) == 0 ? 3 : 0, 1),
                    new Idea(2, (triedAngles & 2) == 0 ? 1 : 0, 2) }, roll);
                if (!pick.HasValue) return null;
                angle = pick.Value.Id;
                triedAngles |= angle;
                return topic + Hands.MusicSuffix(angle);
            }

            internal void Clear(bool leavingProfile = false, bool expiredSearch = false)
            {
                ClearCore(leavingProfile, expiredSearch, null);
            }

            private void ClearCore(bool leavingProfile, bool expiredSearch, string rejectedSite, string rejectedBrowser = null)
            {
                lock (this)
                {
                    approval = null;
                    turn = routed = selectionTurn = lastSearchTurn = -1;
                    unclearSite = null;
                    pendingAlternative = null;
                    lastSearchSite = lastSearchBrowser = null;
                    selectionBrowser = selectionChoice = selectionWords = lessonDestination = lessonProfile = priorDestination = priorProfile = null;
                    selectionRetry = false;
#if !CROSS
                    // Keep only the turn number. A follow-up to the previous
                    // side must not become a fresh click on the new desktop.
                    pendingSwitch = null;
                    // The old page must not fall back to a fresh click on a new profile.
                    // Keep only the number of the turn that needed evidence.
                    if (!expiredSearch || leavingProfile) switchedPage = null;
                    stoppedSearch = null;
                    if (!leavingProfile) detachedTurn = -1;
                    else if (nextSource != null) detachedTurn = sourceTurn + 1;
                    nextSource = null;
                    choiceMusic = null;
                    draftAttempt = pendingAttempt = Guid.Empty;
                    draftTurn = -1;
                    // A correction ends the active selection and its permissions.
                    // Other delivered tasks remain addressable only by a new request.
                    if (rejectedSite != null && !leavingProfile && !expiredSearch && !DraftExpired &&
                        PrivateProfile != null && PrivateProfile == SkillsPaths.Data)
                    {
                        recentSearches.RemoveAll(s => OnRoute(s, rejectedSite, rejectedBrowser) ||
                            returningTask != 0 && s.Id == returningTask);
                        foreach (var task in recentSearches)
                            if (task.Site == rejectedSite) task.SharedSite = true;
                        returningTask = 0;
                        returningTopic = null;
                    }
                    else
                    {
                        draftGeneration = null;
                        ForgetSearches();
                        PrivateProfile = null;
                    }
                    selectionIssued = askedPlayback = false;
                    ForgetChoices();
                    sourceTurn = -1;
                    progress = null;
                    pausedBlueprint = null;
                    finishedTask = null;
                    finishedTurn = -1;
                    missedItem = null;
                    itemTurn = -1;
                    askedForTitle = selectedCorrection = false;
                    if (!expiredSearch) { invitation = null; example = null; }
#endif
                    offered = null;
                    resultSeen = false;
                    skipResult = SeedOutcome.Untried;
                    site = browser = subject = null;
                    failedSite = failedQuery = failedBrowser = pendingTopic = pendingSite = pendingBrowser = null;
                    active = uncertain = choosing = searched = player = failedPlayer = retriedPlayer = false;
                    last = default(DateTime);
                    if (choices != null) choices.Clear();
                    choices = null;
                    confirmedSite = confirmingSite = null;
                    canPlay = false;
                    ResetSearch();
                }
            }

            internal bool Routed(int ticket) { lock (this) return routed == ticket; }

#if !CROSS
            // Called under the caller's music lock. Reject only the immediately
            // preceding draft, never a newer search or an unrelated active tab.
            internal bool WrongSite(int ticket, string said, DateTime now, Func<bool> keep,
                out Guid attempt)
            {
                attempt = Guid.Empty;
                if (draftAttempt == Guid.Empty || ticket != draftTurn + 1 || draftGeneration != SkillsExamples.Generation ||
                    now < last || now - last > Hands.PushWindow || Question(said) || keep == null || !keep()) return false;
                string target = failedSite ?? site;
                string topic = failedSite != null ? failedQuery : subject;
                if (target == null || string.IsNullOrWhiteSpace(topic)) return false;
                string words = CommandText(said).ToLowerInvariant();
                Match named = Regex.Match(words, @"^not (?:on )?([\w.]+)$");
                if (!Regex.IsMatch(words, @"^(?:(?:that's|that is|you (?:opened|used)) the )?wrong (?:site|website)$") &&
                    !(named.Success && Hands.SearchKey(named.Groups[1].Value) == target)) return false;
                attempt = draftAttempt;
                string app = failedSite != null ? failedBrowser : browser;
                string profile = PrivateProfile;
                ClearCore(false, false, target, app);
                // A bare "click the first result" must not act on the rejected page.
                detachedTurn = ticket + 1;
                turn = routed = ticket;
                PrivateProfile = profile;
                unclearSite = new SiteQuestion { Turn = ticket, At = now, Query = topic, Browser = app, Current = keep, Correcting = true };
                return true;
            }

            internal void DropSiteQuestion() { unclearSite = null; }

            internal bool SearchProgress(int ticket, string query, out int option, out int tried)
            {
                lock (this)
                {
                    option = tried = 0;
                    if (ticket != routed || draftGeneration != SkillsExamples.Generation) return false;
                    if (angle != 0 && query == (returningTopic ?? subject ?? "music") + Hands.MusicSuffix(angle))
                    {
                        option = angle;
                        tried = triedAngles;
                    }
                    return true;
                }
            }

            internal void ResumeSearch(int ticket, ToolArguments args, MusicContinuation.Search draft)
            {
                lock (this)
                {
                    Clear();
                    if (draft.Option != 0)
                    {
                        subject = draft.Topic;
                        angle = draft.Option;
                        triedAngles = draft.Tried;
                    }
                    turn = routed = ticket;
                    offered = args;
                }
            }
#endif

            internal bool Claim(int ticket, ToolArguments args)
            {
                lock (this)
                {
                    if (ticket != routed || resultSeen || args == null || !ReferenceEquals(offered, args)) return false;
                    offered = null;
#if !CROSS
                    pausedBlueprint = null;
                    if (!args.SelectionCurrent) return false;
                    // A delayed result cannot grant this search a new private session.
                    if (!string.IsNullOrWhiteSpace(args.Search) || !string.IsNullOrWhiteSpace(args.Song))
                    {
                        int generation = SkillsExamples.Generation;
                        draftGeneration = generation;
                        Func<bool> allowed = args.PrivateSearchAllowed;
                        args.PrivateSearchAllowed = () => generation == SkillsExamples.Generation && (allowed == null || allowed());
                    }
#endif
                    if (args.SelectionAction != null)
                    {
                        approval = args.SelectionApproval = new object();
                        approvalAt = SimTime.UtcNow;
                    }
                    return true;
                }
            }

            // Security holds a shallow copy of this request. Only its own
            // one-use marker can transfer the selection to the answer turn.
            internal bool ApproveSelection(int ticket, ToolArguments args, DateTime now)
            {
                lock (this)
                {
                    if (!Security.Resuming || approval == null || !ReferenceEquals(approval, args.SelectionApproval) ||
                        resultSeen || args.Ticket != selectionTurn || selectionTurn != turn || turn != routed ||
                        ticket != turn + 1 || now < approvalAt || now - approvalAt > Hands.PushWindow) return false;
                    approval = null;
#if !CROSS
                    if (!args.SelectionCurrent) return false;
#endif
                    turn = routed = selectionTurn = ticket;
                    return true;
                }
            }

#if !CROSS
            private Hands.SwitchQuestion pendingSwitch;
            private Hands.SwitchedPage switchedPage;
            private int switchedTurn = -1;
            private DateTime switchAt;

            // An answer can arrive on the UI thread before the worker has
            // finished focusing or reading the page. Reserve the turn first.
            internal void StartSwitch(int ticket)
            {
                lock (this)
                {
                    if (ticket != turn || resultSeen) return;
                    switchedTurn = ticket;
                    switchedPage = null;
                    nextSource = null;
                    choiceMusic = null;
                    sourceTurn = selectionTurn = -1;
                    unclearSite = null;
                }
            }

            internal void PresentedWindow(int ticket, string words)
            {
                lock (this)
                {
                    if (progress != null && ticket == turn && ticket == selectionTurn && ticket == progress.HelpTurn)
                        progress.HelpShown = string.Equals(HelpQuestion, (words ?? "").Trim(), StringComparison.OrdinalIgnoreCase);
                    if (pendingSwitch != null && pendingSwitch.Turn == ticket)
                        pendingSwitch.Presented(words);
                    if (unclearSite != null && unclearSite.Turn == ticket && unclearSite.Prompt != null)
                        unclearSite.PromptShown = string.Equals(unclearSite.Prompt, (words ?? "").Trim(), StringComparison.OrdinalIgnoreCase);
                }
            }

            private static Match BrowserReply(string words)
            {
                return Regex.Match(Hands.Asked(WithoutWakeName(words)),
                    @"^(?:(?:the one |the tab )?(?:in |on |using )?|i meant |use )(?<browser>" +
                    Hands.BrowserWords + @")(?: browser)?$", RegexOptions.IgnoreCase);
            }

            internal bool AnsweringWindow(int previous, string words)
            {
                lock (this) return pendingSwitch != null && pendingSwitch.Shown && pendingSwitch.Turn == previous &&
                    BrowserReply(words).Success;
            }
#endif

            internal void Result(int ticket, string tool, ToolArguments args, string provider, DateTime now, string result)
            {
                lock (this)
                {
                    if (ticket != turn || resultSeen || args == null || string.IsNullOrEmpty(result) || Security.IsHold(result) || Computer.Stopped(result)) return;
#if !CROSS
                    if (tool == "app_window" && args.SwitchOffer != null && args.Switched == null &&
                        switchedTurn == ticket && args.SwitchOffer.Current && result.StartsWith("Switched to ", StringComparison.Ordinal))
                        switchedTurn = -1; // Completed a native app or ordinary title switch.
                    if (tool == "app_window" && args.Switched != null)
                    {
                        StartSwitch(ticket);
                        switchedPage = args.Switched;
                    }
                    if (tool == "app_window" && args.SwitchOffer != null && args.SwitchOffer.Turn == ticket &&
                        args.SwitchOffer.Ready)
                    {
                        resultSeen = true;
                        pendingSwitch = args.SwitchOffer;
                        switchAt = now;
                        unclearSite = null;
                        return;
                    }
                    if (tool == "look_at_screen" && args.Study != null)
                    {
                        resultSeen = true;
                        SiteLessons.ExampleRead read = args.Study;
                        if (read.Current(now) && (read.ExplainOn != null || !read.Finish && read.Before != null))
                            example = read;
                        return;
                    }
#endif
                    if (tool == "use_computer" && args.SelectionAction != null && ticket == selectionTurn)
                    {
                        resultSeen = true;
                        // A changed control verifies delivery, not playback.
                        selectionOutcome = args.SelectionChanged ? SeedOutcome.Delivered :
                            Hands.Failed(result) ? SeedOutcome.Failed : SeedOutcome.Unknown;
                        selectionAt = now;
#if !CROSS
                        if (args.ItemRestriction != null)
                        {
                            // Never grant a same-site retry or start a new clock.
                            // Only a question before input can keep the receipt.
                            nextSource = null;
                            sourceTurn = -1;
                            priorDestination = priorProfile = null;
                            selectionIssued = args.SelectionIssued;
                            choiceMusic = null;
                            if (args.ItemQuestion != null && args.CanClarifyItem && !args.SelectionIssued &&
                                !args.SelectionChanged && args.ItemRestriction.Current(args.SelectionProfile, now))
                            {
                                selectionTurn = -1;
                                missedItem = args.ItemRestriction;
                                itemTurn = ticket;
                                askedForTitle = askedForSelection = true;
                                priorDestination = args.ExpectedDestination;
                                priorProfile = args.ExpectedProfile;
                            }
                            return;
                        }
                        sourceTurn = ticket;
                        nextSource = args.ObservedSource;
                        progress = args.SelectionProgress;
                        pausedBlueprint = args.SelectionLesson && progress != null &&
                            args.SelectionProfile == SkillsPaths.Data && progress.Card != null &&
                            args.SelectionDestination == progress.Card.Destination && progress.CanContinue(progress.Card, now)
                            ? new PausedBlueprint { Task = progress, Browser = args.Browser, Profile = args.SelectionProfile } : null;
                        selectionIssued = args.SelectionIssued;
                        heldChoice = null;
                        if (selectionIssued && !selectionLesson)
                            triedChoices = triedChoices.Issued(ChoiceKey(selectionChoice, selectionWords),
                                args.ChoiceIdentity, args.ChoiceDescription);
                        else if (args.RepeatedChoice)
                        {
                            // A different description reached the same result.
                            // Preserve the deadline and invite a demonstration.
                            heldChoice = ChoiceKey(selectionChoice, selectionWords);
                            selectionAt = previousChoiceAt;
                            selectionOutcome = SeedOutcome.Untried;
                            lessonDestination = args.SelectionDestination;
                            lessonProfile = args.SelectionProfile;
                        }
                        if (!args.CheckPlayback || nextSource == null || progress != null ||
                            choiceMusic == null || choiceMusic.Profile != args.SelectionProfile) choiceMusic = null;
                        askedPlayback = choiceMusic != null && args.AskedPlayback && selectionIssued;
                        if (selectionIssued && !args.SelectionChanged)
                            selectionOutcome = askedPlayback && args.PlaybackObserved ? SeedOutcome.Delivered : SeedOutcome.Unknown;
                        if (choiceMusic != null && choiceMusic.Site == site)
                        {
                            active = searched = true;
                            last = now;
                        }
                        bool leftResults = selectionIssued && !args.CheckPlayback && args.SelectionAction == "" &&
                            !args.SelectionLesson && args.ExpectedSource != null && args.ExpectedSource.Search;
                        if (leftResults)
                        {
                            // A different page can have links of its own. The original
                            // selection must not authorise any of those links.
                            nextSource = null;
                            sourceTurn = selectionTurn = -1;
                            detachedTurn = ticket + 1;
                        }
                        if (leftResults && args.Visit != Job.ResultVisit.None && result == Job.VisitReport(args.Visit, true))
                        {
                            var origin = args.ExpectedSource;
                            int generation = SkillsExamples.Generation;
                            string settings = Security.Saved;
                            unclearSite = new SiteQuestion { Turn = ticket, At = now, Prompt = result, Visit = args.Visit,
                                Current = () => generation == SkillsExamples.Generation && settings == Security.Saved &&
                                    SkillsExamples.Private && origin.Current(SkillsPaths.Data, SimTime.UtcNow) };
                        }
#endif
                        selectionAction = args.SelectionAction;
                        priorDestination = args.SelectionDestination;
                        priorProfile = args.SelectionProfile;
                        if (!args.SelectionChanged && !string.IsNullOrEmpty(args.SelectionAction))
                        {
                            lessonDestination = args.SelectionDestination;
                            lessonProfile = args.SelectionProfile;
                        }
                        Brain.Log("command", -1, "Selection result " + selectionOutcome + ".");
                        return;
                    }
                    if (tool == "playlist" && args.Action == "skip")
                    {
                        resultSeen = true;
                        skipResult = result == "Playing now." ? SeedOutcome.Confirmed :
                            Hands.Failed(result) ? SeedOutcome.Failed : SeedOutcome.Unknown;
                        last = now;
                        return;
                    }
                    // A later tool has its own repeat context.
                    skipResult = SeedOutcome.Untried;
                    if (tool == "media" && args.Action == "next")
                    {
                        resultSeen = true;
                        uncertain = result != "Skipped to the next track.";
                        searched = player = retriedPlayer = false;
                        active = true;
                        last = now;
                        Brain.Log("music", -1, uncertain ? "Next unconfirmed." : "Track changed.");
                        return;
                    }
                    if (tool != "open_website" && tool != "play_music") return;
                    resultSeen = true;
#if !CROSS
                    // A failed attempt can carry the same private words as a
                    // successful one. Bind either before recording retry data.
                    if (string.IsNullOrEmpty(args.SearchProfile) || DraftExpired)
                    {
                        Clear();
                        // Keep only a one-turn warning. An ordinal after a
                        // public search must not click an unrelated window.
                        if (tool == "open_website" && (!string.IsNullOrWhiteSpace(args.Search) || args.SearchDestination != null))
                            detachedTurn = ticket + 1;
                        return;
                    }
                    PrivateProfile = args.SearchProfile;
                    SeedOutcome page = tool == "open_website" ? SearchPage(args) : SeedOutcome.Untried;
                    bool sharedRoute = false;
                    if (tool == "open_website" && routed == ticket && returningTopic != null &&
                        !args.AskNewTab && !args.SearchUncertain && angle != 0 &&
                        args.Search == returningTopic + Hands.MusicSuffix(angle))
                        subject = returningTopic;
                    if (tool == "open_website" && args.SearchUncertain)
                    {
                        // Some input may have reached the page. It cannot
                        // become a retry cue or a target for "the first one".
                        StoppedSearch review = null;
                        if (routed == ticket && args.SearchProfile == SkillsPaths.Data &&
                            args.CanReviewSearch && !DraftExpired)
                            review = new StoppedSearch { Step = args.SearchInput, At = now,
                                Profile = args.SearchProfile, Generation = SkillsExamples.Generation };
                        // The uncertain page cannot support a return. A
                        // different private task keeps its original deadline.
                        ClearCore(false, false, review == null ? null : Hands.SearchKey(args.Site), args.Browser);
                        turn = routed = ticket;
                        resultSeen = true;
                        detachedTurn = ticket + 1;
                        stoppedSearch = review;
                        return;
                    }
                    if (tool == "open_website" && args.SearchExample != null)
                    {
                        // A demonstration never establishes a music route or
                        // authorises input. Only a verified result can be selected.
                        detachedTurn = ticket + 1;
                        var example = args.SearchExample;
                        if (routed == ticket && example.Current() && args.PrivateSearchAllowed != null && args.PrivateSearchAllowed())
                        {
                            if (result == Websites.SearchExample.Confirm && args.ExampleWords != null)
                                unclearSite = new SiteQuestion { Turn = ticket, At = now, Current = args.PrivateSearchAllowed,
                                    Prompt = result, Example = example };
                            if ((result == Websites.SearchExample.Complete || result == Websites.SearchExample.Offer) &&
                                args.OpenedPage != null &&
                                args.SearchWindow != IntPtr.Zero && !string.IsNullOrEmpty(args.SearchTab))
                            {
                                if (result == Websites.SearchExample.Offer && example.Draft != null)
                                    unclearSite = new SiteQuestion { Turn = ticket, At = now, Current = args.PrivateSearchAllowed,
                                        Prompt = result, SearchDraft = example.Draft };
                                detachedTurn = -1;
                                sourceTurn = ticket;
                                nextSource = new Websites.SelectionSource(args.SearchProfile, now, args.OpenedPage,
                                    example.Start.Browser, args.SearchWindow, args.SearchTab);
                            }
                        }
                        args.OpenedPage = null;
                        return;
                    }
                    if (tool == "open_website" && args.AskNewTab)
                    {
                        // The page was left alone. Only an explicit next answer
                        // can request a distinct tab for this same search.
                        detachedTurn = ticket + 1;
                        if (routed == ticket && args.PrivateSearchAllowed != null && args.PrivateSearchAllowed())
                            unclearSite = new SiteQuestion { Turn = ticket, At = now, Query = args.Search,
                                TabSite = args.Site, Browser = args.Browser, Current = args.PrivateSearchAllowed,
                                SessionSearch = args.SessionSearch,
                                ReturningTopic = returningTopic, ReturningTask = returningTask, Option = angle, Tried = triedAngles };
                        return;
                    }
                    if (tool == "open_website" && (!string.IsNullOrWhiteSpace(args.Search) || args.SearchDestination != null))
                    {
                        draftAt = now;
                        draftTurn = sourceTurn = ticket;
                        draftAttempt = args.SearchAttempt;
                        draftMusic = !args.SessionSearch && IsMusic(args.Search);
                        nextSource = new Websites.SelectionSource(args.SearchProfile, now,
                            Hands.Failed(result) ? null : args.OpenedPage, args.SearchBrowser ?? args.Browser,
                            args.SearchWindow, args.SearchTab);
                        choiceMusic = null;
                        if (args.OpenedPage != null && !Hands.Failed(result) &&
                            !string.IsNullOrEmpty(args.SearchDestination) && args.SearchDestination == Hands.SearchKey(args.Site) &&
                            draftMusic)
                        {
                            choiceMusic = new MusicChoice {
                                Site = args.SearchDestination, Profile = args.SearchProfile, Attempt = args.SearchAttempt
                            };
                        }
                        args.OpenedPage = null;
                    }
#endif
                    if (routed == ticket && tool == "open_website" && Hands.Failed(result))
                    {
                        if (!args.SessionSearch && (angle != 0 || IsMusic(args.Search)) && (result.StartsWith("That didn't work", StringComparison.Ordinal) || result.StartsWith("Couldn't", StringComparison.Ordinal)))
                        {
                            failedSite = args.Site;
                            failedBrowser = args.Browser;
                            failedQuery = angle == 0 ? args.Search : subject ?? "music";
                            last = now;
                            Brain.Log("music", -1, "Site search failed. No confirmed use.");
                        }
#if !CROSS
                        recentSearches.RemoveAll(s => OnRoute(s, args.Site, args.Browser));
#endif
                        // Only an immediate retry can use the failed attempt.
                        // Don't fall back to an older topic or its route cue.
                        ForgetMusicSite();
                        return;
                    }
                    // A failed player can be retried by request. Keep that attempt separate
                    // from the last destination she actually used.
                    if (routed == ticket && tool == "play_music" && !string.IsNullOrEmpty(args.App) &&
                        (result.StartsWith("Couldn't", StringComparison.Ordinal) || result.StartsWith("That didn't work", StringComparison.Ordinal)))
                    {
                        failedSite = args.App;
                        failedBrowser = args.Browser;
                        failedQuery = args.Song;
                        failedPlayer = true;
                        retriedPlayer = args.SiteRetry;
                        last = now;
                        return;
                    }
                    bool delivered = tool == "open_website" && args.SearchDestination != null &&
                        args.SearchDestination == Hands.SearchKey(args.Site) && (result.StartsWith("Searched ", StringComparison.Ordinal) ||
                            result == "The matching search page is already open in front.");
                    if (delivered)
                    {
#if !CROSS
                        // A return moved to another browser spends the same
                        // alternatives. Independent searches keep their own.
                        sharedRoute = recentSearches.Exists(s => s.SharedSite &&
                            (OnRoute(s, args.SearchDestination, args.SearchBrowser) || s.Id == returningTask));
                        recentSearches.RemoveAll(s => OnRoute(s, args.SearchDestination, args.SearchBrowser) ||
                            routed == ticket && returningTask != 0 && s.Id == returningTask);
#endif
                        lastSearchTurn = ticket;
                        lastSearchSite = args.SearchDestination;
                        lastSearchBrowser = args.SearchBrowser;
                        if (lastSearchBrowser != null) lastSearchBrowser = lastSearchBrowser.ToLowerInvariant();
                        lastSearchAt = now;
                    }
                    // The destination of a successful catalogue search owns
                    // its topic, whether or not it also has a player adapter.
                    bool playerSource = Hands.HasMusicPlayer(provider);
                    if (tool == "open_website" && !string.IsNullOrWhiteSpace(args.Search))
                    {
                        bool variation = angle != 0 && routed == ticket && (site == args.SearchDestination
#if !CROSS
                            || returningTopic != null && args.Search == returningTopic + Hands.MusicSuffix(angle)
#endif
                            );
                        if (!delivered || args.SessionSearch || !IsMusic(args.Search) && !variation)
                        {
#if !CROSS
                            if (delivered && routed == ticket && args.PrivateSearchAllowed != null &&
                                args.PrivateSearchAllowed() && (args.SessionSearch || !IsMusic(args.Search)))
                                RememberSearch(now, page, lastSearchSite, lastSearchBrowser, null, sharedRoute);
#endif
                            // A new page must not leave "same site" pointing
                            // at an older song, including after a non-music search.
                            ForgetMusicSite();
                            return;
                        }
                        playerSource = playerSource && provider == args.SearchDestination;
                        provider = args.SearchDestination;
                    }
                    else if (!playerSource) return;
                    if (result == "Web access disabled.") return;
                    string words = tool == "play_music" ? args.Song : args.Search;
                    if (Hands.Failed(result) && !result.StartsWith("Opened ", StringComparison.Ordinal)) return;
                    if (routed != ticket) ResetSearch();
                    if (angle != 0) seed.Note(1, revision, ++evidence, angle, Feedback.Used);
                    else
                    {
                        subject = tool == "play_music" || IsMusic(words) ? words : null;
                    }
                    player = tool == "play_music";
                    retriedPlayer = player && args.SiteRetry;
                    searched = tool == "open_website" && (subject != null || angle != 0);
                    if (site != provider) confirmedSite = null;
                    site = provider;
                    canPlay = playerSource;
                    if (delivered && confirmingSite == site && routed == ticket) ConfirmRoute(Website, now);
                    browser = args.SearchDestination != null ? args.SearchBrowser : Hands.BrowserName(args.Browser);
                    if (browser != null) browser = browser.ToLowerInvariant();
#if !CROSS
                    if (delivered && routed == ticket && args.PrivateSearchAllowed != null && args.PrivateSearchAllowed())
                        RememberSearch(now, page, site, browser, subject, sharedRoute);
#endif
                    active = tool == "play_music" || searched || string.IsNullOrWhiteSpace(words);
                    uncertain = choosing = false;
                    last = now;
                    Brain.Log("music", -1, "Route " + site + (tool == "play_music" ? " player." : " site."));
                }
            }

#if !CROSS
            // The caller checks the speaker, profile and pending permissions.
            // Only this immediate answer can settle the matching restart draft.
            internal bool PlaybackReply(int ticket, string words, DateTime now, string profile,
                out Guid finished, out string reply)
            {
                lock (this)
                {
                    finished = Guid.Empty;
                    reply = null;
                    if (!askedPlayback || choiceMusic == null || choiceMusic.Profile != profile ||
                        ticket != turn + 1 || turn != selectionTurn || now < selectionAt || now - selectionAt > Hands.PushWindow)
                        return false;
                    string answer = Hands.Asked(words).ToLowerInvariant();
                    // A direct report can settle the attempt. A question or a denial cannot count as agreement.
                    const string subject = @"(?:it|that|the (?:music|song|track))";
                    const string positive = @"(?:yes|yeah|yep)";
                    const string negative = @"(?:no|nope)";
                    string report = Regex.Replace(answer, @"^((?:yes|yeah|yep|no|nope)[, ]+)?(it|that)'s ", "$1$2 is ");
                    bool yes = Regex.IsMatch(report, @"^(?:" + positive + @"|(?:" + positive + @"[, ]+)?" +
                        subject + @" (?:played|started|worked|is playing)|that is the one)$");
                    bool no = Regex.IsMatch(report, @"^(?:" + negative + @"|(?:" + negative + @"[, ]+)?(?:wrong (?:song|track|one)|" +
                        @"nothing (?:is )?playing|" + subject + @" (?:didn't play|didn't work|isn't playing|is not playing|was wrong|" +
                        @"is (?:still )?the same (?:song|track))))$");
                    if (Regex.IsMatch(answer, @"^i (?:didn't|did not|never) say (?:it|that|the (?:music|song|track)) (?:played|started|worked|is playing)$") ||
                        (yes || no) && Question(words))
                    {
                        // Re-ask without extending the original deadline or
                        // mutating the draft. This consumes no tool permission.
                        turn = routed = selectionTurn = sourceTurn = ticket;
                        resultSeen = true;
                        reply = "I haven't counted that as a success. Did the music you wanted start playing?";
                        return true;
                    }
                    if (!yes && !no) return false;
                    askedPlayback = false;
                    selectionOutcome = yes ? SeedOutcome.Confirmed : SeedOutcome.Corrected;
                    if (yes)
                    {
                        finished = choiceMusic.Attempt;
                        choiceMusic.Attempt = Guid.Empty;
                        ForgetChoices();
                    }
                    else
                    {
                        lessonDestination = priorDestination;
                        lessonProfile = priorProfile;
                    }
                    // A correction rejects this pick. Keep the exact search
                    // for the next choice, without arming another click.
                    turn = routed = selectionTurn = sourceTurn = ticket;
                    approval = offered = null;
                    resultSeen = true;
                    last = now;
                    reply = yes ? "Thanks, I'll count that one as playing." :
                        triedChoices.Count > 1 ? "Those choices didn't settle it. Can you show me the right control, or should I search for another song?" :
                        "I won't repeat that click. Say 'find another song' to try a different search there, or show me the right control.";
                    Brain.Log("command", -1, "Playback feedback " + selectionOutcome + ".");
                    return true;
                }
            }
#endif

            // Hands.Asked strips these marks, so check the original reply.
            internal static bool Question(string words)
            {
                return Regex.IsMatch(words ?? "", @"[?¿？؟፧՞;]");
            }

            private static string WithoutWakeName(string said)
            {
                return Regex.Replace(said ?? "", @"^(?:(?:uh+|um+|yeah|hey|go|ok(?:ay)?|i know)[ ,]+)*" + Hands.AnyName + @"[ ,.:!]+", "", RegexOptions.IgnoreCase);
            }

            internal static string CommandText(string said)
            {
                const RegexOptions ignore = RegexOptions.IgnoreCase;
                string text = Hands.Asked(WithoutWakeName(said));
                text = Regex.Replace(text, @"^(?:(?:now|actually|instead|um+|uh+|yeah)[ ,]+|no,\s*)+", "", ignore);
                text = Hands.Asked(text);
                return text;
            }

            private const string Withdrawal = @"(?:cancel(?: (?:that|it|the search))?|never ?mind|forget (?:it|that)|leave it)";

#if !CROSS
            // A bare stop can mean hush, and a file scan also owns "stop searching".
            // Only an immediate search or an outstanding offer can supply the object.
            internal static bool SearchStop(string words, bool findingFiles)
            {
                // Use the same objects as a music follow-up. A description after
                // the object (e.g. "music files") belongs to another request.
                const string item = @"(?:music|songs?|tracks?|tunes?)";
                const string which = @"(?:(?:a|the|this|that|my|some|another|one more|more|similar|(?:a )?(?:different|new)) )?";
                const string named = @"(?:(?:stop (?:looking|searching)|cancel (?:the |this |that |my )?search) for " +
                    which + item + @"|(?:stop|cancel) (?:the |this |that |my )?(?:music|song|track|tune) search)";
                const string general = @"(?:cancel the search|stop (?:(?:the |this |that |my )?search|looking|searching))";
                string stop = findingFiles ? named : "(?:" + named + "|" + general + ")";
                return Regex.IsMatch(words, "^" + stop + @"(?:[ ,.!;]+(?:and )?(?:please )?" + Withdrawal + @")*$",
                    RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            }

            // An ordinary reply can carry one question about the immediately
            // preceding search. Never extend the original follow-up window.
            internal Guid UnansweredSearch(int ticket, DateTime now)
            {
                return draftMusic && turn == ticket && routed != ticket && ticket == draftTurn + 1 &&
                    !DraftExpired && PrivateProfile != null && PrivateProfile == SkillsPaths.Data &&
                    now >= draftAt && now - draftAt <= Hands.PushWindow ? draftAttempt : Guid.Empty;
            }

            // Called under the focus lock. Never dismiss a different draft just
            // because it occupies the same file by the time we handle this turn.
            internal bool SearchToStop(int ticket, DateTime now, out Guid attempt)
            {
                attempt = Guid.Empty;
                if (turn != ticket - 1 || ticket <= 0) return false;
                if (unclearSite != null && unclearSite.Turn == turn)
                    return now >= unclearSite.At && now - unclearSite.At <= Hands.PushWindow &&
                        unclearSite.Current != null && unclearSite.Current();
                if (DraftExpired || PrivateProfile != null && PrivateProfile != SkillsPaths.Data) return false;
                DateTime at = last;
                if (selectionTurn == turn && sourceTurn == turn && choiceMusic != null && (selectionIssued || heldChoice != null))
                {
                    attempt = choiceMusic.Attempt;
                    at = selectionAt;
                }
                else if (draftTurn == turn)
                {
                    attempt = draftAttempt;
                    at = draftAt;
                }
                else if (choosing && routed == turn) attempt = pendingAttempt;
                return (attempt != Guid.Empty || choosing && routed == turn) &&
                    now >= at && now - at <= Hands.PushWindow;
            }

            internal bool BindSearch(int ticket, string profile, Guid attempt, DateTime now)
            {
                if (turn != ticket || routed != ticket || draftGeneration != SkillsExamples.Generation ||
                    string.IsNullOrEmpty(profile) || profile != SkillsPaths.Data) return false;
                draftTurn = ticket;
                draftAt = now;
                draftAttempt = attempt;
                draftMusic = false;
                PrivateProfile = profile;
                return true;
            }
#endif

            internal static bool Cancelled(string text)
            {
                // Require the whole turn to withdraw. A title, negation or new job
                // after the first clause must not silently discard a saved search.
                return Regex.IsMatch(text, "^" +
                    Withdrawal + @"(?:[ ,.!;]+(?:and )?(?:please )?" + Withdrawal + @")*$",
                    RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            }

            private static string SearchWords(string query)
            {
                return Regex.Replace(query, @"^(?:find|search for|look up)(?: me)?[ ,]+(?:(?:some|um+|uh+)[ ,]+)*",
                    "", RegexOptions.IgnoreCase);
            }

            private static bool DeclinedSearch(string said)
            {
                return Regex.IsMatch(Hands.Asked(WithoutWakeName(said)),
                    @"^\s*(?:(?:please|um+|uh+|yeah|okay|ok|now|actually|instead)[ ,]+)*(?:no|nope|nah|not|never|stop|cancel|don['’]?t)\b", RegexOptions.IgnoreCase);
            }

            private const string SameSite = @"(?:on (?:the )?same site|on there|there again)$";

            private static string ReturnWords(string words)
            {
                return SearchWords(Regex.Replace(words, " " + SameSite, "", RegexOptions.IgnoreCase));
            }

            private static bool MorePlayback(string words)
            {
                return Regex.IsMatch(words, @"^(?:(?:but )?still )?(?:play|put on) (?:me )?something else$", RegexOptions.IgnoreCase);
            }

            private static bool MoreMusic(string words, bool hasSubject)
            {
                return Regex.IsMatch(words, @"^(?:play (?:me )?)?(?:another|a different|a new|one more|different|new) (?:song|track|tune)$",
                    RegexOptions.IgnoreCase) || hasSubject && Regex.IsMatch(words,
                    @"^(?:another one|one more like that|something similar)$", RegexOptions.IgnoreCase);
            }

            private static string SearchOrPlaylist(string words)
            {
                string key = words.ToLowerInvariant();
                return Regex.IsMatch(key, @"^(?:my |the )?playlist$") ? "playlist" : Hands.SearchKey(key);
            }

            internal static bool IsMusic(string words)
            {
                return Regex.IsMatch(words ?? "", @"\b(?:songs?|tracks?|tunes?|music|album|band|playlist)\b", RegexOptions.IgnoreCase);
            }

            // Keep browser words in song titles. Only recognise a browser at a command
            // boundary, using the same installed-client vocabulary as other website jobs.
            private static string BrowserFor(ref string text)
            {
                const RegexOptions ignore = RegexOptions.IgnoreCase;
                text = Regex.Replace(text, @"^use (?:the )?(" + Hands.BrowserWords + @")(?: browser)? (?:and|with) ([\w.]+) to ", "in $1 on $2 ", ignore);
                text = Regex.Replace(text, @"^use (?:the )?(" + Hands.BrowserWords + @")(?: browser)?(?: and| to|,) ", "in $1 ", ignore);
                text = Regex.Replace(text, @" (in|using|with) (" + Hands.BrowserWords + @") to play$", " $1 $2", ignore);
                text = Regex.Replace(text, @"^((?:in|on|with|using) (?:the )?(?:" + Hands.BrowserWords + @")(?: browser)?)\. +", "$1 ", ignore);
                string app = Hands.TakeBrowser(ref text);
                if (app != null) return app;
                int at = text.LastIndexOf(" through ", StringComparison.OrdinalIgnoreCase);
                if (at < 0) return null;
                string through = text.Substring(0, at) + " via " + text.Substring(at + " through ".Length);
                app = Hands.TakeBrowser(ref through);
                if (app != null) text = through;
                return app;
            }

#if !CROSS
            private static string ChoiceKey(string choice, string filter)
            {
                string key = Regex.Replace(choice ?? "", @"^(?:the |a |an )", "", RegexOptions.IgnoreCase);
                Match ordinal = Regex.Match(key, @"^(first|top|second|third) ", RegexOptions.IgnoreCase);
                if (ordinal.Success) key = ordinal.Groups[1].Value == "top" ? "first" : ordinal.Groups[1].Value;
                return Job.ChoiceToken("request:", (key + "\n" + filter).ToUpperInvariant());
            }
#endif

#if !CROSS
            // Feedback belongs to this result only. A changed address or title
            // is not a verdict about a search method or a reason to try again.
            private bool AnswerVisit(SiteQuestion visit, int ticket, string said, out string question)
            {
                question = null;
                string answer = Hands.Asked(WithoutWakeName(said)).ToLowerInvariant();
                bool recap = RecapRequest(answer) || Regex.IsMatch(answer, @"^(?:what (?:opened|did you open)|did (?:it|that) open)$");
                bool right = Regex.IsMatch(answer, @"^(?:(?:looks |that looks |that's )?good|" +
                    @"(?:yes|yeah|yep)(?:[, ]+(?:that's|that is|that was) (?:it|the one))?|(?:that's|that is|that was) (?:it|the one|the right one))$");
                bool wrong = Regex.IsMatch(answer, @"^(?:no|nope|(?:(?:no|nope)[, ]+)?(?:wrong (?:one|item|result)|that(?:'s| was| is) (?:wrong|the wrong one)|it didn't open))$");
                if (!recap && !right && !wrong) return false;
                routed = ticket;
                detachedTurn = ticket + 1;
                nextSource = null;
                sourceTurn = selectionTurn = -1;
                if (visit == null || !visit.Current() || !visit.PromptShown || !recap && Question(said))
                    question = "I haven't counted that as feedback.";
                else if (recap)
                    question = Job.VisitReport(visit.Visit, false);
                else
                {
                    selectionOutcome = right ? SeedOutcome.Confirmed : SeedOutcome.Corrected;
                    question = right ? "Got it. That was the one." :
                        "I missed the item. I left the search method alone.";
                }
                return true;
            }
#endif

            private static bool RecapRequest(string text)
            {
                return Regex.IsMatch(text, @"^(?:what happened|how far did you get|how did (?:it|that) go|(?:review|recap|summari[sz]e) (?:that|the last) (?:run|task|attempt|blueprint))$", RegexOptions.IgnoreCase);
            }

            // Keep one local, short-lived selection. This never grants a permission.
            // The live job must independently find its target on the foreground page.
            private bool SelectVisible(int ticket, string said, string text, DateTime now, string recentBrowser, Func<bool> privateTurn,
                out string tool, out ToolArguments args, out string question, string resultWords)
            {
                tool = question = null;
                args = null;
                bool fromSearch = false, afterSwitch = false;
                bool follow = selectionTurn >= 0 && ticket == selectionTurn + 1 && now >= selectionAt && now - selectionAt <= Hands.PushWindow;
                selectionTurn = -1;
                bool retry = follow && (Hands.RepeatRequest(said, text, true) || Regex.IsMatch(text,
                    @"^(?:that|it) (?:didn't work|didn't play|isn't playing)$", RegexOptions.IgnoreCase));
#if !CROSS
                // A trailing repeat request can otherwise be mistaken for a
                // literal result title and bypass the previous-click check.
                if (follow && selectionIssued && Regex.IsMatch(text,
                    @"^(?:click|select|play) .+ (?:again|one more time|once more)$", RegexOptions.IgnoreCase)) retry = true;
                afterSwitch = switchedTurn >= 0 && ticket == switchedTurn + 1;
                var switched = afterSwitch ? switchedPage : null;
                switchedPage = null;
                switchedTurn = -1;
                if (afterSwitch) recentBrowser = null;
                var source = ticket == sourceTurn + 1 ? nextSource : null;
                nextSource = null;
                bool detached = detachedTurn == ticket;
                detachedTurn = -1;
                var stopped = detached ? stoppedSearch : null;
                stoppedSearch = null;
                if (stopped != null && (RecapRequest(text) || Regex.IsMatch(text,
                    @"^(?:what happened (?:with|to) (?:the|that|my) search|why did you stop|did (?:it go through|you (?:send|submit) (?:it|the search)|(?:the|that) search (?:open|go through)))$",
                    RegexOptions.IgnoreCase)))
                {
                    routed = ticket;
                    // A recap spends the evidence. The next ordinal or retry
                    // must still fail closed even if privacy has changed.
                    detachedTurn = ticket + 1;
                    question = privateTurn != null && privateTurn() && now >= stopped.At &&
                        now - stopped.At <= Hands.PushWindow && stopped.Profile == SkillsPaths.Data &&
                        stopped.Generation == SkillsExamples.Generation && privateTurn()
                        ? Websites.SearchStop(stopped.Step, true) : "I can't verify that attempt here.";
                    return true;
                }
                if (detached && Hands.RepeatRequest(said, text, true))
                {
                    routed = ticket;
                    question = "I can't verify that page. Please name the site and what to search for.";
                    return true;
                }
                fromSearch = detached || source != null && source.Search;
                askedPlayback = false;
                if (source == null) choiceMusic = null;
                var correction = ticket == itemTurn + 1 ? missedItem : null;
                bool titleReply = correction != null && askedForTitle;
                askedForTitle = false;
                missedItem = null;
                itemTurn = -1;
                bool justSelected = follow && selectedCorrection;
                selectedCorrection = false;
                var reviewed = ticket == finishedTurn + 1 ? finishedTask : null;
                finishedTask = null;
                finishedTurn = -1;
                SiteLessons.Progress previous = follow ? progress : null;
                progress = null;
                string destinationHint = lessonDestination, profileHint = lessonProfile;
                lessonDestination = lessonProfile = null;
                var start = example;
                example = null;
                var stepOffer = ticket == invitationTurn + 1 ? invitation : null;
                invitation = null;
                Match teach = Regex.Match(text, @"^(?:learn|watch me demonstrate) (?:my |the )?(?<action>[\p{L}][\p{L}\p{N} _-]{0,31}) blueprint$", RegexOptions.IgnoreCase);
                if (stepOffer != null)
                {
                    bool show = Regex.IsMatch(text, @"^(?:i'll|i will|let me) show you(?: how)?$", RegexOptions.IgnoreCase);
                    Match name = namingStep ? Regex.Match(text, @"^call (?:it|this step) (?<action>[\p{L}][\p{L}\p{N} _-]{0,31})$", RegexOptions.IgnoreCase) : Match.Empty;
                    if (show || name.Success || teach.Success)
                    {
                        routed = ticket;
                        // Require an explicit step or blueprint in the original
                        // request. CommandText can remove "no," and "call it"
                        // is also how people end a conversation.
                        bool declining = !show && !Regex.IsMatch(WithoutWakeName(said),
                            @"^\s*(?:(?:please|now|actually|um+|uh+|yeah)[ ,]+)*(?:call this step|learn|watch me demonstrate) ", RegexOptions.IgnoreCase);
                        if (declining || Question(said) || !stepOffer.Ready || now < invitedAt || now - invitedAt > Hands.PushWindow)
                        {
                            question = "I left that step alone. You can start a new example in the right window.";
                            return true;
                        }
                        if (show)
                        {
                            question = "What should I call this step? Point at the control and say 'call this step' with a short name. I'll check it without clicking.";
                            if (!namingStep)
                            {
                                invitation = stepOffer;
                                invitationTurn = ticket;
                                namingStep = true;
                            }
                            else question = "I left that step alone. Say 'learn my inspect blueprint' to start a new example.";
                            return true;
                        }
                        string label = (name.Success ? name : teach).Groups["action"].Value.Trim().ToLowerInvariant();
                        var linked = new SiteLessons.ExampleRead(ticket, now, label, null, null) { Origin = stepOffer };
                        tool = "look_at_screen";
                        offered = args = new ToolArguments { Asked = said, Focus = "Check one control for the stalled step.", Study = linked };
                        return true;
                    }
                }
                if (previous != null && !previous.Appending && (previous.Reported || previous.PartialId != null))
                {
                    bool unfinished;
                    bool answeringHelp = previous.HelpShown && ticket == previous.HelpTurn + 1;
                    previous.HelpShown = false;
                    var help = HelpReport(said, answeringHelp, out unfinished);
                    int possible;
                    if (help != SiteLessons.Assistance.None && previous.Card.ReferencedStep(WithoutWakeName(said), out possible, true) == 0)
                    {
                        routed = ticket;
                        if (privateTurn == null || !privateTurn() || !SiteLessons.ReportHelp(previous, priorProfile, now, help))
                        {
                            question = "I can't verify that attempt here.";
                            return true;
                        }
                        if (help == SiteLessons.Assistance.Helped)
                        {
                            previous.Asked = previous.ClarifyingResult = previous.ClarifyingReport = false;
                            progress = previous;
                            selectionTurn = ticket;
                            lessonDestination = destinationHint;
                            lessonProfile = profileHint;
                            if (!unfinished) previous.HelpTurn = ticket;
                            question = unfinished ? "I'll leave it there. I won't repeat any steps." :
                                HelpQuestion;
                        }
                        else
                        {
                            if (pausedBlueprint != null && pausedBlueprint.Task == previous) pausedBlueprint = null;
                            finishedTask = new SiteLessons.Finished(previous);
                            finishedTurn = ticket;
                            question = help == SiteLessons.Assistance.UserFinished ?
                                "You finished the task yourself. I'll stop here." : "We finished the task together. I'll stop here.";
                        }
                        return true;
                    }
                }
                // A short recap borrows the same event and original deadline.
                // It cannot refresh an approval or become a verdict question.
                bool canSummarise = reviewed != null || previous != null && (previous.Reported || previous.PartialId != null);
                bool pace = canSummarise && Regex.IsMatch(text,
                    @"^(?:was (?:it|that|that run) (?:any )?(?:faster|slower|quicker)(?: than (?:last time|before))?|" +
                    // Hands.Asked removes a polite opener such as "could you".
                    @"how long did (?:it|that|that run) take|(?:(?:could|can) you )?do (?:it|that) (?:any )?(?:faster|better|quicker)(?: next time)?)$",
                    RegexOptions.IgnoreCase);
                if (canSummarise && (pace || RecapRequest(text)))
                {
                    routed = ticket;
                    string summary = null;
                    if (privateTurn != null && privateTurn())
                        summary = reviewed != null ? reviewed.Read(priorProfile, now, pace) : SiteLessons.Recap(previous, priorProfile, now);
                    if (summary == null || !privateTurn())
                    {
                        question = "I can't verify that attempt here.";
                        return true;
                    }
                    if (reviewed != null)
                    {
                        // Spent feedback cannot reopen the selection or a question.
                        question = summary;
                        return true;
                    }
                    previous.Asked = previous.ClarifyingResult = previous.ClarifyingReport = false;
                    progress = previous;
                    selectionTurn = ticket;
                    lessonDestination = destinationHint;
                    lessonProfile = profileHint;
                    question = summary;
                    return true;
                }
                if (previous != null && previous.Receipt != null && !previous.Appending)
                {
                    string answer = text.Trim().ToLowerInvariant();
                    var card = previous.Card;
                    // A successful intermediate step can still leave the goal
                    // unmet. Never turn a partial report into a positive verdict.
                    bool missing = Regex.IsMatch(answer,
                        @"^(?:(?:yes|no|that worked|it worked|the steps worked|the steps were right)[, ]+(?:but )?)?(?:(?:you|we) (?:missed|skipped) (?:a|one|the last|the final) step|(?:there's|there is|we need|you need|it needs|add) (?:a missing|another|one more|a final) step|(?:a )?missing step|(?:one|1) more step)$");
                    bool partial = previous.Reported && Regex.IsMatch(answer,
                        @"^(?:(?:(?:all )?the |that |this )?(?:steps?|button|click|control|first part|last step) (?:worked|changed|was right|were right)|(?:that|it) (?:only |partly )worked|almost|partly|not quite|(?:that|it|the steps) (?:worked|changed|opened)(?:,? but (?:it |that )?(?:didn't (?:work|finish|play)|wasn't enough|isn't finished|isn't playing|didn't finish the job)))$");
                    // The same phrase may be the name of the control being
                    // disputed. Keep the receipt and ask for an explicit choice.
                    bool append = answer == "append a step";
                    int hint;
                    bool ambiguous = missing && !append && card.ReferencedStep(WithoutWakeName(said), out hint) != 0;
                    missing |= append;
                    if (missing && !ambiguous && !Question(said))
                    {
                        routed = ticket;
                        if (previous.Disputed)
                        {
                            question = "You flagged an existing control. Review that correction before adding another step.";
                            return true;
                        }
                        if (!SiteLessons.MissingStep(previous, priorProfile, now))
                        {
                            question = "That example is no longer current. I left it alone.";
                            return true;
                        }
                        int verified = card.Transitions().Length;
                        if (verified >= SiteLessons.MaxSteps)
                        {
                            question = "I've flagged the unfinished result. This blueprint already has eight steps. Review it in Apps and sites.";
                            return true;
                        }
                        selectionTurn = ticket;
                        lessonDestination = priorDestination;
                        lessonProfile = priorProfile;
                        progress = new SiteLessons.Progress(previous.Session) {
                            Card = card, Verified = verified, Generation = previous.Generation, Receipt = previous.Receipt,
                            Window = previous.Window, Tab = previous.Tab, At = previous.At, Issued = true, Appending = true
                        };
                        question = "I'll keep the steps that worked. What should change at step " + (verified + 1) +
                            "? Describe the labels, or point to the next control and say 'I'll show you'.";
                        return true;
                    }
                    bool resultQuestion = previous.Reported && previous.ClarifyingResult;
                    bool asked = previous.Asked || previous.ClarifyingReport || resultQuestion;
                    bool yes = asked && Regex.IsMatch(answer, @"^(yes|yeah|yep)$") ||
                        Regex.IsMatch(answer, @"^(?:yes[, ]+)?(?:that|it) (?:worked|was right|did it)$");
                    bool wrong = asked && Regex.IsMatch(answer, @"^(no|nope)$") ||
                        Regex.IsMatch(answer, @"^(?:no[, ]+)?(?:(?:that|it) (?:didn't work|didn't play|isn't playing|was wrong)|(?:(?:that was|you clicked) (?:the )?)?wrong (?:button|control|step))$");
                    bool wrongStep = wrong && Regex.IsMatch(answer, @"wrong (?:button|control|step)$");
                    bool wrongItem = previous.Reported && Regex.IsMatch(answer,
                        @"^(?:(?:no|yes)[, ]+)?(?:(?:the (?:steps|controls) (?:worked|were right)|(?:it|that) worked)[, ]+(?:but )?)?" +
                        @"(?:(?:(?:that|it) (?:was|opened)|you (?:opened|picked|selected|chose)) )?(?:the )?wrong (?:one|item|result|selection|target|song|file|page|video)$");
                    bool itemReply = resultQuestion && Regex.IsMatch(answer, @"^(?:the )?(?:item|result|selection|target)$");
                    if ((wrongItem || itemReply) && !Question(said) &&
                        card.ReferencedStep(WithoutWakeName(said), out hint, true) == 0)
                    {
                        routed = ticket;
                        bool recorded = SiteLessons.WrongItem(previous, priorProfile, now);
                        if (recorded)
                        {
                            finishedTask = new SiteLessons.Finished(previous);
                            finishedTurn = itemTurn = ticket;
                            missedItem = previous.ItemRestriction();
                            askedForSelection = false;
                        }
                        question = recorded
                            ? "That item was wrong. I'll leave the steps available. Which item did you want? To choose it, say something like 'select the second result'."
                            : "That example is no longer current. I left it alone.";
                        return true;
                    }
                    bool aboutSteps = resultQuestion && Regex.IsMatch(answer, @"^(?:the )?(?:steps?|procedure|controls?)$");
                    if (resultQuestion && Regex.IsMatch(answer, @"^(?:the )?(?:steps?|procedure|controls?) (?:were|was) wrong$"))
                        wrong = wrongStep = true;
                    bool clarifying = previous.ClarifyingReport;
                    bool bareNumber = (previous.ChoosingStep || clarifying || resultQuestion) && Regex.IsMatch(answer, @"^(?:one|two|three|four|five|six|seven|eight|[0-9]{1,2})$");
                    if (bareNumber) answer = "step " + answer;
                    Match number = Regex.Match(answer, @"^(?:the )?step (one|two|three|four|five|six|seven|eight|[0-9]{1,2})(?: was (?:wrong|incorrect))?$");
                    // Command fillers can be part of a label ("Play now").
                    int possible = 0;
                    // Before a verdict only a number can identify the step.
                    // Matching a label alone must leave fresh commands alone.
                    int reference = number.Success || previous.ChoosingStep || resultQuestion && !wrong && !wrongItem && !itemReply
                        ? card.ReferencedStep(WithoutWakeName(said), out possible, number.Success) : 0;
                    int stepNumber = 0;
                    if (number.Success && !int.TryParse(number.Groups[1].Value, out stepNumber))
                        stepNumber = Array.IndexOf(new[] { "", "one", "two", "three", "four", "five", "six", "seven", "eight" }, number.Groups[1].Value);
                    if (number.Success && reference > 0 && reference != stepNumber) reference = -1;
                    bool numberedReport = number.Success && (clarifying || resultQuestion || answer.Contains(" was "));
                    bool invalidNumber = number.Success && (reference < 0 || stepNumber < 1 || stepNumber > card.Transitions().Length);
                    // They might name a control before telling us which step failed. Keep the receipt until then.
                    // A yes or no could refer to the suggested step number or the original result.
                    int clue = previous.Reported && !number.Success && !yes && !wrong && !partial && !missing
                        ? card.ReportedStep(WithoutWakeName(said)) : 0;
                    // A negative reply can mean the method worked on the wrong
                    // item. Ask without spending the receipt or extending its life.
                    if (previous.Reported && !clarifying && (wrong && !wrongStep || wrongItem || itemReply ||
                        resultQuestion && (aboutSteps || yes || partial || reference < 0 && !number.Success)))
                    {
                        routed = ticket;
                        if (!SiteLessons.AwaitingVerdict(previous, priorProfile, now))
                        {
                            question = "That example is no longer current. I left it alone.";
                            return true;
                        }
                        selectionTurn = ticket;
                        progress = previous;
                        previous.ClarifyingResult = true;
                        question = aboutSteps ? "Was a step missing or wrong? Give the step number or say 'one more step'." :
                            reference < 0 && possible > 0 ? "Did you mean step " + possible + "? Say the step number to confirm." :
                            "Was it the wrong item, a wrong step or a missing step? You can name a control or give its number.";
                        return true;
                    }
                    if (clue != 0 || previous.Reported && numberedReport && invalidNumber ||
                        clarifying && (yes || wrong || partial || number.Success && Question(said)))
                    {
                        routed = ticket;
                        if (!SiteLessons.AwaitingVerdict(previous, priorProfile, now))
                        {
                            question = "That example is no longer current. I left it alone.";
                            return true;
                        }
                        previous.ClarifyingReport = true;
                        selectionTurn = ticket;
                        progress = previous;
                        question = (clue > 0 ? "That sounds like step " + clue + ". " : "") +
                            "Which step should I flag? Say the step number.";
                        return true;
                    }
                    if (missing || partial || (previous.ChoosingStep ? number.Success || reference != 0 :
                        previous.Reported && (yes || wrong || numberedReport || resultQuestion && reference > 0)))
                    {
                        routed = ticket;
                        bool conflicting = yes && Regex.IsMatch(WithoutWakeName(said), @"\b(no|nope|nah)\b", RegexOptions.IgnoreCase);
                        bool uncertain = ambiguous || partial || conflicting || Question(said) || reference < 0 || invalidNumber;
                        if (previous.ChoosingStep || uncertain)
                        {
                            if (priorProfile != SkillsPaths.Data ||
                                !previous.Current(SiteLessons.EnabledCard(card.Destination, card.Action), now))
                            {
                                question = "That example is no longer current. I left it alone.";
                                return true;
                            }
                            if (uncertain)
                            {
                                // Preserve the same receipt and deadline. Asking a
                                // question cannot confirm, reject or edit a card.
                                selectionTurn = ticket;
                                progress = previous;
                                if (!previous.ChoosingStep) previous.Asked = true;
                                if (!previous.Reported && !previous.ChoosingStep)
                                {
                                    lessonDestination = priorDestination;
                                    lessonProfile = priorProfile;
                                }
                                question = ambiguous ? "That could name a control. Say which step was wrong, like 'step two was wrong', or say 'append a step'." :
                                    !previous.Reported && missing ? "If a step is missing, say 'one more step'." :
                                    partial || conflicting ? "Did that achieve your goal? If something is missing, say 'one more step'." :
                                    !previous.ChoosingStep ? "Did that blueprint do what you wanted?" :
                                    possible > 0 ? "Did you mean step " + possible + "? Say the step number to confirm or correct me." :
                                    "I'm not sure which step you mean. Say the step number, like 'step two'.";
                                return true;
                            }
                        }
                        else if (!SiteLessons.Verdict(previous, priorProfile, now, yes))
                        {
                            question = "That example is no longer current. I left it alone.";
                            return true;
                        }
                        if (!previous.ChoosingStep && yes)
                        {
                            finishedTask = new SiteLessons.Finished(previous);
                            finishedTurn = ticket;
                            question = "Thanks. That worked for this request.";
                            return true;
                        }
                        int count = card.Transitions().Length;
                        int step = number.Success ? stepNumber : count == 1 ? 1 : reference;
                        selectionTurn = ticket;
                        progress = new SiteLessons.Progress(previous.Session) {
                            Card = card, Verified = step - 1, Generation = previous.Generation, Receipt = previous.Receipt,
                            Window = previous.Window, Tab = previous.Tab, At = previous.At, Issued = true,
                            Disputed = previous.Disputed || number.Success || reference > 0 || wrongStep,
                            ChoosingStep = step < 1 || step > count
                        };
                        if (progress.ChoosingStep)
                            question = "Which step needs fixing? Name the control or give its number from 1 to " + count + "." +
                                (progress.Disputed ? "" : " If a step is missing, say 'one more step'.");
                        else
                        {
                            lessonDestination = priorDestination;
                            lessonProfile = priorProfile;
                            question = "I've flagged step " + step + ". What should the button change from and to? You can also point and say 'I'll show you'." +
                                (count == 1 && !progress.Disputed ? " If the step was right but incomplete, say 'one more step'." : "");
                        }
                        return true;
                    }
                }
                bool demonstrate = follow && destinationHint != null && Regex.IsMatch(text,
                    @"^(?:i'll|i will|let me) show you(?: how)?$", RegexOptions.IgnoreCase);
                bool describing = (follow && destinationHint != null || start != null && start.ExplainOn != null) &&
                    Regex.IsMatch(text, @"^(?:it|the label|the button) changes from ", RegexOptions.IgnoreCase);
                // The normal command parser removes leading fillers and "no,".
                // Don't turn those words or a tentative offer into permission.
                if (demonstrate || describing || start != null && start.Ticket + 1 == ticket &&
                    Regex.IsMatch(text, @"^(?:yes[, ]+)?(?:check|compare|see) ", RegexOptions.IgnoreCase))
                {
                    bool declined = Regex.IsMatch(WithoutWakeName(said),
                        @"^\s*(?:(?:now|actually|instead|um+|uh+|yeah)[ ,]+)*(?:no|nope|nah)\b", RegexOptions.IgnoreCase);
                    if (declined || (demonstrate || describing) && Question(said))
                    {
                        routed = ticket;
                        question = "I left that example alone.";
                        return true;
                    }
                }
                bool resume = Regex.IsMatch(text, @"^(?:continue|resume|pick up) (?:my |the |that )?(?:paused )?blueprint$", RegexOptions.IgnoreCase);
                var waiting = pausedBlueprint;
                if (resume) pausedBlueprint = null;
                if (waiting != null && Regex.IsMatch(text,
                    @"^(?:stop|cancel|forget|drop|leave) (?:my |the |that )?(?:paused )?blueprint(?: alone)?$", RegexOptions.IgnoreCase))
                {
                    pausedBlueprint = null;
                    routed = ticket;
                    question = "I left that sequence alone.";
                    return true;
                }
                // Normalisation strips question marks and can drop a leading
                // "no,". Neither can authorise dispatch, including after a recap.
                if (resume && (Question(said) || Regex.IsMatch(WithoutWakeName(said),
                    @"\b(?:no|nope|nah|not|never|stop|cancel|don['’]?t)\b", RegexOptions.IgnoreCase)))
                {
                    question = "I left that sequence alone.";
                    return true;
                }
                if (correction != null || justSelected)
                {
                    if (correction != null && askedForSelection && Regex.IsMatch(Hands.Asked(said),
                        @"^(?:yes|yep|yeah|sure|ok|okay|good|do it)$", RegexOptions.IgnoreCase))
                    {
                        routed = ticket;
                        question = "I left the results alone. Start a new request with the app or site and the item.";
                        return true;
                    }
                    // A browser may precede the verb. Use the same command
                    // boundary as the selector, keeping the original refusal.
                    string request = text;
                    if (BrowserFor(ref request) != null) request = Hands.Asked(request);
                    bool again = retry || Hands.RepeatRequest(said, request, true) ||
                        Regex.IsMatch(request, @"^(?:(?:click|play|select|try|do) (?:it|that|this|that one)|(?:click|play|select) .+ (?:again|once more|one more time))(?: again| once more| one more time)?$", RegexOptions.IgnoreCase);
                    // CommandText can strip a negative after a polite opener.
                    // Check before processing a named site or a generic retry.
                    string original = Hands.Asked(WithoutWakeName(said));
                    bool decline = Regex.IsMatch(original,
                        @"^\s*(?:(?:please|um+|uh+|yeah|now|actually|instead)[ ,]+)*(?:no|nope|nah|not|never|stop|cancel|don['’]?t)\b",
                        RegexOptions.IgnoreCase);
                    // A tentative question about playback or selection must
                    // not fall through to the separate media shortcut parser.
                    string mediaAction, level;
                    bool spotify;
                    if (again || (Question(said) || decline) &&
                        (Regex.IsMatch(request, @"^(?:(?:click|select|play)\b|(?:run|use) .+ blueprint$|(?:the )?(?:first|second|third|top)\b)", RegexOptions.IgnoreCase) ||
                         Hands.Loudness(request, out mediaAction, out level, out spotify)))
                    {
                        routed = ticket;
                        question = again && !decline ? "I won't repeat that click. Start a new request with the app or site and the item." :
                            "I left the results alone.";
                        return true;
                    }
                }
                if (Regex.IsMatch(text, @"^(?:(?:no|nope|nah|never|do not|don['’]?t)[ ,]+)?" +
                    @"(?:(?:check|test|preview) (?:my|this|that|the) (?:last |unsaved )?example(?: here)?|does (?:this|that) match (?:my|the) example)$", RegexOptions.IgnoreCase))
                {
                    if (Regex.IsMatch(WithoutWakeName(said), @"\b(?:no|nope|nah|not|never|stop|cancel|don['’]?t)\b", RegexOptions.IgnoreCase))
                    {
                        routed = ticket;
                        question = "I left the example alone.";
                        return true;
                    }
                    var pendingExample = SiteLessons.ExampleRead.Preview(ticket, now);
                    if (pendingExample == null && !Regex.IsMatch(text, @"\bunsaved\b| here$", RegexOptions.IgnoreCase))
                        return false;
                    routed = ticket;
                    if (pendingExample == null)
                    {
                        question = "I don't have a fresh demonstration to check. I left the screen alone.";
                        return true;
                    }
                    tool = "look_at_screen";
                    offered = args = new ToolArguments { Asked = said, Focus = "Check the observed example without input.", Study = pendingExample };
                    return true;
                }
                if (Regex.IsMatch(said, @"^\s*no\b", RegexOptions.IgnoreCase))
                {
                    if (!afterSwitch || !Regex.IsMatch(text, @"^(?:click|select|play)\b|^(?:use|run) .+ blueprint$", RegexOptions.IgnoreCase))
                        return false;
                    routed = ticket;
                    question = "I left the page alone.";
                    return true;
                }
                Match check = Regex.Match(text, @"^(?:check|test|preview) (?:my |the )?(?<name>[\p{L}\p{N}][\p{L}\p{N} _-]{0,49}) blueprint(?: here)?$", RegexOptions.IgnoreCase);
                if (check.Success)
                {
                    routed = ticket;
                    tool = "look_at_screen";
                    var preview = new SiteLessons.ExampleRead(ticket, now, check.Groups["name"].Value.Trim(), null, null) { CheckOnly = true };
                    offered = args = new ToolArguments { Asked = said, Focus = "Check the first control without input.", Study = preview };
                    return true;
                }
                // Only a verified destination may accept a manual fallback.
                // Describing it grants no further observation or click.
                if (start != null && start.ExplainOn != null && ticket == start.Ticket + 1 &&
                    start.Current(now) && SiteLessons.Offer(start.Profile, start.ExplainOn, start.Action, text, now, start.Correction))
                {
                    routed = ticket;
                    question = "I drafted your description in Apps and sites. Review it before enabling it.";
                    return true;
                }
                // This vocabulary belongs only to the next reply to a
                // private demonstration. It never enables or runs the card.
                bool comparing = start != null && !start.Finish && start.ExplainOn == null && start.Before != null;
                bool finish = comparing && Regex.IsMatch(text,
                    @"^(?:yes[, ]+)?(?:(?:check|compare|see) what changed(?: on (?:the|that|this) (?:button|item|control|row|toggle))?|check (?:it|the result))$",
                    RegexOptions.IgnoreCase);
                if (comparing && !start.Prompted && start.Ticket + 1 == ticket && start.Current(now) &&
                    Regex.IsMatch(text, @"^(?:done|i(?:'m| am) done|i (?:just )?(?:clicked|selected|pressed|toggled) (?:it|that)|what changed)$",
                        RegexOptions.IgnoreCase))
                {
                    // Reporting an action never grants a second screen read.
                    // A generic yes could refer to something else.
                    routed = ticket;
                    example = new SiteLessons.ExampleRead(start, ticket, false);
                    question = "Should I compare that control? Say 'check it' to compare or 'never mind' to stop.";
                    return true;
                }
                if (finish || demonstrate || teach.Success)
                {
                    routed = ticket;
                    if (!SiteLessons.Private || demonstrate && (profileHint != SkillsPaths.Data ||
                        previous != null && !previous.Fresh(now)) ||
                        finish && (start == null || start.Ticket + 1 != ticket || start.Before == null || !start.Current(now)))
                    {
                        question = "I don't have a current private example. Point to a button and say 'learn my inspect blueprint' to start.";
                        return true;
                    }
                    var study = finish ? new SiteLessons.ExampleRead(start, ticket, true) :
                        new SiteLessons.ExampleRead(ticket, now, demonstrate ?
                            (string.IsNullOrEmpty(selectionAction) ? "select result" : selectionAction) :
                            teach.Groups["action"].Value.ToLowerInvariant(),
                            demonstrate ? destinationHint : null, demonstrate ? previous : null);
                    tool = "look_at_screen";
                    offered = args = new ToolArguments { Asked = said, Focus = "Check one control for a private example.", Study = study };
                    return true;
                }
                if (follow && destinationHint != null && SiteLessons.Offer(profileHint, destinationHint, selectionAction, text, now, previous))
                {
                    routed = ticket;
                    question = "I drafted that control in Apps and sites. Review it before saving and enabling it.";
                    return true;
                }
                if (describing && (previous != null && previous.Appending ||
                    start != null && start.Correction != null && start.Correction.Appending))
                {
                    routed = ticket;
                    question = "I couldn't verify one new, distinct step for this sequence. Nothing was saved.";
                    return true;
                }
                // No repeat wording can rewind a reviewed card. Even if the
                // result was lost, require an explicit fresh request by name.
                if (resume || retry && (selectionLesson || previous != null))
                {
                    routed = ticket;
                    if (resume && !follow && previous == null && waiting != null && waiting.Profile == SkillsPaths.Data &&
                        privateTurn != null && privateTurn() && waiting.Task.CanContinue(waiting.Task.Card, now))
                    {
                        previous = waiting.Task;
                        selectionBrowser = waiting.Browser;
                        selectionLesson = true;
                        selectionAction = previous.Card.Name;
                        priorProfile = waiting.Profile;
                        priorDestination = previous.Card.Destination;
                    }
                    if (previous == null || !resume || !previous.CanContinue(previous.Card, now) || priorProfile != SkillsPaths.Data ||
                        previous.PartialId != null && SiteLessons.Recap(previous, priorProfile, now) == null)
                    {
                        if (follow && destinationHint != null)
                        {
                            selectionTurn = ticket;
                            progress = previous;
                            lessonDestination = destinationHint;
                            lessonProfile = profileHint;
                        }
                        question = previous != null && !resume && previous.CanContinue(previous.Card, now)
                            ? "I verified " + previous.Verified + (previous.Verified == 1 ? " step" : " steps") + ". Say 'continue my blueprint' to check the next one."
                            : "I can't safely continue that sequence. Can you show me what changed?";
                        return true;
                    }
                    selectionTurn = ticket;
                    tool = "use_computer";
                    offered = args = new ToolArguments { Asked = said, Browser = selectionBrowser,
                        SelectionLesson = true, SelectionProgress = previous, SelectionAction = selectionAction,
                        SelectionSession = previous.Session,
                        ExpectedDestination = priorDestination, ExpectedProfile = priorProfile,
                        Task = "Continue the requested blueprint after rechecking the last visible change." };
                    return true;
                }
#endif
                if (!afterSwitch && Regex.IsMatch(said, @"^\s*no\b", RegexOptions.IgnoreCase)) return false;
                string named = BrowserFor(ref text);
                if (named != null) text = Hands.Asked(text);
#if !CROSS
                bool description = correction != null && Regex.IsMatch(text, @"^(?:i meant|i wanted) (?:the )?(?:first|top|second|third) (?:one|result|item)$", RegexOptions.IgnoreCase);
                if (description) text = Regex.Replace(text, @"^i (?:meant|wanted) ", "", RegexOptions.IgnoreCase);
                // Only an ordinal on the preceding results page can turn
                // "open" into a selection. App and site names keep their route.
                bool openResult = fromSearch && Regex.IsMatch(text,
                    @"^(?:just )?(?:open|go with) (?:the )?(?:first|top|second|third) (?:one|result)(?: containing .{1,57})?$", RegexOptions.IgnoreCase);
                if (openResult)
                    text = Regex.Replace(text, @"^(?:just )?(?:open|go with) ", "select ", RegexOptions.IgnoreCase);
                if (follow || fromSearch || correction != null)
                    text = Regex.Replace(text, @"^((?:click (?:on )?|select |play )?(?:the )?(?:first|top|second|third)) one(?=$| (?:that says|containing|called|named|with) )", "$1 result", RegexOptions.IgnoreCase);
#endif
                const string item = @"(?:video|stream|channel|result|track|song|episode|clip|link|item)";
                // A quoted or qualified label is data to match in the visible
                // list. Never pass it to a general computer job as instructions.
                Match qualifier = Regex.Match(text, @"^(?<request>.+? " + item + @") (?:that says|containing|called|named|with) (?<words>.{1,57})$", RegexOptions.IgnoreCase);
                if (qualifier.Success) text = qualifier.Groups["request"].Value;
                Match pick = Regex.Match(text, @"^(?<verb>click (?:on )?|select |play (?:me )?)?(?<choice>(?:the )?(?:first|top|second|third) " +
                    item + @"|one of (?:the |these )?" + item + @"s|(?:a |an |any |this |that |the )?" + item +
                    @")(?: at the top)?(?: (?:on|in) (?<site>[a-z0-9][a-z0-9.-]*))?(?: to play(?: it)?)?$", RegexOptions.IgnoreCase);
                Match lesson = Regex.Match(text, @"^(?:use|run) (?:my |the )?(?<action>[\p{L}][\p{L}\p{N} _-]{0,31}) blueprint$", RegexOptions.IgnoreCase);
                bool play = pick.Success && pick.Groups["verb"].Value.StartsWith("play ", StringComparison.OrdinalIgnoreCase);
                string filter = qualifier.Success ? qualifier.Groups["words"].Value : null;
                bool byTitle = false;
                if (!pick.Success && !lesson.Success && !retry && (named != null || follow || fromSearch || afterSwitch || recentBrowser != null))
                {
                    Match title = Regex.Match(text, @"^click (?:on )?(?<title>[\p{L}\p{N}][\p{L}\p{N} '-]{2,56})$", RegexOptions.IgnoreCase);
                    if (title.Success && !Regex.IsMatch(text, @"\b(?:and|then|instead|not|don't|cancel|search bar|address bar)\b", RegexOptions.IgnoreCase))
                    {
                        filter = title.Groups["title"].Value;
                        byTitle = true;
                    }
                }
                string choice = byTitle ? "the matching result" : pick.Groups["choice"].Value.ToLowerInvariant();
                bool ordinal = fromSearch && Regex.IsMatch(choice, @"^(?:the )?(?:first|top|second|third) ");
                bool correctingItem = false;
#if !CROSS
                bool resultRow = ordinal && !pick.Groups["site"].Success && choice.EndsWith(" result", StringComparison.Ordinal);
                if (resultRow && filter == null) filter = resultWords;
                // A direct request may delegate a choice.
                // Keep numbered, qualified and tentative choices on the
                // confirmation path. Dispatch must still check the same page.
                bool delegated = fromSearch && !detached && source != null && named == null &&
                    pick.Success && !qualifier.Success && !pick.Groups["site"].Success &&
                    Regex.IsMatch(choice, @"^one of (?:the |these )?(?:videos|streams|tracks|songs|episodes|clips)$") &&
                    Regex.IsMatch(WithoutWakeName(said),
                        @"^\s*(?:(?:um+|uh+|please)[, ]+)*(?:can|could|would) you (?:please )?(?:click (?:on )?|select )" +
                        Regex.Escape(choice) + @"(?:,? please)?\s*\?\s*$", RegexOptions.IgnoreCase);
                if (fromSearch && (byTitle || pick.Success && (ordinal || pick.Groups["verb"].Success)) &&
                    (Question(said) && !delegated || DeclinedSearch(said) || openResult || resultWords != null))
                {
                    bool here = !detached && source != null && source.ObservedResult(SkillsPaths.Data, now) &&
                        privateTurn != null && privateTurn() && Security.On(Security.Mouse) &&
                        (named == null || Hands.BrowserName(named) == Hands.BrowserName(source.Browser));
                    if (!here || Question(said) || DeclinedSearch(said) ||
                        resultWords != null && !pick.Groups["site"].Success && filter == null)
                    {
                        routed = ticket;
                        bool containing = !qualifier.Success || qualifier.Value.StartsWith(
                            qualifier.Groups["request"].Value + " containing ", StringComparison.OrdinalIgnoreCase);
                        if (here && !DeclinedSearch(said) && resultRow && !play && containing)
                        {
                            question = "Should I select " + choice +
                                (filter == null ? " on this results page?" : " among the matching titles?");
                            unclearSite = new SiteQuestion { Turn = ticket, At = now, Prompt = question,
                                ResultChoice = choice, ResultWords = filter, Current = privateTurn };
                            nextSource = source;
                            sourceTurn = ticket;
                        }
                        else
                        {
                            // An unresolved choice cannot authorize a generic
                            // click in whatever window happens to be in front.
                            detachedTurn = ticket + 1;
                            question = "I left the results alone. Please name the site and item again.";
                        }
                        return true;
                    }
                }
                // Check original refusals only after recognising a selection.
                // A general question about games is still conversation.
                if (afterSwitch && (byTitle || lesson.Success || pick.Success && pick.Groups["verb"].Success) &&
                    (Question(said) || Regex.IsMatch(Hands.Asked(WithoutWakeName(said)),
                        @"^(?:(?:please|um+|uh+|yeah|okay|ok|now|actually|instead)[ ,]+)*(?:no|nope|nah|not|never|stop|cancel|don['’]?t)\b",
                        RegexOptions.IgnoreCase)))
                {
                    routed = ticket;
                    question = "I left the page alone.";
                    return true;
                }
                // A noun phrase answers which one. Require a fresh verb to act.
                // An explicit new site or application remains a separate task.
                if (correction != null && named == null && !lesson.Success && !pick.Groups["site"].Success &&
                    (byTitle || pick.Success && !(play && Regex.IsMatch(choice, @"^(?:a |any )?(?:song|track)$"))))
                {
                    routed = ticket;
                    if (privateTurn == null || !privateTurn() || priorDestination == null ||
                        !correction.Current(priorProfile, now) || !privateTurn())
                    {
                        question = "That result is no longer current. Which app or site should I use?";
                        return true;
                    }
                    if (!byTitle && (!pick.Groups["verb"].Success || filter == null &&
                        !Regex.IsMatch(choice, @"^(?:the )?(?:first|top|second|third) ")))
                    {
                        if (!askedForSelection)
                        {
                            missedItem = correction;
                            itemTurn = ticket;
                            askedForSelection = true;
                        }
                        question = missedItem != null
                            ? "I haven't clicked anything. Say 'select the second result' or 'select the item called' followed by its title."
                            : "I haven't clicked anything. That correction ended. Start a new request with the app or site and the item.";
                        return true;
                    }
                    // The question asks for a position among the matching
                    // titles. An ordinal alone must never widen that list.
                    if (titleReply && filter == null)
                    {
                        if (string.IsNullOrWhiteSpace(selectionWords))
                        {
                            question = "I lost the title. Start a new request with the app or site and the item.";
                            return true;
                        }
                        filter = selectionWords;
                    }
                    correctingItem = true;
                    retry = false;
                }
#endif
                if (!retry && !lesson.Success && !byTitle && (!pick.Success || !pick.Groups["verb"].Success && !follow && !ordinal ||
                    play && Regex.IsMatch(choice, @"^(?:a |any )?(?:song|track)$") ||
                    !play && !follow && choice.IndexOf(' ') < 0)) return false;
                routed = ticket;
                bool continuing = correctingItem || retry || follow && named == null && !lesson.Success && !pick.Groups["site"].Success;
#if !CROSS
                // A switch supplies a constraint only after the ordinary
                // selector has recognised an independent instruction.
                bool switchChoice = afterSwitch && (switched == null ||
                    switched.AppliesTo(pick.Groups["site"].Value.ToLowerInvariant()));
                if (switchChoice)
                {
                    if (switched == null || switched.Source == null || privateTurn == null ||
                        !privateTurn() || !switched.Current || !switched.Source.CurrentSwitch(SkillsPaths.Data, now) ||
                        named != null && Hands.BrowserName(named) != Hands.BrowserName(switched.Source.Browser))
                    {
                        question = "I couldn't verify the page after switching. Can you show me the right tab?";
                        return true;
                    }
                    source = switched.Source;
                    named = source.Browser;
                }
                bool searchChoice = fromSearch && !lesson.Success && !pick.Groups["site"].Success;
                if (detached && searchChoice)
                {
                    question = "The previous selection ended. Which app or site should I use now?";
                    return true;
                }
                if (searchChoice && named == null) recentBrowser = source.Browser;
#endif
                if (continuing && (priorDestination == null || priorProfile == null))
                {
                    question = "I couldn't verify the last window. Which app or site should I use?";
                    return true;
                }
#if !CROSS
                bool sameChoices = follow && !selectionLesson && !lesson.Success && selectionOutcome != SeedOutcome.Confirmed &&
                    (named == null || string.Equals(selectionBrowser, named, StringComparison.OrdinalIgnoreCase)) &&
                    (!pick.Groups["site"].Success || priorDestination != null &&
                        MatchesDestination(priorDestination, pick.Groups["site"].Value.ToLowerInvariant()));
                if (!retry && !sameChoices) ForgetChoices();
                bool full = triedChoices.Full;
                string requested = ChoiceKey(choice, filter);
                if (retry ? selectionIssued || heldChoice != null :
                    full || heldChoice != null && requested == heldChoice || triedChoices.Contains(requested))
                {
                    if (choiceMusic != null && choiceMusic.Site == site) active = searched = true;
                    selectionTurn = sourceTurn = ticket;
                    nextSource = source;
                    lessonDestination = priorDestination;
                    lessonProfile = priorProfile;
                    question = full ? "I'm out of clear choices. Can you show me the right control or start a fresh search?" :
                        "I already tried that control. Which other result should I use, or can you show me what changes?";
                    return true;
                }
#endif
                if (retry && SeedEvaluation.Next(selectionOutcome, SeedFollowUp.Retry, !selectionRetry) == SeedResponse.Clarify)
                {
                    question = "I couldn't verify that change. Can you show me the control and what changes after you use it?";
                    return true;
                }
                if (!retry)
                {
                    string destination = pick.Groups["site"].Value.ToLowerInvariant();
                    selectionWords = filter;
                    selectionLesson = lesson.Success;
                    selectionSite = destination.Length == 0 ? (follow && named == null ? selectionSite : null) : destination;
                    selectionBrowser = correctingItem ? null : named ?? (selectionSite != null && !string.IsNullOrEmpty(destination) ? null :
                        follow ? selectionBrowser : recentBrowser);
                    selectionChoice = lesson.Success ? lesson.Groups["action"].Value.ToLowerInvariant() : choice;
                    selectionAction = lesson.Success ? selectionChoice : play && selectionWords == null && Regex.IsMatch(choice, @"^(?:(?:this|that|the) )?(?:video|stream|clip|episode|track|song)$") ? "play" : "";
                }
                selectionTurn = ticket;
#if !CROSS
                selectedCorrection = correctingItem;
                previousChoiceAt = selectionAt;
#endif
                selectionAt = now;
                selectionRetry = retry;
                selectionOutcome = SeedOutcome.Unknown;
                tool = "use_computer";
                string target = selectionAction.Length > 0 ? "the " + selectionAction + " control" : selectionChoice;
                offered = args = new ToolArguments { Asked = said, Browser = selectionBrowser,
#if !CROSS
                    SelectionSession = selectionLesson || !string.IsNullOrEmpty(selectionAction) ? new SiteLessons.ReviewSession() : null,
                    ItemRestriction = correctingItem ? correction : null,
                    CanClarifyItem = correctingItem && !askedForSelection,
                    CorrectedPosition = !correctingItem && !resultRow ? -1 : Regex.IsMatch(choice, @"^(?:the )?(?:first|top) ") ? 1 :
                        Regex.IsMatch(choice, @"^(?:the )?second ") ? 2 : Regex.IsMatch(choice, @"^(?:the )?third ") ? 3 : 0,
                    EarlierChoices = selectionLesson ? null : triedChoices,
                    ExpectedSource = continuing || searchChoice || switchChoice ? source : null,
                    CheckPlayback = (continuing || searchChoice) && choiceMusic != null,
#endif
                    ExpectedDestination = continuing ? priorDestination : null, ExpectedProfile = continuing ? priorProfile : null,
                    SelectionWords = selectionWords, SelectionAction = selectionAction, SelectionSite = selectionSite, SelectionLesson = selectionLesson,
                    Task = selectionLesson ? "Run the enabled " + selectionAction + " blueprint here, checking each step before continuing." :
                        "Inspect the visible items in " + (selectionBrowser ?? "the current window") +
                        ". Click " + target + " once. Keep the current order. Skip ads and paid items. " +
                        "Do not search, scroll or switch sites. If unclear, stop and ask. Verify the player or requested change." };
                priorDestination = priorProfile = null;
                return true;
            }

            internal bool Route(int ticket, string said, DateTime now, bool playlist, out string tool, out ToolArguments args, out string question,
                Func<bool> keepSearch = null, bool followingSearch = false)
            {
                lock (this)
                {
#if MUSIC_TRIAL
                    if (Fixture != null) { playlist = Fixture.Playlist; now = now.AddMinutes(Fixture.Minutes); }
#endif
                    if (last != default(DateTime) && (now < last || now - last > TimeSpan.FromMinutes(10))) Clear(expiredSearch: true);
                    approval = null;
                    var previousChoice = ticket == turn + 1 ? pendingAlternative : null;
                    pendingAlternative = null;
                    turn = ticket;
                    routed = -1;
                    offered = null;
                    resultSeen = false;
                    confirmingSite = null;
#if !CROSS
                    returningTopic = null;
                    returningTask = 0;
                    TrimSearches(now);
#endif
                    tool = question = null;
                    args = null;
                    // Only the very next turn may supply the destination.
                    // Consume it before any early return or new command.
#if !CROSS
                    var window = pendingSwitch;
                    pendingSwitch = null;
#endif
                    SiteQuestion held = unclearSite;
                    unclearSite = null;
                    string resultWords = null;
#if !CROSS
                    bool answeringChoice = held != null && held.ResultChoice != null && ticket == held.Turn + 1;
                    bool answeringVisit = held != null && held.Visit != Job.ResultVisit.None && ticket == held.Turn + 1;
#endif
                    if (held != null && (ticket != held.Turn + 1 || now < held.At || now - held.At > Hands.PushWindow ||
                        keepSearch == null || !keepSearch() || !held.Current())) held = null;
                    bool recent = active && now - last <= TimeSpan.FromMinutes(4);
                    bool failedSkip = (skipResult == SeedOutcome.Failed || skipResult == SeedOutcome.Unknown)
                        && now >= last && now - last <= TimeSpan.FromMinutes(4);
                    bool retry = recent && uncertain, answering = choosing && now - last <= Hands.PushWindow;
                    string attempted = now - last <= Hands.PushWindow ? failedSite : null;
                    string failed = failedQuery, failedIn = failedBrowser, pending = answering ? pendingTopic : null;
                    string answerSite = answering ? pendingSite : null, answerBrowser = answering ? pendingBrowser : null;
                    failedSite = failedQuery = failedBrowser = pendingTopic = pendingSite = pendingBrowser = null;
#if !CROSS
                    Guid priorAttempt = pendingAttempt;
                    pendingAttempt = Guid.Empty;
#endif
                    bool answerPlayback = answering && pendingPlay;
                    pendingPlay = false;
                    bool retryPlayer = attempted != null && failedPlayer;
                    bool wasPlayer = recent && player;
                    active = choosing = uncertain = player = failedPlayer = false;
                    const RegexOptions ignore = RegexOptions.IgnoreCase;
                    string text = CommandText(said);
#if !CROSS
                    if (pausedBlueprint != null && (pausedBlueprint.Profile != SkillsPaths.Data ||
                        !pausedBlueprint.Task.CanContinue(pausedBlueprint.Task.Card, now))) pausedBlueprint = null;
#endif
                    if (Cancelled(text))
                    {
                        Clear();
                        return false;
                    }
#if !CROSS
                    if (answeringVisit)
                    {
                        if (AnswerVisit(held, ticket, said, out question)) return true;
                        held = null;
                    }
                    if (answeringChoice)
                    {
                        var promptChoice = held;
                        held = null;
                        if (promptChoice == null || !promptChoice.PromptShown || sourceTurn != ticket - 1 ||
                            nextSource == null || !nextSource.ObservedResult(SkillsPaths.Data, now))
                            detachedTurn = ticket;
                        else resultWords = promptChoice.ResultWords;
                        string reply = Hands.Asked(WithoutWakeName(said));
                        bool accept = Regex.IsMatch(reply, @"^(?:yes|yeah|yep|sure|go ahead|select it|open it)(?:[, ]+(?:please|go ahead))?$", ignore);
                        if (accept || DeclinedSearch(said))
                        {
                            if (!accept || Question(said) || detachedTurn == ticket)
                            {
                                routed = ticket;
                                nextSource = null;
                                detachedTurn = ticket + 1;
                                question = "I left the results alone.";
                                return true;
                            }
                            // Use the ordinary selector and its permission checks.
                            // A title filter stays data outside the command.
                            text = "select " + promptChoice.ResultChoice;
                        }
                    }
                    if (held != null && (held.Example != null || held.SearchDraft != null))
                    {
                        var offer = held;
                        held = null;
                        if (AnswerExample(offer, ticket, said, text, keepSearch, out tool, out args, out question))
                            return true;
                    }
                    if (window != null && window.Shown && ticket == window.Turn + 1 &&
                        now >= switchAt && now - switchAt <= Hands.PushWindow &&
                        keepSearch != null && keepSearch() && !Question(said))
                    {
                        // Keep a leading refusal when parsing a browser name.
                        // A new command has its own normal route.
                        Match reply = BrowserReply(said);
                        if (reply.Success)
                        {
                            routed = ticket;
                            StartSwitch(ticket);
                            args = window.Answer(Hands.BrowserName(reply.Groups["browser"].Value), keepSearch);
                            if (args == null) question = "I couldn't pick one of those windows. Please name the site and browser together.";
                            else
                            {
                                tool = "app_window";
                                offered = args;
                            }
                            return true;
                        }
                    }
#endif
                    // CommandText strips some polite openers and "no,".
                    // A pending question must see the unmodified refusal.
                    if ((held != null || Regex.IsMatch(text, @"\bnew (?:[\w.]+ )?tab\b", ignore)) &&
                        DeclinedSearch(said))
                    {
                        routed = ticket;
                        question = "I left the page alone.";
                        return true;
                    }
                    // The listener chose the site in the website-or-playlist
                    // question. Continue the original request for variety.
                    if (answering && previousChoice != null && !Question(said) &&
                        Regex.IsMatch(text, @"^(?:(?:use|on|search|i meant) )?(?:(?:the |that )?same (?:web)?site|(?:the|that) (?:web)?site)$|^on there$", ignore))
                    {
                        routed = ticket;
                        if (keepSearch == null || !keepSearch() || !previousChoice() ||
                            answerSite == null || answerSite != site || pending == null || pending != subject)
                        {
                            question = "Please tell me the site and what to search for again.";
                            return true;
                        }
                        string variation = Alternative(pending, SeedOutcome.Delivered, SeedFollowUp.More);
                        if (variation == null)
                        {
                            question = "I've tried both searches there. What should I search for instead?";
                            return true;
                        }
                        confirmingSite = answerSite;
                        tool = "open_website";
                        offered = args = new ToolArguments { Site = answerSite, Browser = answerBrowser,
                            Search = variation, Asked = said, SiteRetry = true,
                            PrivateSearchAllowed = () => previousChoice() && keepSearch() };
                        return true;
                    }
                    if (Regex.IsMatch(text, @"^what (?:do|can) you see(?: (?:right )?now| (?:on|in) (?:the |my |this )?(?:current |active )?(?:window|screen|tab))?$", ignore))
                    {
                        selectionTurn = -1;
                        routed = ticket;
                        tool = "look_at_screen";
                        offered = args = new ToolArguments { Asked = said, Focus = text, DirectLook = true };
                        return true;
                    }
                    if (Regex.IsMatch(text, @"^(?:play|click|select) .+[, ]+go back$", ignore))
                    {
                        routed = ticket;
                        question = "Do you want me to go back or select something on this page?";
                        return true;
                    }
#if !CROSS
                    // SelectVisible consumes the one-turn evidence, including
                    // when it declines the utterance. Share it with search only
                    // within this routing call.
                    bool followingSwitch = switchedTurn >= 0 && ticket == switchedTurn + 1;
                    var searchPage = followingSwitch ? switchedPage : null;
#endif
                    if (SelectVisible(ticket, said, text, now, recent ? browser : null, keepSearch, out tool, out args, out question, resultWords))
                        return true;
                    string app = BrowserFor(ref text);
                    // A tab is a constraint on this request, never part of the
                    // query or a preference for the next song.
                    bool newTab = false;
                    Match tab = Regex.Match(text, @"^(?<request>(?:find|search|look up|look for|on|open|back to|return to) .+?) in a new (?:(?<site>[\w.]+) )?tab$", ignore);
                    if (held != null && !tab.Success)
                    {
                        Match destinationTab = Regex.Match(text, @"^(?:in |use |open )?a new (?<name>[\w.]+) tab$", ignore);
                        if (destinationTab.Success && Hands.SearchKey(destinationTab.Groups["name"].Value.ToLowerInvariant()) != null)
                        {
                            newTab = true;
                            text = destinationTab.Groups["name"].Value;
                        }
                    }
                    if (!tab.Success && held != null)
                        tab = Regex.Match(text, @"^(?<request>(?:(?:use|i meant) )?[\w.]+) in a new tab$", ignore);
                    if (tab.Success)
                    {
                        string tabSite = tab.Groups["site"].Value;
                        if (tabSite.Length != 0 && Hands.SearchKey(tabSite.ToLowerInvariant()) == null &&
                            Regex.IsMatch(text, @"^(?:back|return) to ", ignore))
                        {
                            routed = ticket;
                            question = "I couldn't verify that new tab's site. Which site should I use?";
                            return true;
                        }
                        if (tabSite.Length == 0 || Hands.SearchKey(tabSite.ToLowerInvariant()) != null)
                        {
                            newTab = true;
                            text = tab.Groups["request"].Value;
                            if (app == null) app = BrowserFor(ref text);
                            if (tabSite.Length != 0)
                            {
                                var backTo = Regex.Match(text, @"^(?:back|return) to ([\w.]+)[ ,]", ignore);
                                if (!backTo.Success) text += " on " + tabSite;
                                else if (Hands.SearchKey(backTo.Groups[1].Value.ToLowerInvariant()) != Hands.SearchKey(tabSite.ToLowerInvariant()))
                                {
                                    routed = ticket;
#if !CROSS
                                    string firstSite = Hands.SearchKey(backTo.Groups[1].Value.ToLowerInvariant());
                                    string tabRequest = ReturnWords(text.Substring(backTo.Length).TrimStart(',', ' '));
                                    if (firstSite != null && keepSearch != null && keepSearch() && !Question(said) &&
                                        !tabRequest.StartsWith("play ", StringComparison.OrdinalIgnoreCase) && MoreMusic(tabRequest, true))
                                        unclearSite = new SiteQuestion { Turn = ticket, At = now, Browser = app,
                                            ReturnSite = firstSite, OtherSite = Hands.SearchKey(tabSite.ToLowerInvariant()), NewTab = true,
                                            Current = keepSearch };
#endif
                                    question = "Which site's search should I continue in a new tab?";
                                    return true;
                                }
                            }
                        }
                    }
#if !CROSS
                    var prompt = held != null && held.MusicPage != null ? held : null;
                    if (prompt != null) held = null;
                    if ((followingSwitch || prompt != null) && SearchAfterSwitch(ticket, said, text, now, searchPage,
                        prompt, app, newTab, keepSearch, out tool, out args, out question)) return true;
#endif
                    if (newTab && held == null && !Question(said))
                    {
                        var openTab = Regex.Match(text, @"^open (?<site>[\w.]+)$", ignore);
                        string key = openTab.Success ? Hands.SearchKey(openTab.Groups["site"].Value.ToLowerInvariant()) : null;
                        if (key != null)
                        {
                            routed = ticket;
                            tool = "open_website";
                            offered = args = new ToolArguments { Asked = said, Browser = app, Site = key, NewSearchTab = true };
                            return true;
                        }
                    }
                    text = Regex.Replace(text, @"^use (?:the )?browser (?:and|to) ", "", ignore);
                    text = Regex.Replace(text, @"^use ([\w.]+) (?:and|to) (?=(?:find|search|look up|look for|play) )", "on $1 ", ignore);
                    text = Regex.Replace(text, @"^search ([\w.]+) for ", "on $1 search for ", ignore);
                    text = Regex.Replace(text, @"^use (?:the )?search bar to ", "", ignore);
                    Match refused = Regex.Match(text, @"^(?:no|not) (?:on )?([\w.]+|(?:my |the )?playlist)$", ignore);
                    bool negative = (answering || recent || failedSkip || attempted != null) && refused.Success &&
                        SearchOrPlaylist(refused.Groups[1].Value) != null;
                    text = Regex.Replace(text, @"^search up ", "search for ", ignore);
                    // Only a search-capable destination can turn "open <words> on <site>"
                    // into a search. Don't send a local path or another instruction.
                    Match open = Regex.Match(text, @"^open (?<topic>[\p{L}\d][\p{L}\d '-]{0,90}) on (?<site>[\w.]+)$", ignore);
                    if (open.Success && !Regex.IsMatch(open.Groups["topic"].Value, @"\b(?:my|and|then|file|folder|document|settings|playlist|app|browser|tab)\b", ignore)
                        && Hands.SearchKey(open.Groups["site"].Value.ToLowerInvariant()) != null)
                        text = "find " + open.Groups["topic"].Value + " on " + open.Groups["site"].Value;
#if !CROSS
                    if (held != null && held.BrowserTasks != null)
                    {
                        Match reply = Regex.Match(CommandText(said), @"^(?:(?:the one |the search )?(?:in |on |using )?|use |i meant )(?<app>" +
                            Hands.BrowserWords + @"|(?:the )?default)(?: browser)?$", ignore);
                        if (reply.Success)
                        {
                            string choice = Hands.BrowserName(reply.Groups["app"].Value);
                            var previous = recentSearches.Find(s => Array.IndexOf(held.BrowserTasks, s.Id) >= 0 &&
                                OnRoute(s, held.ReturnSite, choice));
                            if (previous == null || Question(said))
                            {
                                routed = ticket;
                                question = "I couldn't match that search. Please tell me the site and search words.";
                                return true;
                            }
                            var original = held.Current;
                            return ReturnSearch(ticket, now, said, held.ReturnSite, held.Browser, held.NewTab,
                                () => original() && keepSearch(), out tool, out args, out question, held.Query, previous.Id);
                        }
                        held = null;
                    }
                    if (held != null && (held.ReturnSite != null || held.Candidates != null))
                    {
                        var answer = Regex.Replace(text, @"^(?:use |on |i meant )", "", ignore).ToLowerInvariant();
                        string chosen = Hands.SearchKey(answer);
                        if (chosen != null && (chosen == held.ReturnSite || chosen == held.OtherSite ||
                            held.Candidates != null && Array.IndexOf(held.Candidates, chosen) >= 0))
                        {
                            var earlierTurn = held.Current;
                            return ReturnSearch(ticket, now, said, chosen, app ?? held.Browser, held.NewTab || newTab,
                                () => earlierTurn() && keepSearch(), out tool, out args, out question);
                        }
                        held = null;
                    }
#endif
                    if (held != null && held.TabSite != null)
                    {
                        string tabReply = Regex.Replace(text, @"^(?:(?:i meant|use) )?(?:on )?", "", ignore).ToLowerInvariant();
                        if (!Question(said) && (newTab && Hands.SearchKey(tabReply) == held.TabSite ||
                            Regex.IsMatch(text, @"^(?:(?:yes|yeah|sure)[, ]+)?(?:(?:use|open|in) )?(?:a )?new tab$|^(?:yes|yeah|sure)$", ignore)))
                        {
                            ResetSearch();
#if !CROSS
                            returningTopic = held.ReturningTopic;
                            returningTask = held.ReturningTask;
                            angle = held.Option;
                            triedAngles = held.Tried;
#endif
                            routed = ticket;
                            tool = "open_website";
                            var original = held.Current;
                            offered = args = new ToolArguments { Site = held.TabSite, Browser = app ?? held.Browser,
                                Search = held.Query, Asked = said, NewSearchTab = true, SiteRetry = true,
                                SessionSearch = held.SessionSearch,
                                PrivateSearchAllowed = () => original() && keepSearch() };
                            return true;
                        }
                        held = null;
                    }
                    if (held != null && !Question(said))
                    {
                        string reply = Regex.Replace(text, @"^(?:(?:i meant|use) )?(?:on )?", "", ignore).ToLowerInvariant();
                        if (Regex.IsMatch(reply, @"^[a-z](?:[ .,-]+[a-z]){3,23}$"))
                            reply = Regex.Replace(reply, @"[^a-z]", "");
                        string exact = Hands.SearchKey(reply);
                        if (exact == null && Hands.NearSearchName(reply))
                        {
                            routed = ticket;
                            if (!held.Spelling)
                            {
                                // Hearing the same unclear name twice is no
                                // stronger evidence. Keep the original deadline.
                                Func<bool> original = held.Current;
                                held.Current = () => original() && keepSearch();
                                held.Turn = ticket;
                                held.Browser = app ?? held.Browser;
                                held.NewTab |= newTab;
                                held.Spelling = true;
                                unclearSite = held;
                                question = "I'm still unsure. Could you spell the site's name or type it?";
                            }
                            else question = "I couldn't verify the site. I stopped that search.";
                            return true;
                        }
                        if (exact != null)
                        {
                            // A site answer can only complete the search we
                            // asked about. Never reinterpret it as playback.
                            ResetSearch();
                            routed = ticket;
                            tool = "open_website";
                            if (playlist) confirmingSite = exact;
                            Func<bool> original = held.Current;
                            offered = args = new ToolArguments { Site = exact, Search = held.Query, Asked = said,
                                Browser = app ?? held.Browser, PrivateSearchAllowed = () => original() && keepSearch(),
                                SiteRetry = held.Correcting, NewSearchTab = held.NewTab || newTab };
                            return true;
                        }
                    }
                    string unclear;
                    ToolArguments named = Hands.SpokenSearch(text, app, out unclear);
#if !CROSS
                    // A relative reference needs a known current task and a single
                    // other observed page. An unverified launch is still a possible
                    // referent, so do not silently prefer a more convenient site.
                    Match other = Regex.Match(text, @"^(?:back|return) to (?:the )?other (?:web)?site[ ,]+(?<request>.+)$", ignore);
                    if (other.Success && MoreMusic(ReturnWords(other.Groups["request"].Value), true))
                    {
                        routed = ticket;
                        var current = recentSearches.Find(s => OnRoute(s, site, browser));
                        var others = recentSearches.FindAll(s => s.Site != site);
                        bool allowed = keepSearch != null && keepSearch() && !DraftExpired &&
                            PrivateProfile != null && PrivateProfile == SkillsPaths.Data && !Question(said);
                        if (other.Groups["request"].Value.StartsWith("play ", StringComparison.OrdinalIgnoreCase))
                        {
                            question = "Which player or site should I use?";
                            return true;
                        }
                        if (allowed && current != null && current.Page == SeedOutcome.Confirmed &&
                            others.Count == 1 && others[0].Page == SeedOutcome.Confirmed)
                            return ReturnSearch(ticket, now, said, others[0].Site, app, newTab, keepSearch,
                                out tool, out args, out question);
                        if (allowed && others.Count > 0)
                            unclearSite = new SiteQuestion { Turn = ticket, At = now, Current = keepSearch,
                                Browser = app, NewTab = newTab, Candidates = others.ConvertAll(s => s.Site).ToArray() };
                        question = "Which site's music search should I continue?";
                        return true;
                    }
                    // Resolve the return before a search-only provider can take
                    // "another one" literally. An explicit return needs an
                    // unexpired task even if this was the most recent site.
                    Match back = Regex.Match(text, @"^(?:back|return) to (?<site>[\w.]+)[ ,]+(?<request>.+)$", ignore);
                    string returnSite = back.Success ? Hands.SearchKey(back.Groups["site"].Value.ToLowerInvariant()) : null;
                    if (returnSite != null)
                    {
                        // TakeBrowser already consumed one instruction. A
                        // second browser must not become part of the query.
                        string remaining = back.Groups["request"].Value;
                        string second = app == null ? null : Hands.TakeBrowser(ref remaining);
                        if (second != null && second != app)
                        {
                            routed = ticket;
                            question = "Which browser should I search in?";
                            return true;
                        }
                        // Parse both return phrasings with the same catalogue
                        // grammar. Only an explicit new query can carry a
                        // non-music route forward.
                        var returnRequest = Hands.SpokenSearch("on " + returnSite + " " + remaining, app);
                        string words = ReturnWords(returnRequest != null ? returnRequest.Search : remaining);
                        Match tail = Regex.Match(words, @"^(.+?) (?:on|in) ([\w.]+)$", ignore);
                        if (tail.Success && MoreMusic(tail.Groups[1].Value, true))
                        {
                            if (Hands.SearchKey(tail.Groups[2].Value.ToLowerInvariant()) != returnSite)
                            {
                                routed = ticket;
                                question = "Which site's search should I continue?";
                                return true;
                            }
                            words = tail.Groups[1].Value;
                        }
                        if ((MorePlayback(words) || words.StartsWith("play ", StringComparison.OrdinalIgnoreCase)) &&
                            !Hands.HasMusicPlayer(returnSite))
                        {
                            routed = ticket;
                            question = "I can't start playback on that site directly. Could you ask me to search it or name another player?";
                            return true;
                        }
                        if (Question(said) || MoreMusic(words, true) || MorePlayback(words))
                        {
                            return ReturnSearch(ticket, now, said, returnSite, app, newTab, keepSearch, out tool, out args, out question);
                        }
                        if (returnRequest != null)
                        {
                            if (tail.Success && Hands.SearchKey(tail.Groups[2].Value.ToLowerInvariant()) != null &&
                                Hands.SearchKey(tail.Groups[2].Value.ToLowerInvariant()) != returnSite)
                            {
                                routed = ticket;
                                question = "Which site should I search?";
                                return true;
                            }
                            return ReturnSearch(ticket, now, said, returnSite, app, newTab, keepSearch,
                                out tool, out args, out question, returnRequest.Search);
                        }
                    }
#endif
                    bool justSearched = lastSearchSite != null && ticket == lastSearchTurn + 1 &&
                        now >= lastSearchAt && now - lastSearchAt <= Hands.PushWindow;
                    string searchOn = justSearched ? lastSearchSite : recent ? site : null;
                    bool inferSearch = named == null && searchOn != null && Regex.IsMatch(text, @"^(?:search for|look up|look for|find) ", ignore);
                    // A specified browser excludes the local player. Retain the
                    // goal privately if the missing part is the site, using the
                    // same short-lived question as a misheard destination.
                    bool needsSite = false;
                    if (named == null && unclear == null && (app != null || newTab) && searchOn == null)
                    {
                        string goal = Regex.Replace(text, @"^(?:find|search(?: for)?|look (?:for|up))(?: me)?[ ,]+(?:some )?", "", ignore);
                        if (goal != text && IsMusic(goal) && !Regex.IsMatch(goal,
                            @"\b(?:on|in|using|from|with|my|local|files?|folders?|documents?|passwords?|settings|then|and|playlist)\b", ignore))
                        {
                            needsSite = true;
                            unclear = Regex.IsMatch(goal, @"^(?:another|a different|a new|one more|a) (?:song|track|tune)$", ignore) ? "music" : goal;
                        }
                    }
                    if (inferSearch || unclear != null)
                    {
                        // A nearby web search gives no permission to send a
                        // local filename, path or folder to the previous site.
                        string local = Regex.Replace(text, @"^look up ", "find ", ignore);
                        if (FileFinder.Request(local, false, false) != null ||
                            Regex.IsMatch(local, @"[\\/@:]|\.[\p{L}\d]{1,12}\b") ||
#if CROSS
                            MacFiles.PathIn(local) != null) return false;
#else
                            Files.PathIn(local) != null) return false;
#endif
                    }
                    if (unclear != null && unclear.Length <= 180 &&
                        !Regex.IsMatch(unclear, @"\b(?:my|file|folder|document|settings|password|then)\b", ignore))
                    {
                        routed = ticket;
                        skipResult = SeedOutcome.Untried;
                        if (keepSearch != null && keepSearch())
                        {
                            unclearSite = new SiteQuestion { Turn = ticket, At = now, Query = unclear, Browser = app, Current = keepSearch, NewTab = newTab };
                            question = needsSite && app != null ? "Which site should I search in " + Hands.BrowserName(app) + "?" :
                                "Which site should I search? You can say its name or spell it.";
                        }
                        else question = "I couldn't verify the site. Please repeat the full search with its name.";
                        return true;
                    }
                    if (inferSearch &&
                        !Regex.IsMatch(text, @"\b(?:another|one more|similar|different|new|same site|on|in|from|using|with|my)\b", ignore))
                        named = Hands.SpokenSearch("on " + searchOn + " " + text, app ?? (justSearched ? lastSearchBrowser : browser));
                    if (named != null && !IsMusic(named.Search) && !Hands.HasMusicPlayer(named.Site))
                    {
                        ResetSearch();
                        routed = ticket;
                        tool = "open_website";
                        named.Asked = said;
                        named.NewSearchTab = newTab;
                        offered = args = named;
                        return true;
                    }
                    Match correction = Regex.Match(text, @"^(?:i meant |try |use )?(?:on )?([\w.]+|(?:my |the )?playlist)$", ignore);
                    bool canCorrect = answering || retry || failedSkip || attempted != null || recent && site != null;
                    string corrected = canCorrect && correction.Success && !Question(said) ? SearchOrPlaylist(correction.Groups[1].Value) : null;
                    bool explicitChange = correction.Success && Regex.IsMatch(text, @"^(?:i meant|try|use|on) ", ignore);
                    if (!answering && !explicitChange && corrected != "playlist" && !Hands.HasMusicPlayer(corrected))
                        corrected = null;
                    bool correcting = corrected != null;
                    bool rejected = Regex.IsMatch(text, @"^(?:that|it) didn't work$", ignore);
                    bool again = rejected || Hands.RepeatRequest(said, text, now - last <= Hands.PushWindow);
                    string target = named != null ? named.Site : corrected;
                    string query = named != null ? named.Search : text;
                    // SpokenSearch handles search verbs. Bare follow-ups such as
                    // "another song on YouTube" must never reach a media key.
                    Match destination = Regex.Match(query, @"^(?:(?<what>.+?) (?:on|in) (?<where>[\w.]+)|" +
                        @"(?:on |back to |return to )?(?<where>[\w.]+)[ ,]+(?<what>.+))$", ignore);
                    string where = destination.Success ? Hands.SearchKey(destination.Groups["where"].Value.ToLowerInvariant()) : null;
                    if (target == null && where != null) query = destination.Groups["what"].Value;
                    bool same = Regex.IsMatch(query, @"\b" + SameSite, ignore);
                    if (same) query = Regex.Replace(query, " " + SameSite, "", ignore);
                    string wanted = SearchWords(query);
                    // A named catalogue site can offer search without a
                    // playback adapter. Never let a generic song parser take
                    // its name as part of a title and start a different app.
                    if (named == null && where != null && !Hands.HasMusicPlayer(where) &&
                        Regex.IsMatch(query, @"^(?:play|shuffle|put on|blast) ", ignore))
                    {
                        routed = ticket;
                        question = "I can't start playback on that site directly. Could you ask me to search it or name another player?";
                        return true;
                    }
                    bool morePlayback = MorePlayback(wanted);
                    bool another = morePlayback || MoreMusic(wanted,
                        recent || target != null || same || where != null && (attempted != null || site != null));
#if !CROSS
                    if (correcting && site != null && site != target && text.StartsWith("i meant ", StringComparison.OrdinalIgnoreCase))
                        recentSearches.RemoveAll(s => OnRoute(s, site, browser));
#endif
                    // "Find" is a search. "Play" needs the player, including after an
                    // explicit search. Never give a dangling pronoun to the generic repeat tool.
                    Match play = Regex.Match(query, @"^(?:play|put on|i want)(?: me)?[ ,]+(?:some[ ,]+)?(?<song>.+)$", ignore);
                    bool refer = Regex.IsMatch(query, @"^(?:play|put on) (?:me )?(?:some (?:of )?)?(?:that|this|the same) (?:music|song|track|tune)$", ignore);
                    bool playbackRetry = Regex.IsMatch(text, @"^(?:(?:it(?:'s| is)|that(?:'s| is)) not playing|it isn't playing|it didn't play)[ ,]+(?:please )?try (?:it )?again$", ignore);
                    bool browserPlayback = false;
                    // A browser is not a music provider. Keep this request for
                    // just the next answer. Never choose a desktop app for it.
                    if (app != null && play.Success && !another && !refer && where == null && named == null &&
                        !Regex.IsMatch(query, @"^i want |\b(?:on|in|with|and|then|using|from)\b", ignore))
                    {
                        if ((recent ? site : Hands.MusicApp(null)) == "youtube")
                            browserPlayback = true;
                        else
                        {
                            pendingTopic = play.Groups["song"].Value;
                            pendingBrowser = app;
                            pendingPlay = choosing = true;
                            last = now;
                            routed = ticket;
                            question = "Which site should I use in " + Hands.BrowserName(app) + "?";
                            return true;
                        }
                    }
                    bool playAnswer = answerPlayback && correcting && target == "youtube";
                    bool explicitPlay = !another && named == null && where == "youtube" &&
                        play.Success && (!query.StartsWith("i want ", StringComparison.OrdinalIgnoreCase) || IsMusic(play.Groups["song"].Value));
                    const string playTail = @"[ ,]+(?:(?:and |then |and then )(?:play|click(?: on)?) (?:it|one|(?:a|one|the first) (?:video|song|track|result))|to play)$";
                    bool findAndPlay = named != null && named.Site == "youtube" && Regex.IsMatch(query, playTail, ignore);
                    bool retryPlayback = playbackRetry || (wasPlayer || retryPlayer) && again && where == null && named == null;
                    if (browserPlayback || playAnswer || explicitPlay || findAndPlay || retryPlayback || refer && where == null && named == null)
                    {
                        bool recall = refer && named == null || retryPlayback;
                        string source = recall ? (retryPlayer ? attempted : recent && canPlay && (wasPlayer || searched) ? site : null) : "youtube";
                        string song = playAnswer ? pending : recall ? (retryPlayer ? failed : subject) : findAndPlay ?
                            Regex.Replace(query, playTail, "", ignore) : play.Groups["song"].Value;
                        if (source == null || string.IsNullOrWhiteSpace(song) ||
                            refer && where != null && where != source ||
                            retryPlayback && retriedPlayer)
                        {
                            routed = ticket;
                            choosing = true;
                            if (!answering) last = now;
                            question = retryPlayback && retriedPlayer ? "That retry didn't settle it. Which track or site should I try instead?" :
                                "Which song or style should I play, and where?";
                            return true;
                        }
                        if (Regex.IsMatch(song, @"\b(?:and|then)\s+(?:open|launch|start|play|close|run|send|delete|search|find)\b|\b(?:not|except|instead of)$|^(?:it|that|this)$", ignore))
                            return false;
                        ResetSearch();
                        routed = ticket;
                        skipResult = SeedOutcome.Untried;
                        tool = "play_music";
                        offered = args = new ToolArguments { App = source, Kind = "song", Song = song.Trim(),
                            Browser = app ?? (playAnswer ? answerBrowser : retryPlayer && recall ? failedIn : source == site && recent ? browser : null),
                            Asked = said, SiteRetry = retryPlayback };
                        return true;
                    }
                    if (target == null && where != null && !negative)
                    {
                        // A named retry corrects the destination. Never give its
                        // prefix to generic repeat, which may hold a different tool.
                        if (!another)
                        {
                            if (!canCorrect || !Hands.RepeatRequest(said, query, now - last <= Hands.PushWindow))
                                return false;
                            correcting = true;
                        }
                        target = where;
                    }
                    var request = !again ? SeedFollowUp.More :
                        rejected ? SeedFollowUp.Rejected : SeedFollowUp.Retry;
                    bool clarify = negative || answering && again || failedSkip && (again || another) && target == null && !same &&
                        SeedEvaluation.Next(skipResult, request, false) == SeedResponse.Clarify;
                    bool resuming = retry && (again || Regex.IsMatch(text, @"^(?:next|skip)(?: song| track)?$", ignore));
                    bool retrySite = attempted != null && (again || another && (target == null || target == attempted) ||
                        correcting && target == attempted);
                    bool repeatSearch = recent && again && searched || retrySite;
                    if (retrySite) target = attempted;
                    if (target == null && !another && !resuming && !repeatSearch && !clarify &&
                        !(wanted != query && IsMusic(wanted) && (recent || same) && !Regex.IsMatch(wanted, @"\b(?:on|in|from|using|with|my)\b", ignore)))
                    {
                        if (!recent && Regex.IsMatch(text, @"^(?:next|skip)(?: song| track)?$", ignore))
                        {
                            site = subject = browser = null;
                            ResetSearch();
                        }
                        return false;
                    }
                    // One intervening clarification can preserve a verified
                    // site for "another song". It never scopes a new lookup.
                    if (followingSearch && another && target == null && !same)
                    {
                        recent = lastSearchTurn == ticket - 2 && site != null && lastSearchSite == site;
                        if (!recent) clarify = true;
                    }
                    // A fresh browser instruction resolves web versus local.
                    // A later unqualified request still uses the session cues.
                    if (target == null && (app != null || newTab) && another)
                    {
                        if (recent && site != null) target = site;
                        else clarify = true;
                    }
                    bool ambiguous = target == null && playlist && recent && site != null && another && !same;
                    if (ambiguous && !clarify && choices != null)
                    {
                        int[] confirmed = choices.Cues(conversation, now.Ticks, Origin.Witnessed, true, false);
                        if (confirmedSite == site && Array.IndexOf(confirmed, Website) >= 0) ambiguous = false;
                        if (!ambiguous) target = site;
                    }
                    if (target != null && target.EndsWith("playlist", StringComparison.Ordinal) ||
                        target == null && playlist && another && !same && !retry && !ambiguous && !clarify)
                    {
                        if (correcting) ConfirmRoute(Playlist, now);
                        routed = ticket;
                        tool = "playlist";
                        offered = args = new ToolArguments { Action = "skip", Asked = said };
                        return true;
                    }
                    if (target == null && (recent || same && subject != null)) target = site;
                    if (target == null && !another && !resuming && !retry && !same && !clarify && wanted == query) return false;
#if !CROSS
                    // An explicit browser can identify a different task on the
                    // same site even without the words "back to".
                    if (app != null && target != null && another && !morePlayback && !retrySite &&
                        !ambiguous && !clarify && !correcting && !wanted.StartsWith("play ", StringComparison.OrdinalIgnoreCase) &&
                        recentSearches.Exists(s => s.Site == target && (s.SharedSite || OnRoute(s, target, app))))
                        return ReturnSearch(ticket, now, said, target, app, newTab, keepSearch, out tool, out args, out question);
#endif
                    bool returning = site == target && (recent || same || named != null || where != null);
                    string topic = retrySite ? failed : returning ? subject : null;
                    bool repeat = another || resuming || repeatSearch;
                    if (!retrySite && (!recent || !repeat || !returning || answering)) ResetSearch();
                    if (correcting && !retrySite)
                    {
                        if (playlist) confirmingSite = target;
                        wanted = (answering ? pending : attempted != null ? failed :
                            explicitChange && recent ? subject : topic) ?? "music";
                    }
                    else if (repeat && target != null && !ambiguous && !clarify)
                    {
                        subject = topic;
                        wanted = Alternative(topic ?? "music", retrySite ? SeedOutcome.Failed :
                            resuming ? SeedOutcome.Unknown : SeedOutcome.Delivered, request);
                    }
                    if (target == null || ambiguous || clarify || wanted == null)
                    {
                        choosing = true;
                        // Repeating the question cannot extend its deadline or
                        // replace the original search with "music".
                        bool repeated = answering && (again || negative);
#if !CROSS
                        // Only a clarification of this search carries its withdrawal right.
                        // A fresh player question must leave an older draft alone.
                        if (repeated) pendingAttempt = priorAttempt;
                        else if (followingSearch && returning && repeat && draftTurn == ticket - 2)
                            pendingAttempt = draftAttempt;
                        else if ((returning && repeat || negative && attempted != null) && draftTurn == ticket - 1)
                            pendingAttempt = draftAttempt;
#endif
                        pendingTopic = repeated ? pending : negative && attempted != null ? failed : target == null ? null : topic;
                        pendingSite = repeated ? answerSite : negative && attempted != null ? attempted : target;
                        pendingBrowser = repeated ? answerBrowser : app ?? (retrySite || negative && attempted != null ? failedIn : returning ? browser : null);
                        // Only bind a relative answer to a recent, verified search.
                        // Generic destination questions and failed launches do not qualify.
                        if (ambiguous && !clarify && searched && recent && lastSearchTurn == ticket - 1 &&
                            target == lastSearchSite && target == site && !string.IsNullOrWhiteSpace(topic) &&
                            keepSearch != null && keepSearch())
                            pendingAlternative = keepSearch;
                        if (!repeated) last = now;
                        routed = ticket;
                        question = (retry ? "I couldn't verify a track change. " : "") +
                            (ambiguous && target != null ?
                                "Should I keep searching on " + target + " or skip in your playlist?" :
                                "Should I search YouTube, Spotify, another site, or skip in your playlist?");
                        Brain.Log("music", -1, "Asked for a destination.");
                        return true;
                    }
                    if (string.IsNullOrWhiteSpace(wanted)) return false;
                    routed = ticket;
                    bool usePlayer = morePlayback && wasPlayer && returning && target == site && !retrySite;
                    tool = usePlayer ? "play_music" : "open_website";
                    skipResult = SeedOutcome.Untried;
                    // "I meant" amends the original request. Switching to a
                    // different site after failure starts with its own default.
                    bool amendAttempt = correcting && !answering && attempted != null &&
                        text.StartsWith("i meant ", StringComparison.OrdinalIgnoreCase);
                    string priorBrowser = retrySite || amendAttempt ? failedIn : correcting && answering && (target == answerSite || answerPlayback || explicitChange) ?
                        answerBrowser : returning || correcting && (answering && target == site || explicitChange && recent) ? browser : null;
                    offered = args = usePlayer ?
                        new ToolArguments { App = target, Kind = "song", Song = wanted, Browser = app ?? priorBrowser, Asked = said } :
                        new ToolArguments { Site = target, Search = wanted, Browser = app ?? priorBrowser, Asked = said, SiteRetry = retrySite, NewSearchTab = newTab };
#if !CROSS
                    // Direct corrections and requests for variety can also carry
                    // a previous private query into a new catalogue search.
                    if (!usePlayer && (correcting || repeat) && draftAttempt != Guid.Empty && keepSearch != null &&
                        draftGeneration == SkillsExamples.Generation && Hands.SearchLabel(target) != null)
                    {
                        args.SiteRetry = true;
                        args.PrivateSearchAllowed = keepSearch;
                    }
#endif
                    return true;
                }
            }
        }

        // Whether her last repeatable command failed, so "do it" soon after tries the other way instead of failing again.
        private bool againFailed;
        // True while her bubble's Yes and No keys are hers for a website question.
        private bool siteChoice;

        // An app that isn't installed may be a website: she says no app was found, then asks about the closest browser
        // bookmark, or else the first of .com, .net and .io with a site. Either opens only on their yes.
        private static string AppOrSite(ToolArguments args, string missing)
        {
            ToolArguments site = Hands.AsSite(args == null ? null : args.Name);
            if (site == null) return missing;
            site.Lead = missing.TrimEnd() + " ";
            string asked = Security.Gate("open_website", site);
            if (Security.IsHold(asked)) return asked;
            return Security.IsNoSite(asked) ? Security.Said(asked) : missing;
        }

        // Noted after each tool runs: a failed opening, or a word with no site, is what lets "do it" try the other way.
        private void Tried(ToolArguments args, string result)
        {
            if (args != null && ReferenceEquals(args, againArgs)) againFailed = Hands.Failed(result) || Security.IsNoSite(result);
        }

        // "do it" or "again" within a minute of a failed opening: an app that wasn't found is tried as a website, and a site
        // as an app. Null when there is no other way, so the command runs again as it was.
        private string OtherWayAgain(string tool, ToolArguments args, bool failed)
        {
            string other;
            ToolArguments otherArgs;
            if (!failed || DateTime.UtcNow - Hands.CommandAt > Hands.PushWindow || !Hands.OtherWay(tool, args, out other, out otherArgs)) return null;
            return Hands.Shown(Security.Said(DoTool(other, otherArgs)));
        }

        // While she asks whether a word is a website, Yes and No in her bubble answer it, as saying or typing yes or no does.
        // Once nothing is waiting, the keys go.
        private void OfferSiteChoice()
        {
            if (Security.Guessing)
            {
                if (box.Choosing) return;
                siteChoice = true;
                box.Choose(delegate(bool yes) { siteChoice = false; SiteChosen(yes); });
            }
            else if (siteChoice)
            {
                siteChoice = false;
                if (box.Choosing) box.Choose(null);
            }
        }

        // A click on Yes or No: her answer comes as if they had typed it.
        private void SiteChosen(bool yes)
        {
            string answer = yes ? "Yes." : "No.";
            Brain.Transcribe("You", answer);
            int ticket = ++asking;
            heard = answer;
            box.Prompt = "> you: ";
            ThreadPool.QueueUserWorkItem(delegate
            {
                string result;
                try { result = SiteAnswer(yes); }
                catch (Exception caughtOne) { DesktopNeon.Brain.Caught(caughtOne); result = "That didn't work."; }
                Post(delegate { Answer(ticket, result, TalkState.Talking); });
            });
        }

        private string SiteAnswer(bool yes)
        {
            return Hands.Shown(Security.Resume(yes ? "yes" : "no", ResumeTool) ?? Security.Left);
        }

#if CHECKS
#if !CROSS
        private static void CheckPlaybackEvidence()
        {
            const string title = "Local test recording";
            Func<double, PlaybackFrame> frame = time => new PlaybackFrame {
                Document = "doc", Group = "player", Slider = "position", Pause = "pause",
                Duration = 90, Position = time, At = time
            };
            var prior = frame(1);
            foreach (string mode in new[] { "normal", "seek", "back", "paused", "stale", "nan", "duration", "document", "group", "slider", "pause", "moved" })
            {
                var next = frame(1.55);
                if (mode == "seek") next.Position = 40;
                if (mode == "back") next.Position = 0;
                if (mode == "paused") next.Position = 1;
                if (mode == "stale") next.At += 2;
                if (mode == "nan") next.Position = double.NaN;
                if (mode == "duration") next.Duration++;
                if (mode == "document") next.Document += "2";
                if (mode == "group") next.Group += "2";
                if (mode == "slider") next.Slider += "2";
                if (mode == "pause") next.Pause += "2";
                if (mode == "moved") next.SeekPoint.X++;
                if (prior.AdvancesTo(next) != (mode == "normal")) throw new Exception("Timeline " + mode);
            }
            var before = new Sight();
            if (PlaybackFrame.ClearBefore(before, title)) throw new Exception("Missing document.");
            var document = new Target { Page = true };
            before.Targets.Add(document);
            foreach (string old in new[] { "", " Local   TEST recording ", "Search...", "Search…" })
            {
                document.Name = old;
                if (PlaybackFrame.ClearBefore(before, title)) throw new Exception("Uncertain prior title.");
            }
            document.Name = "Search results";
            if (!PlaybackFrame.ClearBefore(before, title)) throw new Exception("Unexpected previous player.");
            before.Targets.Add(document);
            if (PlaybackFrame.ClearBefore(before, title)) throw new Exception("Multiple documents.");
            before.Targets.Clear();
            before.Targets.Add(new Target { Role = "button", Name = "Pause (k)" });
            before.Targets.Add(document);
            if (PlaybackFrame.ClearBefore(before, title)) throw new Exception("Existing player.");
            before.Targets[0].Role = "slider";
            before.Targets[0].Name = "Timeline";
            if (PlaybackFrame.ClearBefore(before, title)) throw new Exception("Existing slider.");
            foreach (string mode in new[] { "advance", "cancel", "late conflict", "paused player", "conflict" })
            {
                int frames = 0;
                var check = PlaybackWatch.BeginWith("viewer", title, app =>
                    mode == "late conflict" && frames == 3 || mode == "conflict" ?
                    new List<Tune> { new Tune { App = app, Playing = true, Title = "different track" } } :
                    new List<Tune>());
                bool windows = check.Observed(() => mode != "cancel" || frames == 0, name => {
                    if (name != title) throw new Exception("Unrelated timeline.");
                    var sample = frame(++frames * 0.52);
                    if (mode == "paused player") sample.Position = 1;
                    return sample;
                });
                if (windows || check.Advanced != (mode == "advance") ||
                    mode == "conflict" && frames != 0 || mode == "cancel" && frames != 1)
                    throw new Exception("Incorrect player progress for " + mode);
            }
            if (!Job.PlaybackQuestion(false, true).EndsWith("?") || Job.PlaybackQuestion(false, true).Contains("Windows"))
                throw new Exception("Incorrect playback question.");
            Func<int, Tune> match = n => new Tune { App = "viewer.exe", Title = title, Playing = true, ReadAt = n };
            foreach (string mode in new[] { "match", "prior", "paused prior", "unknown prior", "unavailable", "competing",
                "wrong", "loose", "changing", "paused", "partial", "cached", "different", "lost", "cancelled", "own" })
            {
                int n = 0;
                var watch = PlaybackWatch.BeginWith("viewer", title, delegate(string app) {
                    if (app != "viewer") throw new Exception("Wrong player.");
                    if (++n == 1)
                    {
                        if (mode == "unknown prior") return null;
                        if (mode == "prior" || mode == "paused prior")
                        {
                            Tune old = match(n);
                            old.Playing = mode == "prior";
                            return new List<Tune> { old };
                        }
                        return new List<Tune>();
                    }
                    if (mode == "unavailable") return null;
                    if (mode == "competing") return new List<Tune> { match(n), match(n) };
                    if (mode == "lost" && n > 2) return new List<Tune>();
                    Tune item = match(n);
                    if (mode == "wrong") item.App = "editor";
                    if (mode == "loose") item.App = "viewer-similar";
                    if (mode == "own") item.Mine = true;
                    if (mode == "changing") item.Changing = true;
                    if (mode == "cached") item.ReadAt = 1;
                    if (mode == "paused" && n > 2) item.Playing = false;
                    if (mode == "partial" && n > 2) item.Title += " remix";
                    if (mode == "different" && n > 2) item.Artist = "another artist";
                    return new List<Tune> { item };
                });
                bool seen = watch != null && watch.Observed(() => mode != "cancelled" || n < 3);
                if (seen != (mode == "match") || watch != null && watch.Observed(() => true))
                    throw new Exception("Unexpected playback evidence for " + mode);
            }
            foreach (string change in new[] { "permission", "session", "cancel" })
            {
                string settings = Security.Saved;
                bool stop = false;
                try
                {
                    var job = new Job("check the first result") { Cancelled = () => stop };
                    job.GuardPlayback();
                    if (job.Cancelled()) throw new Exception("A current selection was cancelled.");
                    PlaybackWatch.BeginWith("viewer", title, delegate {
                        if (change == "permission") Security.Pick(Security.Lockdown);
                        if (change == "session") SkillsExamples.EndPrivateReview();
                        if (change == "cancel") stop = true;
                        return new List<Tune>();
                    });
                    if (!job.Cancelled() || job.SelectionIssued) throw new Exception("Stale baseline survived " + change);
                }
                finally { if (Security.Saved != settings) Security.Load(settings); }
            }
            if (PlaybackWatch.ExactApp("brave-similar", "brave") ||
                PlaybackWatch.BeginWith("viewer", "cut off...", app => new List<Tune>()) != null ||
                Job.PlaybackQuestion(true).Contains(title) || !Job.PlaybackQuestion(true).EndsWith("?"))
                throw new Exception("Truncated or disclosed title.");
        }

        private static void CheckStepOffer()
        {
            var focus = new MusicFocus();
            var now = SimTime.UtcNow;
            var view = new Sight { Window = new IntPtr(42), Program = "chrome", Title = "Editor" };
            Func<string, string, Websites.View> page = (tab, path) =>
                Websites.View.Observe(view.Window, () => view.Window, w => tab, w => "https://studio.example/" + path);
            var offer = new SiteLessons.StepOffer();
            offer.Pin(view, null, page("first", "one"));
            if (offer.Ready) throw new Exception("A page first seen after failure claimed a step.");
            offer.Pin(view, page("first", "one"), page("other", "one"));
            if (offer.Ready) throw new Exception("A tab switch during inference claimed a step.");
            offer.Pin(view, page("first", "one"), page("first", "one"));
            if (!offer.Matches(view, page("first", "one")) || offer.Matches(view, page("second", "one")) ||
                offer.Matches(view, page("first", "two")) || offer.Matches(view, null))
                throw new Exception("An example lost its page.");
            view.Window = new IntPtr(43);
            if (offer.Matches(view, page("first", "one"))) throw new Exception("A different window claimed the example.");
            view.Window = new IntPtr(42);
            string tool, question;
            ToolArguments args;
            focus.Invite(10, offer, now);
            if (!focus.Route(11, "I'll show you.", now, false, out tool, out args, out question) ||
                question == null || args != null || !question.Contains("call this step"))
                throw new Exception("An offer should ask for a name without observing anything.");
            if (!focus.Route(12, "Call this step expand panel.", now, false, out tool, out args, out question) ||
                tool != "look_at_screen" || args.Study == null || args.Study.Origin != offer ||
                args.Study.Action != "expand panel" || !args.Study.Current(now))
                throw new Exception("The named example lost the stalled step.");
            var read = new SiteLessons.ExampleRead(args.Study, 13, true);
            if (read.Origin != offer || read.Current(now.AddMinutes(3))) throw new Exception("An example lost its deadline.");
            foreach (string reply in new[] { "yes", "I'll show you?", "stop", "tell me a joke", "this one" })
            {
                focus.Invite(20, offer, now);
                focus.Route(21, reply, now, false, out tool, out args, out question);
                if (args != null && args.Study != null || focus.Route(22, "Call this step expand panel.", now, false, out tool, out args, out question))
                    throw new Exception("An unrelated reply kept the offer alive: " + reply);
            }
            foreach (string cancel in new[] { "Call it quits.", "Call it quits for today.", "Call it a day.",
                "Actually, no, call it expand panel.", "Actually, no, call this step expand panel.",
                "No, learn my expand panel blueprint.", "Call this step expand panel?", "No, call it expand panel.", "Call it expand panel?" })
            {
                focus.Invite(25, offer, now);
                focus.Route(26, "I'll show you.", now, false, out tool, out args, out question);
                if (!focus.Route(27, cancel, now, false, out tool, out args, out question) || args != null || question == null)
                    throw new Exception("Took a cancellation or question for a name: " + cancel);
            }
            focus.Invite(30, offer, now);
            if (focus.Route(31, "I'll show you.", now.AddMinutes(3), false, out tool, out args, out question) && args != null)
                throw new Exception("An expired offer started an observation.");
            focus.Invite(40, offer, now);
            focus.Clear(true);
            if (focus.Route(41, "I'll show you.", now, false, out tool, out args, out question))
                throw new Exception("An offer crossed profiles.");
            focus.Invite(50, offer, now);
            if (!focus.Route(51, "Learn my inspect blueprint", now, false, out tool, out args, out question) ||
                args == null || args.Study == null || args.Study.Origin != offer)
                throw new Exception("An explicit lesson lost the location of the question.");
        }
#endif

        private void SmokeMusicFocus(List<string> checks)
        {
#if !CROSS
            Job.CheckSelection();
            CheckStepOffer();
            CheckPlaybackEvidence();
            foreach (string mode in new[] { "deadline", "unchanged", "revoked", "changed" })
            {
                var retrySite = new MusicFocus();
                bool held = true, second = true;
                string command, prompt;
                ToolArguments argument;
                DateTime time = SimTime.UtcNow;
                retrySite.Route(1, "search Twich for pottery", time, true, out command, out argument, out prompt, () => held);
                retrySite.Route(2, "Twich", time.AddSeconds(45), true, out command, out argument, out prompt, () => second);
                if (argument != null || prompt == null || !prompt.Contains("spell")) throw new Exception("No spelling offer.");
                if (mode == "revoked") held = false;
                retrySite.Route(3, mode == "unchanged" ? "Twich" : "T W I T C H",
                    time.AddSeconds(mode == "deadline" ? 61 : 50), true, out command, out argument, out prompt, () => true);
                if (mode == "changed")
                {
                    if (argument == null || argument.PrivateSearchAllowed == null || !argument.PrivateSearchAllowed() ||
                        command != "open_website" || argument.Search != "pottery") throw new Exception("Spelling failed.");
                    second = false;
                    if (argument.PrivateSearchAllowed()) throw new Exception("Lost spelling guard.");
                }
                else if (argument != null) throw new Exception("Unexpected search on " + mode);
                retrySite.Route(4, "on Twitch", time.AddSeconds(55), true, out command, out argument, out prompt, () => true);
                if (argument != null) throw new Exception("Repeated an old search.");
            }
            foreach (string mode in new[] { "expiry", "clock", "ticket", "reset", "detour", "yes", "question", "other" })
            {
                var uncertainSite = new MusicFocus();
                string command, prompt;
                ToolArguments argument;
                DateTime time = SimTime.UtcNow;
                if (!uncertainSite.Route(1, "Find jazz music on Spatify.", time, true, out command, out argument, out prompt, () => true) ||
                    command != null || argument != null || string.IsNullOrEmpty(prompt))
                    throw new Exception("A similar name did not ask.");
                int next = mode == "ticket" ? 3 : 2;
                if (mode == "expiry") time = time.AddSeconds(61);
                if (mode == "clock") time = time.AddSeconds(-1);
                if (mode == "reset") uncertainSite.Clear(true);
                if (mode == "detour" || mode == "yes" || mode == "question" || mode == "other")
                {
                    string answer = mode == "detour" ? "What is a playlist?" :
                        mode == "yes" ? "Yes." : mode == "question" ? "Spotify?" : "An unknown site.";
                    uncertainSite.Route(next++, answer, time, true, out command, out argument, out prompt, () => true);
                    if (argument != null || command != null) throw new Exception("Unclear reply chose a destination.");
                }
                uncertainSite.Route(next, "On Spotify.", time, true, out command, out argument, out prompt, () => true);
                if (argument != null || command != null) throw new Exception("Stale site question survived " + mode);
            }
            checks.Add("PASS playback metadata, changed session, ambiguity, stale observations and one-use evidence");
            if (!MatchesDestination("www.portal.example", "portal.example") || MatchesDestination("portal.example.fake", "portal.example") ||
                MatchesDestination("news.example", "myapp") || MatchesDestination("youtube.fake", "youtube") ||
                !MatchesDestination("www.twitch.tv", "twitch")) throw new Exception("Selection destination mismatch.");
#endif
            MusicFocus focus = new MusicFocus(delegate { return 0; });
            int turn = 0;
            string tool, question;
            ToolArguments args;
            DateTime now = SimTime.UtcNow;
            Func<bool> privateRoute = null;
            string clarification = null;
            Func<string, bool, string> ask = delegate(string words, bool playlist)
            {
                if (!focus.Route(++turn, words, now, playlist, out tool, out args, out question, privateRoute)) return "ordinary";
                clarification = question;
                if (question != null) return "ask";
                if (tool != "open_website") return tool + " " + args.Action;
                if (args.AnyEngine || !Hands.Valid(tool, args)) throw new Exception("Lost the named search.");
                if (privateRoute != null && !focus.Claim(turn, args)) throw new Exception("Could not claim the private search.");
                args.SearchDestination = Hands.SearchKey(args.Site);
                args.SearchBrowser = args.Browser;
#if !CROSS
                args.SearchProfile = SkillsPaths.Data;
#endif
                focus.Result(turn, tool, args, args.Site, now, "Searched " + args.Site + ".");
                return args.Site + "/" + args.Browser + "/" + args.Search;
            };
            Action<string, string> expect = delegate(string words, string expected)
            {
                string actual = ask(words, false);
                if (actual != expected) throw new Exception(words + " gave " + actual + ", wanted " + expected);
            };
#if !CROSS
            IntPtr front = new IntPtr(81), other = new IntPtr(82);
            const string sample = "https://studio.example/search?q=art";
            Func<IntPtr, string, string, Websites.View> read = (window, tab, address) =>
                Websites.View.Observe(window, () => window, w => tab, w => address);
            var page = read(front, "first", sample);
            var duplicate = read(front, "second", sample);
            var old = read(front, "first", sample + "ist");
            Action begin = delegate
            {
                focus.Clear();
                if (!focus.Route(++turn, "search twitch for art", now, false, out tool, out args, out question) ||
                    tool != "open_website") throw new Exception("Search did not route.");
                args.SearchProfile = "local";
                args.OpenedPage = new Uri(sample);
                args.SearchDestination = Hands.SearchKey(args.Site);
                args.SearchBrowser = "brave";
                focus.Result(turn, tool, args, null, now, "Searched for art.");
                if (args.OpenedPage != null) throw new Exception("A selection kept the raw launch address.");
            };
            begin();
            if (!focus.Route(++turn, "click the first result", now, false, out tool, out args, out question) ||
                tool != "use_computer" || args.Browser != "brave" || args.ExpectedSource == null ||
                !args.ExpectedSource.Matches("local", now, front, page) ||
                args.ExpectedSource.Matches("local", now, front, null) ||
                args.ExpectedSource.Matches("local", now, front, old) ||
                args.ExpectedSource.Matches("other", now, front, page) ||
                args.ExpectedSource.Matches("local", now.AddSeconds(61), front, page))
                throw new Exception("A visible choice lost its original search.");
            args.SelectionDestination = "studio.example";
            args.SelectionProfile = "local";
            args.ObservedSource = new Websites.SelectionSource("local", now, front, page);
            focus.Result(turn, tool, args, null, now, "No click.");
            if (!focus.Route(++turn, "click the second one", now, false, out tool, out args, out question) ||
                tool != "use_computer" || args.ExpectedSource == null || !args.Task.Contains("second result") ||
                !args.ExpectedSource.Matches("local", now, front, page) ||
                args.ExpectedSource.Matches("local", now, front, duplicate) ||
                args.ExpectedSource.Matches("local", now, other, read(other, "first", sample)) ||
                args.ExpectedSource.Matches("local", now, front, read(front, "first", sample.Replace("https:", "http:"))))
                throw new Exception("A refinement could change tabs, windows or origin.");
            // An observed app order can move past an unissued selection,
            // but an unverified click stays spent through other attempts.
            focus.Clear();
            Action<string, bool, bool> select = (request, held, issued) =>
            {
                if (!focus.Route(++turn, request, now, false, out tool, out args, out question) ||
                    (held ? question == null || tool != null || args != null : tool != "use_computer" || args == null))
                    throw new Exception("Unexpected choice recovery for " + request);
                if (held) return;
                args.SelectionDestination = "studio.example";
                args.SelectionProfile = "local";
                args.SelectionIssued = issued;
                args.ObservedSource = new Websites.SelectionSource("local", now, front, null);
                focus.Result(turn, tool, args, null, now, issued ? "Clicked." : "No click.");
            };
            select("click the first result", false, true);
            select("click the second result", false, false);
            select("click the top result", true, false);
            select("click the second result", false, true);
            for (int i = 0; i < 6; i++) select("click sample " + i, false, true);
            select("click sample 6", true, false);
            select("the first one", true, false);
            now = now.AddSeconds(61);
            select("click the first result", false, true);
            select("click the first result on portal.example", false, true);
            var appSource = new Websites.SelectionSource("local", now, front, null);
            if (!appSource.Matches("local", now, front, null) || appSource.Matches("local", now, other, null) ||
                appSource.Matches("local", now, front, page)) throw new Exception("A choice crossed app windows.");
            begin();
            if (!focus.Route(++turn, "click the first one", now, false, out tool, out args, out question) ||
                args == null || args.ExpectedSource == null || !args.Task.Contains("first result"))
                throw new Exception("A search ordinal became a literal title.");
            foreach (string request in new[] { "the second one", "the second result", "click Blue Bird" })
            {
                begin();
                if (!focus.Route(++turn, request, now, false, out tool, out args, out question) ||
                    tool != "use_computer" || args.ExpectedSource == null ||
                    (request == "click Blue Bird" ? !string.Equals(args.SelectionWords, "Blue Bird", StringComparison.OrdinalIgnoreCase) :
                     !args.Task.Contains("second result")))
                    throw new Exception("A title or ordinal lost the previous search.");
            }
            begin();
            expect("song", "ordinary");
            begin();
            if (!focus.Route(++turn, "click the first result on portal.example", now, false, out tool, out args, out question) ||
                args == null || args.ExpectedSource != null || args.SelectionSite != "portal.example")
                throw new Exception("A new destination inherited the last search.");
            begin();
            expect("How was your day?", "ordinary");
            if (!focus.Route(++turn, "click the first result", now, false, out tool, out args, out question) ||
                args == null || args.ExpectedSource != null) throw new Exception("A conversation drift kept the old page.");
            focus.Clear();
            checks.Add("PASS search to selection: page, profile, expiry, app, ordinal, refinement, retarget and context change");
#endif
            // Test the caller boundary without invoking a file reader.
            foreach (string local in new[] { "look for example.xlsx", "find the sample folder",
                @"search for D:\example\report.pdf", "look up notes.log", "find music files" })
            {
                focus.Clear();
                if (!focus.Route(++turn, "search twitch for art", now, false, out tool, out args, out question) ||
                    tool != "open_website" || args.Site != "twitch") throw new Exception("Missing search context.");
                args.SearchDestination = Hands.SearchKey(args.Site);
#if !CROSS
                args.SearchProfile = SkillsPaths.Data;
#endif
                focus.Result(turn, tool, args, null, now, "Searched twitch.tv.");
                expect(local, "ordinary");
            }
            focus.Clear();
            expect("Click the first video", "use_computer ");
            expect("do it again", "ask");
            focus.Clear();
            expect("Find me another song", "ask");
            var drums = new ToolArguments { Song = "test drums" };
#if !CROSS
            drums.SearchProfile = SkillsPaths.Data;
#endif
            focus.Result(turn, "play_music", drums, "youtube", now, "Playing now.");
            expect("find me another song", "youtube//test drums similar songs");
#if !CROSS
            privateRoute = () => true;
#endif
            expect("On YouTube, um find some hardcore music.", "youtube//hardcore music");
            expect("On Brave open YouTube and find me some um hardcore music", "youtube/brave/hardcore music");
            expect("find me another song", "youtube/brave/hardcore music similar songs");
            expect("find me another song", "youtube/brave/hardcore music mix");
            expect("find me another song", "ask");
            expect("my playlist", "playlist skip");
            expect("How was your day?", "ordinary");
            expect("another song", "ask");
#if !CROSS
            privateRoute = null;
            expect("back to YouTube, find another song", "ask");
            if (!clarification.Contains("What should I search")) throw new Exception("Private browser history escaped.");
            privateRoute = () => true;
            expect("back to YouTube, find another song", "ask");
            if (!clarification.Contains("Brave") || !clarification.Contains("default browser"))
                throw new Exception("The browser choice lost a search.");
            expect("Brave", "ask");
            if (!clarification.Contains("tried both")) throw new Exception("Forgot the exhausted search.");
            expect("back to YouTube, find another song", "ask");
            expect("the default browser", "youtube//hardcore music similar songs");
            privateRoute = null;
#else
            expect("back to YouTube, find another song", "youtube/brave/hardcore music similar songs");
#endif
            expect("find drum music on Spotify", "spotify//drum music");
            expect("next", "ordinary");
            focus.Result(turn, "media", new ToolArguments { Action = "next" }, null, now, "Pressed next. I couldn't check whether the track changed.");
            expect("try again", "spotify//drum music similar songs");
            expect("what if I asked you to find music on YouTube?", "ordinary");
            expect("don't find music on YouTube", "ordinary");
            if (ask("find me another song", true) != "playlist skip") throw new Exception("Lost local playlist.");
            focus.Clear();
            expect("next", "ordinary");
            focus.Result(turn, "media", new ToolArguments { Action = "next" }, null, now, "The track didn't change.");
            expect("do it again", "ask");
            expect("on YouTube", "youtube//music");
            expect("find me another song", "youtube//music similar songs");
            if (ask("find me another song", true) != "ask") throw new Exception("Guessed between two active routes.");
            if (ask("YouTube", true) != "youtube//music" || !ask("find me another song", true).StartsWith("youtube/"))
                throw new Exception("Did not learn the clarified route.");
            expect("my playlist", "playlist skip");
            expect("next", "ordinary");
            focus.Result(turn, "media", new ToolArguments { Action = "next" }, null, now, "Skipped to the next track.");
            expect("again", "ordinary");
            expect("find a song on youtube", "youtube//a song");
            expect("find me another song on the same site", "youtube//a song similar songs");
            expect("on youtube find a cake recipe", "youtube//a cake recipe");
            expect("another one", "ordinary");
            expect("on youtube find test music", "youtube//test music");
            expect("let's talk about the weather", "ordinary");
            expect("find another song", "ask");
            expect("Spotify", "spotify//music");
            focus.Clear();
            for (int failure = 0; failure < 3; failure++)
            {
                if (!focus.Route(++turn, failure == 0 ? "find drum music on YouTube in Brave" : "try again", now, false, out tool, out args, out question)
                    || tool != "open_website" || args.Site != "youtube" || args.Browser != "brave" || !args.Search.StartsWith("drum music") || args.SiteRetry != (failure > 0))
                    throw new Exception("Repeated a failed search outside the goal.");
#if !CROSS
                args.SearchProfile = SkillsPaths.Data;
#endif
                focus.Result(turn, tool, args, null, now, "That didn't work.");
            }
            expect("try again", "ask");
            now = now.AddMinutes(11);
            expect("find me another song", "ask");
            focus.Result(turn - 1, "play_music", new ToolArguments { Song = "late" }, "youtube", now, "Playing now.");
            expect("find me another song", "ask");
            focus.Clear();
            Action<string, string, string, bool, string> play = delegate(string line, string topic, string app, bool retry, string reply)
            {
                if (!focus.Route(++turn, line, now, true, out tool, out args, out question) || question != null || tool != "play_music" ||
                    args.Song != topic || args.App != "youtube" || args.Browser != app || args.SiteRetry != retry || !Hands.Valid(tool, args) ||
                    !focus.Claim(turn, args) || focus.Claim(turn, args))
                    throw new Exception("Lost the playback request, browser or single-use turn for " + line);
#if !CROSS
                args.SearchProfile = SkillsPaths.Data;
#endif
                focus.Result(turn, tool, args, "youtube", now, reply);
            };
            play("Um play some melodic dobstep on YouTube.", "melodic dobstep", null, false, "Opened results.");
            play("Uh use Brave and YouTube to find me some melodic music and play it.", "melodic music", "brave", false, "Opened results.");
            play("I want music on YouTube through Brave", "music", "brave", false, "Opened results.");
            expect("Um on YouTube can you find some melodic music?", "youtube/brave/melodic music");
            play("Can you play some of that music?", "melodic music", "brave", false, "Couldn't find a match.");
            play("it\u2019s not playing, try again.", "melodic music", "brave", true, "Opened results.");
            expect("it's not playing, try again", "ask");
            expect("try again", "ask");
            play("Play Run Through The Jungle on YouTube through Brave", "Run Through The Jungle", "brave", false, "Opened results.");
            expect("How was your day?", "ordinary");
            expect("Can you play some of that music?", "ask");
            expect("don't play music on YouTube", "ordinary");
            expect("what if I asked you to play music on YouTube?", "ordinary");
            expect("Um play Minecraft", "ordinary");
            checks.Add("Music follows a named YouTube player and browser, separates searches, and asks after one failed playback retry.");
            checks.Add("Music follow-ups keep a chosen site, respect the playlist, change route on failed skips, ask on repeats and expire.");
            if (NeonChoices.Pick(new[] { 0, 1 }, 0) != 1 || NeonChoices.Pick(new[] { 0, 0 }, 0) != -1 ||
                NeonChoices.Pick(new[] { -1, 1 }, 0) != -1) throw new Exception("Code mod seed accepted an unavailable idea.");
        }

        private void SmokeOpenOtherWay(List<string> checks)
        {
            List<string> launches = new List<string>();
            List<string> looked = new List<string>();
            HashSet<string> sites = new HashSet<string>();
            Action<string> runWas = Hands.Run;
            Action<string, string> browseWas = Hands.Browse;
            Func<string, bool> hasWas = Hands.HasSite;
            Func<string> againWas = Hands.RunAgain;
            DateTime commandWas = Hands.CommandAt;
            bool quickWas = preferences.QuickHands;
            Hands.Run = delegate(string launched) { lock (launches) launches.Add(launched); };
            Hands.Browse = delegate(string path, string address) { lock (launches) launches.Add(address); };
            Hands.HasSite = delegate(string host) { lock (looked) looked.Add(host); lock (sites) return sites.Contains(host); };
            Hands.RunAgain = delegate { return AgainTool(); };
            preferences.QuickHands = true;
            Func<string, string[]> bookmarkWas = Security.Bookmark;
            Func<string> browserWas = Bookmarks.Browser;
            Func<string, List<string>> filesWas = Bookmarks.FilesFor;
            List<string> made = new List<string>();
            try
            {
                if (bookmarkWas == null) throw new Exception("Her bookmarks aren't hooked to her hands.");
                // Their bookmarks here are made up: one Chromium Bookmarks file and one Firefox backup, never this PC's.
                string folder = System.IO.Path.GetTempPath();
                string chromium = System.IO.Path.Combine(folder, "capri-bookmarks-" + Guid.NewGuid().ToString("N"));
                System.IO.File.WriteAllText(chromium, "{\"roots\":{\"bookmark_bar\":{\"children\":[{\"date_added\":\"1\",\"guid\":\"a\",\"id\":\"1\",\"name\":\"PSS Portal\",\"type\":\"url\",\"url\":\"https://pss-portal.net/home\"},{\"date_added\":\"1\",\"guid\":\"b\",\"id\":\"2\",\"name\":\"Weather\",\"type\":\"url\",\"url\":\"https://weather.com/\"}],\"name\":\"Bookmarks bar\",\"type\":\"folder\"}}}");
                made.Add(chromium);
                byte[] fox = System.Text.Encoding.UTF8.GetBytes("{\"title\":\"\",\"children\":[{\"guid\":\"x\",\"title\":\"Zorbq Hub\",\"index\":0,\"type\":\"text/x-moz-place\",\"uri\":\"https://zorbqhub.org/\"}]}");
                List<byte> packed = new List<byte>(System.Text.Encoding.ASCII.GetBytes("mozLz40\0"));
                packed.AddRange(BitConverter.GetBytes(fox.Length));
                packed.Add((byte)(fox.Length >= 15 ? 0xF0 : fox.Length << 4));
                if (fox.Length >= 15) { int rest = fox.Length - 15; while (rest >= 255) { packed.Add(255); rest -= 255; } packed.Add((byte)rest); }
                packed.AddRange(fox);
                string firefox = System.IO.Path.Combine(folder, "capri-bookmarks-" + Guid.NewGuid().ToString("N") + ".jsonlz4");
                System.IO.File.WriteAllBytes(firefox, packed.ToArray());
                made.Add(firefox);
                string browserNow = "Chrome";
                Bookmarks.Browser = delegate { return browserNow; };
                Bookmarks.FilesFor = delegate(string browser) { return new List<string> { browser == "Firefox" ? firefox : chromium }; };
                string askedLine = null;
                Security.Bookmark = delegate(string word)
                {
                    string[] pick = Bookmarks.Ask(word);
                    askedLine = pick == null ? null : pick[2];
                    return pick;
                };
                Security.Drop();
                // 0. A word close to a bookmark: no app first, then her bookmark question, with no lookup, and her brain's copy
                //    of the result, her transcript line and a phone never carry the bookmark.
                foreach (string asking in new[] { "app", "router" })
                {
                    lock (looked) looked.Clear();
                    askedLine = null;
                    string marked;
                    if (asking == "app") marked = DoTool("open_app", new ToolArguments { Name = "pss" });
                    else
                    {
                        string routedTool;
                        ToolArguments routedArgs;
                        if (!Hands.Direct("open pss", out routedTool, out routedArgs) || routedTool != "open_website" || !routedArgs.Guessed) throw new Exception("\"open pss\" didn't reach her guessed-site path.");
                        marked = DoTool(routedTool, routedArgs);
                    }
                    string shown = Security.Said(marked);
                    // Her line between the two is any one from her bookmark pool.
                    const string noApp = "No app called pss is installed on this PC. ", mark = " PSS Portal (pss-portal.net)";
                    string between = shown.StartsWith(noApp, StringComparison.Ordinal) && shown.EndsWith(mark, StringComparison.Ordinal) && shown.Length > noApp.Length + mark.Length ? shown.Substring(noApp.Length, shown.Length - noApp.Length - mark.Length) : null;
                    // Compare the exact filled line that was offered. Filling
                    // a second time can choose different words or omit a name.
                    bool pooled = !string.IsNullOrWhiteSpace(askedLine) && between == askedLine;
                    if (!Security.IsHold(marked) || !pooled || looked.Count != 0 || !Security.Guessing)
                        throw new Exception("A word close to a bookmark wasn't asked about from their bookmarks (" + asking + "): " + shown + " / " + looked.Count + " looked up");
                    if (marked.Contains("PSS Portal") || marked.Contains("pss-portal") || Security.Unshared(shown).Contains("pss-portal") || Security.Unshared(shown).Contains("PSS Portal"))
                        throw new Exception("Her bookmark got into what leaves her bubble: " + marked);
                    int opensBefore = launches.Count;
                    string openedMark = SiteAnswer(true);
                    if (launches.Count != opensBefore + 1 || launches[launches.Count - 1] != "https://pss-portal.net/home") throw new Exception("Yes to her bookmark question didn't open it: " + openedMark);
                    launches.RemoveAt(launches.Count - 1);
                }
                // Firefox's compressed backup, and a name that starts the word's site.
                browserNow = "Firefox";
                Bookmarks.Mark foxMark = Bookmarks.Find("zorbq");
                browserNow = "Chrome";
                if (foxMark == null || foxMark.Title != "Zorbq Hub" || foxMark.Address != "https://zorbqhub.org/") throw new Exception("Firefox's bookmark backup wasn't read: " + (foxMark == null ? "none" : foxMark.Title));
                if (Bookmarks.Find("zorbqa") != null || Bookmarks.Find("xyz") != null) throw new Exception("A word nothing like a bookmark matched one.");
                checks.Add("PASS a word that is no app says so first, then asks with a line from her bookmark pool about the closest of the default browser's bookmarks (Chromium's file and Firefox's compressed backup), with no lookup, opening it on a yes; her brain's result, transcripts and phone never carry the bookmark");
                Security.Drop();
                // 1. An app that isn't installed, with a site at .net: she asks about it and opens nothing.
                sites.Add("zorbqa.net");
                string held = DoTool("open_app", new ToolArguments { Name = "zorbqa" });
                if (!Security.IsHold(held) || Security.Said(held) != "No app called zorbqa is installed on this PC. Is it a website? zorbqa.net" || !Security.Guessing || launches.Count != 0)
                    throw new Exception("An app that isn't installed wasn't asked about as a website: " + Security.Said(held));
                // 2. Her bubble shows Yes and No for it, and Yes opens it once and takes the keys away.
                OfferSiteChoice();
                if (!box.Choosing) throw new Exception("Her website question showed no Yes and No keys.");
                string opened = SiteAnswer(true);
                OfferSiteChoice();
                if (launches.Count != 1 || launches[0] != "https://zorbqa.net/" || box.Choosing || Security.Guessing)
                    throw new Exception("Yes to her website question didn't open it once, or the keys stayed: " + opened + " / " + string.Join(" ", launches.ToArray()));
                // 3. No leaves it, and she says so.
                held = DoTool("open_app", new ToolArguments { Name = "zorbqa" });
                OfferSiteChoice();
                string declined = SiteAnswer(false);
                OfferSiteChoice();
                if (!Security.IsHold(held) || declined != Security.Left || launches.Count != 1 || box.Choosing)
                    throw new Exception("No to her website question opened it or said nothing: " + declined);
                // 4. A click on the bubble's key answers too: the yes runs off her window's thread and opens it.
                DoTool("open_app", new ToolArguments { Name = "zorbqa" });
                OfferSiteChoice();
                box.Pick(true);
                DateTime clickedAt = DateTime.UtcNow;
                while (DateTime.UtcNow - clickedAt < TimeSpan.FromSeconds(5)) { lock (launches) if (launches.Count == 2) break; Application.DoEvents(); Thread.Sleep(20); }
                if (launches.Count != 2 || launches[1] != "https://zorbqa.net/" || box.Choosing) throw new Exception("Clicking Yes in her bubble didn't open the site.");
                checks.Add("PASS an app that isn't installed is said first and then asked about as a website (\"No app called zorbqa is installed on this PC. Is it a website? zorbqa.net\"), and Yes in her bubble, a said or typed yes, opens it once; a no leaves it and says so");

                // 5. No app and no site: she says there's neither, after looking up all three.
                lock (looked) looked.Clear();
                string neither = DoTool("open_app", new ToolArguments { Name = "zorbqb" });
                if (neither != "No app called zorbqb is installed on this PC. There's no site at zorbqb.com, zorbqb.net or zorbqb.io." || !Hands.Failed(neither) || Security.Holding != null || looked.Count != 3)
                    throw new Exception("No app and no site wasn't said plainly: " + neither + " / " + looked.Count + " looked up");
                // 6. A word with no site, then "do it": the other way, an app, is tried, and she says neither is there.
                Security.Drop();
                string noSite = DoTool("open_website", new ToolArguments { Site = "zorbqc", Guessed = true });
                string push, pushTool;
                ToolArguments pushArgs;
                if (!Security.IsNoSite(noSite) || !Hands.Direct("do it", out pushTool, out pushArgs) || pushTool != "do_again") throw new Exception("\"do it\" after a word with no site didn't reach her last command: " + noSite);
                push = DoTool(pushTool, pushArgs);
                if (push != "No app called zorbqc is installed on this PC. There's no site at zorbqc.com, zorbqc.net or zorbqc.io." || againTool != "open_app")
                    throw new Exception("\"do it\" after no site didn't try it as an app: " + push);
                // 7. An app not found, then "do it" once the site answers: tried as a website, and she asks about it.
                DoTool("open_app", new ToolArguments { Name = "zorbqe" });
                sites.Add("zorbqe.com");
                if (!Hands.Direct("just do it", out pushTool, out pushArgs) || pushTool != "do_again") throw new Exception("\"just do it\" after a missing app didn't reach her last command.");
                push = DoTool(pushTool, pushArgs);
                if (push != "Is it a website? zorbqe.com" || againTool != "open_website" || !Security.Guessing) throw new Exception("\"just do it\" after a missing app didn't try it as a website: " + push);
                Security.Drop();
                // 8. Past the minute, "again" runs the same command as it was.
                DoTool("open_app", new ToolArguments { Name = "zorbq f" });
                Hands.CommandAt = DateTime.UtcNow.AddSeconds(-90);
                push = AgainTool();
                if (!push.StartsWith("No app called zorbq f", StringComparison.Ordinal) || againTool != "open_app") throw new Exception("\"again\" past the minute didn't repeat the command as it was: " + push);
                if (launches.Count != 2) throw new Exception("Trying the other way opened something without a yes: " + string.Join(" ", launches.ToArray()));
                checks.Add("PASS \"do it\" within a minute of a failed opening tries the other way: a word with no site as an app, a missing app as a website asked about first; past the minute \"again\" repeats it as it was");
            }
            finally
            {
                Security.Drop();
                OfferSiteChoice();
                Security.Bookmark = bookmarkWas;
                Bookmarks.Browser = browserWas;
                Bookmarks.FilesFor = filesWas;
                foreach (string file in made) try { System.IO.File.Delete(file); } catch (Exception caughtOne) { DesktopNeon.Brain.Caught(caughtOne); }
                Hands.Run = runWas;
                Hands.Browse = browseWas;
                Hands.HasSite = hasWas;
                Hands.RunAgain = againWas;
                Hands.CommandAt = commandWas;
                preferences.QuickHands = quickWas;
            }
        }
#endif
    }
}
