using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;

namespace CapriDesktop
{
    // The language learner, under TOOLS > Learning, on her Budget window's parts: lists down the left under her
    // headings, framed boards on the right, Cards, Places and Adventure as its tabs.
    internal sealed partial class Mainframe
    {
        private LearnSheet learnSheet;

        internal void OpenLearn()
        {
            if (learnSheet == null || learnSheet.IsDisposed) learnSheet = Kept(new LearnSheet(this, SheetZoom(LearnSheet.Wide, LearnSheet.Tall)));
            learnSheet.Refill();
            if (!learnSheet.Visible) learnSheet.Show();
            if (learnSheet.WindowState == FormWindowState.Minimized) learnSheet.WindowState = FormWindowState.Normal;
            learnSheet.Activate();
        }

        // For checks: what the window reads now, a tab, an answer pressed, its picture.
        internal string LearnState { get { return learnSheet == null || learnSheet.IsDisposed ? null : learnSheet.State; } }
        internal void LearnTab(int which) { if (learnSheet != null && !learnSheet.IsDisposed) learnSheet.ShowTab(which); }
        internal void LearnSwitch() { if (learnSheet != null && !learnSheet.IsDisposed) learnSheet.Switch(); }
        internal void LearnPick(string place) { if (learnSheet != null && !learnSheet.IsDisposed) learnSheet.Pick(place); }
        internal bool LearnAnswer(int at) { return learnSheet != null && !learnSheet.IsDisposed && learnSheet.Press(at); }
        internal string LearnCrowded { get { return learnSheet == null || learnSheet.IsDisposed ? null : learnSheet.Crowded(); } }
        internal void LearnPicture(string path) { if (learnSheet != null && !learnSheet.IsDisposed) learnSheet.Picture(path); }
        internal void CloseLearn() { if (learnSheet != null && !learnSheet.IsDisposed) learnSheet.Close(); }
        internal LearnDrill LearnDrillNow { get { return learnSheet == null || learnSheet.IsDisposed ? null : learnSheet.Drill; } }
        internal void LearnDrillKey(string which)
        {
            if (learnSheet == null || learnSheet.IsDisposed || learnSheet.Drill == null) return;
            if (which == "next") learnSheet.Drill.Next();
            else if (which == "test") learnSheet.Drill.StartTest();
            if (which == "stage") learnSheet.SwitchStage(); else learnSheet.Refill();
        }
        // For checks: each card of the round matched, right or with the one after its own.
        internal void LearnMatchAll(bool right)
        {
            LearnDrill drill = LearnDrillNow;
            if (drill == null || drill.Phase != "match") return;
            for (int i = 0; i < drill.Round.Count; i++)
            {
                string answer = drill.Round[i].Answer;
                if (!right) answer = drill.Choices[(drill.Choices.IndexOf(answer) + 1) % drill.Choices.Count];
                learnSheet.PickCard(i);
                learnSheet.PickRomaji(drill.Choices.IndexOf(answer));
            }
        }
#if CHECKS
        internal string LearnPace() { return learnSheet == null || learnSheet.IsDisposed ? "no window" : learnSheet.PaceCheck(); }
#endif

        private sealed class LearnSheet : ModSheet
        {
            internal const int Wide = 980, Tall = 640, ListLeft = 28, ListWide = 344, RowTall = 44;
            private static readonly int[] HeadTops = { 92, 266, 440 }, ListTops = { 124, 298, 472 }, ListTalls = { 124, 124, 140 };
            internal const int BoardLeft = ListLeft + ListWide + 28;
            private readonly Key cards, places, adventure, setup, switchKey;
            // On Setup, the check picked: "brain" or "jmdict".
            internal string Check = "brain";
            internal string Getting;
            private readonly Label language;
            private readonly Head[] heads = new Head[3], rightHeads = new Head[3];
            private readonly List<ScrollPanel> lists = new List<ScrollPanel>();
            private readonly SlimBar[] bars = new SlimBar[3];
            private readonly LearnBoard[] boards = new LearnBoard[3];
            private readonly Key[] answers = new Key[4];
            private readonly Key fightKey;
            // 0 cards, 1 places, 2 adventure, 3 setup.
            private int tab;
            private LearnPlace picked;
            internal LearnFight Fight;
            internal string Said;
            // The cards as rounds of three: the drill on now, a romaji key under each card, Next, the key to words, Test.
            internal LearnDrill Drill;
            private LearnPlace drillPlace;
            private readonly Key[] romaji = new Key[LearnDrill.RoundSize];
            private readonly Key nextKey, testKey, stageKey;
            internal const int CardSize = 150, CardGap = 22, CardsTop = 24;

            internal LearnSheet(Mainframe owner, float zoom) : base(owner, zoom, "Languages", "LANGUAGES >", Wide, Tall)
            {
                ShowInTaskbar = true;
                Tucks(null);
                cards = Make("Cards", 200, 17, 110, 24, delegate { ShowTab(0); });
                places = Make("Places", 316, 17, 110, 24, delegate { ShowTab(1); });
                adventure = Make("Adventure", 432, 17, 110, 24, delegate { ShowTab(2); });
                setup = Make("Setup", 548, 17, 110, 24, delegate { ShowTab(3); });
                language = Words("", 24, 54, 400, 22, Type(12f * zoom, true), White);
                for (int i = 0; i < 3; i++)
                {
                    heads[i] = Heading(this, "", new Point(Z(ListLeft - 4), Z(HeadTops[i])), Type(10f * zoom, true), White, ListWide + 31);
                    ScrollPanel list = new ScrollPanel { BackColor = Ground, Bounds = Box(ListLeft, ListTops[i], ListWide, ListTalls[i]) };
                    SlimBar bar = new SlimBar { Bounds = new Rectangle(list.Right + Z(3), list.Top + Z(2), Z(SlimBar.Thin), list.Height - Z(4)), BackColor = Ground };
                    list.Scrolled += delegate { bar.Invalidate(); };
                    Controls.Add(list);
                    bar.Watch(list);
                    Controls.Add(bar);
                    lists.Add(list);
                    bars[i] = bar;
                }
                for (int i = 0; i < 3; i++) rightHeads[i] = Heading(this, "", new Point(Z(BoardLeft + 10), Z(HeadTops[i])), Type(10f * zoom, true), White, Wide - 20 - BoardLeft);
                for (int i = 0; i < 3; i++)
                {
                    boards[i] = new LearnBoard(this, i) { Bounds = Box(BoardLeft + 10, ListTops[i] - 4, Wide - 24 - BoardLeft - 10, ListTalls[i] + 8), Font = Type(9.5f * zoom) };
                    Controls.Add(boards[i]);
                }
                // The four answers inside the last board, two by two; on Places its key to fight the place.
                int answerWide = (Wide - 24 - BoardLeft - 10 - 3 * 14) / 2;
                for (int i = 0; i < 4; i++)
                {
                    int at = i;
                    answers[i] = Make("", 0, 0, answerWide, 42, delegate { Press(at); });
                    Controls.Remove(answers[i]);
                    answers[i].Location = new Point(Z(14 + (i % 2) * (answerWide + 14)), Z(18 + (i / 2) * 56));
                    boards[2].Controls.Add(answers[i]);
                }
                fightKey = Make("Learn this deck", 0, 0, 180, 30, delegate { if (picked != null) { if (Learn.WordsOpen(Learn.Book)) { Learn.Book.Stage = LearnDrill.Words; Learn.Save(); } ShowTab(0); } });
                Controls.Remove(fightKey);
                fightKey.Location = new Point(Z(14), Z(18));
                boards[2].Controls.Add(fightKey);
                // Setup's key under the picked check's lines, as the 3D printing book's first entry has it.
                switchKey = Make("Switch on", 0, 0, 180, 30, delegate { Switch(); });
                Controls.Remove(switchKey);
                switchKey.Location = new Point(Z(14), Z(94));
                boards[0].Controls.Add(switchKey);
                // The round's keys in its board: a romaji key under each card, then Next, the key to words and Test.
                for (int i = 0; i < romaji.Length; i++)
                {
                    int at = i;
                    romaji[i] = Make("", 0, 0, CardSize, 40, delegate { PickRomaji(at); });
                    Controls.Remove(romaji[i]);
                    romaji[i].Location = new Point(Z(26 + i * (CardSize + CardGap)), Z(204));
                    boards[1].Controls.Add(romaji[i]);
                }
                nextKey = Make("Next", 0, 0, 170, 36, delegate { if (Drill != null) { Drill.Next(); Refill(); } });
                stageKey = Make("Words", 0, 0, 148, 36, delegate { SwitchStage(); });
                testKey = Make("Test", 0, 0, 148, 36, delegate { if (Drill != null) { Drill.StartTest(); Refill(); } });
                foreach (Key key in new[] { nextKey, stageKey, testKey }) Controls.Remove(key);
                nextKey.Location = new Point(Z(26), Z(314));
                stageKey.Location = new Point(Z(214), Z(314));
                testKey.Location = new Point(Z(370), Z(314));
                foreach (Key key in new[] { nextKey, stageKey, testKey }) boards[1].Controls.Add(key);
                Frame.Fit(this);
                ResumeLayout(false);
                ShowTab(0);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                foreach (ScrollPanel list in lists) if (list.Visible) LeftColumn.Frame(e.Graphics, list, Zoom);
            }

            internal float Z1 { get { return Zoom; } }
            internal int TabShown { get { return tab; } }
            internal LearnPlace Picked { get { return picked; } }

            internal void ShowTab(int which)
            {
                tab = which;
                Key[] keys = { cards, places, adventure, setup };
                for (int i = 0; i < keys.Length; i++)
                {
                    keys[i].Accent = i == which ? Cyan : Rose;
                    keys[i].Status = i == which ? "Shown" : null;
                    keys[i].Invalidate();
                }
                Refill();
            }

            // The drill for the stage the book is on (words only once they are open), made again when the stage or place changes.
            private void EnsureDrill()
            {
                LearnBook book = Learn.Book;
                string set = book.Stage == LearnDrill.Words && !Learn.WordsOpen(book) ? LearnDrill.Katakana : book.Stage;
                LearnPlace place = Place();
                if (Drill != null && (Drill.Set == set || Drill.Testing) && drillPlace == place) return;
                drillPlace = place;
                Drill = new LearnDrill(set, delegate(string which) { return Learn.DrillItems(which, place); }, null);
                Drill.Ended = delegate(string which, bool passed) { return Learn.TestEnded(which, passed, place); };
            }

            // To words once the letters' test is passed, and back to the letters.
            internal void SwitchStage()
            {
                LearnBook book = Learn.Book;
                if (!Learn.WordsOpen(book)) return;
                book.Stage = book.Stage == LearnDrill.Words ? LearnDrill.Katakana : LearnDrill.Words;
                Learn.Save();
                Drill = null;
                Refill();
            }

            internal void PickCard(int at) { if (Drill == null) return; Drill.PickCard(at); Refill(); }

            internal void PickRomaji(int at) { if (Drill == null || at >= Drill.Choices.Count) return; Drill.PickRomaji(Drill.Choices[at]); Refill(); }

            // Whether the drill's set has had its test passed.
            internal bool SetPassed { get { return Drill != null && Learn.Book.Passed.Contains(Drill.Set == LearnDrill.Words && drillPlace != null ? LearnDrill.Words + ":" + drillPlace.Name : Drill.Set); } }

            // Setup: the picked check on or off; JMdict fetched first when it isn't laid.
            internal void Switch()
            {
                LearnBook book = Learn.Book;
                if (Check == "brain") { book.CheckByBrain = !book.CheckByBrain; Learn.Save(); Refill(); return; }
                if (Getting != null) return;
                bool on = !book.CheckByDictionary;
                if (on && !LearnDictionary.Ready) Getting = "Getting it";
                Learn.SetDictionary(on, delegate(string why)
                {
                    try { BeginInvoke((Action)delegate { if (IsDisposed) return; Getting = why; Refill(); }); }
                    catch (InvalidOperationException) { }
                });
                Refill();
            }

            internal void PickCheck(string which) { Check = which; Refill(); }

            internal void Pick(string name)
            {
                LearnPlace place = Learn.Book.Places.Find(one => one.Name == name);
                if (place == null || !Learn.Open(Learn.Book, place)) return;
                picked = place;
                Fight = null;
                Refill();
            }

            // The place in work: the one picked, else the furthest open one.
            private LearnPlace Place()
            {
                LearnBook book = Learn.Book;
                if (picked != null && book.Places.Contains(picked)) return picked;
                LearnPlace open = book.Places[0];
                foreach (LearnPlace place in book.Places) if (Learn.Open(book, place)) open = place;
                return picked = open;
            }

            internal bool Press(int at)
            {
                if (tab == 2 && at >= 0 && at < answers.Length && answers[at].Visible)
                {
                    // A choice carries the story on.
                    LearnPlace here = Place();
                    Learn.Tell(here, answers[at].Text, delegate { try { BeginInvoke((Action)delegate { if (!IsDisposed) Refill(); }); } catch (InvalidOperationException) { } });
                    return true;
                }
                if (tab != 0 || Fight == null || Fight.Foe == null || at < 0 || at >= answers.Length || !answers[at].Visible) return false;
                Said = Learn.Answer(Fight, answers[at].Text);
                Refill();
                return true;
            }

            internal void Refill()
            {
                LearnBook book = Learn.Book;
                LearnPlace place = Place();
                // A place short of cards asks the brains for more; the window fills again when they come.
                Learn.Grow(place, delegate
                {
                    try { BeginInvoke((Action)delegate { if (IsDisposed) return; Refill(); }); }
                    catch (InvalidOperationException) { }
                });
                language.Text = book.Language + "  Level " + book.Level;
                if (tab == 0) EnsureDrill();
                string stageTitle = Drill == null ? "" : Drill.Set == LearnDrill.Hiragana ? "LETTERS: HIRAGANA" : Drill.Set == LearnDrill.Katakana ? "LETTERS: KATAKANA" : "WORDS: " + place.Name.ToUpperInvariant();
                string roundTitle = Drill == null ? "" : Drill.Testing ? "TEST" : Drill.Phase == "match" ? "MATCH THEM" : "THIS ROUND";
                string[] lefts = tab == 0 ? new[] { "YOU", place.Name.ToUpperInvariant(), "LEARNT" } : tab == 1 ? new[] { "PLACES", place.Name.ToUpperInvariant() + "'S CARDS", "TODAY" } : tab == 3 ? new[] { "CHECKS", "", "" } : new[] { "WORDS IN IT", "", "" };
                string[] rights = tab == 0 ? new[] { stageTitle, roundTitle, "" } : tab == 1 ? new[] { "THE PLACE", "", "LEARN" } : tab == 3 ? new[] { Check == "brain" ? "SECOND BRAIN" : "JMDICT", "", "" } : new[] { "STORY", "", "WHAT DO YOU SAY?" };
                // Setup's check takes the right's top two boards as one.
                boards[0].Bounds = Box(BoardLeft + 10, ListTops[0] - 4, Wide - 24 - BoardLeft - 10, tab == 0 ? 70 : (tab == 3 ? ListTops[1] + ListTalls[1] - ListTops[0] : ListTalls[0]) + 8);
                // Cards: the stage's figures in a short board, the round in one tall board under its heading.
                rightHeads[1].Location = new Point(Z(BoardLeft + 10), Z(tab == 0 ? 218 : HeadTops[1]));
                boards[1].Bounds = tab == 0 ? Box(BoardLeft + 10, 246, Wide - 24 - BoardLeft - 10, 370) : Box(BoardLeft + 10, ListTops[1] - 4, Wide - 24 - BoardLeft - 10, ListTalls[1] + 8);
                // The Adventure starts its story the first time it shows at a place.
                if (tab == 2 && (Learn.Story == null || Learn.Story.Place != place.Name))
                    Learn.Tell(place, null, delegate { try { BeginInvoke((Action)delegate { if (!IsDisposed) Refill(); }); } catch (InvalidOperationException) { } });
                // A heading with nothing under it goes, its list or board with it.
                for (int i = 0; i < 3; i++)
                {
                    heads[i].Text = lefts[i]; heads[i].Visible = lists[i].Visible = bars[i].Visible = lefts[i].Length > 0; heads[i].Invalidate();
                    rightHeads[i].Text = rights[i]; rightHeads[i].Visible = boards[i].Visible = rights[i].Length > 0; rightHeads[i].Invalidate();
                }
                if (tab == 0) FillCards(book, place);
                else if (tab == 1) FillPlaces(book, place);
                else if (tab == 3) FillSetup(book);
                else FillStory(place);
                bool on = Check == "brain" ? book.CheckByBrain : book.CheckByDictionary;
                switchKey.Visible = tab == 3;
                switchKey.Text = Getting == "Getting it" && Check == "jmdict" ? "Getting it" : on ? "Switch off" : "Switch on";
                switchKey.AccessibleName = switchKey.Text + ": " + (Check == "brain" ? "second brain" : "JMdict");
                bool fighting = false;
                bool drilling = tab == 0 && Drill != null;
                for (int i = 0; i < romaji.Length; i++)
                {
                    romaji[i].Visible = drilling && Drill.Phase == "match" && i < Drill.Choices.Count;
                    romaji[i].Text = drilling && i < Drill.Choices.Count ? Drill.Choices[i] : "";
                    romaji[i].Accent = drilling && Drill.Picked >= 0 && Drill.Matched[Drill.Picked] == romaji[i].Text ? Cyan : Rose;
                    romaji[i].AccessibleName = "Romaji: " + romaji[i].Text;
                    romaji[i].Invalidate();
                }
                nextKey.Visible = testKey.Visible = drilling;
                nextKey.Dimmed = drilling && Drill.Phase == "match";
                testKey.Dimmed = drilling && (Drill.Testing || !Drill.TestReady || Drill.Phase == "match");
                stageKey.Visible = drilling && Learn.WordsOpen(book);
                stageKey.Text = drilling && Drill.Set == LearnDrill.Words ? "Letters" : "Words";
                LearnStory story = tab == 2 && Learn.Story != null && Learn.Story.Place == place.Name ? Learn.Story : null;
                List<string> four = fighting ? Learn.Answers(place, Fight.Foe) : story != null ? story.Options.ConvertAll(one => Learn.Swapped(one, place)) : new List<string>();
                for (int i = 0; i < answers.Length; i++)
                {
                    answers[i].Visible = (fighting || story != null) && i < four.Count;
                    answers[i].Text = i < four.Count ? four[i] : "";
                    answers[i].AccessibleName = "Answer: " + answers[i].Text;
                }
                fightKey.Visible = tab == 1 && Learn.CardsOf(place).Count > 0;
                foreach (LearnBoard board in boards) board.Invalidate();
            }

            private void FillCards(LearnBook book, LearnPlace place)
            {
                Fill(0, new List<string[]>
                {
                    new[] { "XP", "to level " + (book.Level + 1), book.Xp + " / " + Learn.ToNextLevel(book) },
                    new[] { "Streak", book.PlayedOn ?? "not yet", book.Streak + (book.Streak == 1 ? " day" : " days") },
                });
                List<string[]> deck = new List<string[]>();
                foreach (LearnCard card in Learn.CardsOf(place)) deck.Add(new[] { card.Word, card.Reading ?? "", Next(card) });
                Fill(1, deck);
                int words = 0, sentences = 0, done = 0;
                foreach (LearnPlace each in book.Places)
                {
                    words += Learn.Learnt(each);
                    List<LearnCard> cards = Learn.CardsOf(each);
                    sentences += cards.FindAll(card => card.Learnt && !string.IsNullOrEmpty(card.Sentence)).Count;
                    if (cards.Count > 0 && cards.TrueForAll(card => card.Learnt)) done++;
                }
                Fill(2, new List<string[]>
                {
                    new[] { "Words", "", words.ToString(CultureInfo.InvariantCulture) },
                    new[] { "Sentences", "", sentences.ToString(CultureInfo.InvariantCulture) },
                    new[] { "Places done", "", done + " of " + book.Places.Count },
                });
            }

            private void FillPlaces(LearnBook book, LearnPlace place)
            {
                List<string[]> rows = new List<string[]>();
                foreach (LearnPlace each in book.Places)
                {
                    bool open = Learn.Open(book, each);
                    rows.Add(new[] { each.Name, open ? (each == place ? "picked" : "open") : "opens at " + book.Places[Math.Max(0, book.Places.IndexOf(each) - 1)].Name, open ? Learn.Learnt(each) + " / " + each.Cards.Count : "", open ? each.Name : null });
                }
                Fill(0, rows);
                List<string[]> deck = new List<string[]>();
                foreach (LearnCard card in Learn.CardsOf(place)) deck.Add(new[] { card.Word, (card.Reading ?? "") + (string.IsNullOrEmpty(card.Meaning) ? "" : ", " + card.Meaning), Next(card) });
                Fill(1, deck);
                Fill(2, new List<string[]>
                {
                    new[] { "Due now", "", Learn.Due(book, place).FindAll(card => card.Due != DateTime.MinValue).Count.ToString(CultureInfo.InvariantCulture) },
                    new[] { "New today", "", (book.NewOn == Learn.Now().Date.ToString("yyyy-MM-dd") ? book.NewToday : 0) + " of " + Learn.NewADay },
                    new[] { "Learnt", "", Learn.Learnt(place) + " of " + Learn.CardsOf(place).Count },
                });
            }

            // Setup's checks, each with its state; the picked one lit.
            private void FillSetup(LearnBook book)
            {
                Fill(0, new List<string[]>
                {
                    new[] { "Second brain", Check == "brain" ? "picked" : "a free brain", book.CheckByBrain ? "On" : "Off", "check:brain" },
                    new[] { "JMdict", Check == "jmdict" ? "picked" : "the dictionary", book.CheckByDictionary ? "On" : Getting == "Getting it" ? "Getting it" : "Off", "check:jmdict" }
                });
                Fill(1, new List<string[]>());
                Fill(2, new List<string[]>());
            }

            // The words the story uses, each known or new.
            private void FillStory(LearnPlace place)
            {
                List<string[]> rows = new List<string[]>();
                LearnStory story = Learn.Story != null && Learn.Story.Place == place.Name ? Learn.Story : null;
                foreach (LearnCard card in Learn.WordsIn(story, place)) rows.Add(new[] { card.Word, (card.Reading ?? "") + ", " + card.Meaning, card.Learnt ? "known" : "new" });
                Fill(0, rows);
                Fill(1, new List<string[]>());
                Fill(2, new List<string[]>());
            }

            private static string Next(LearnCard card)
            {
                if (card.Due == DateTime.MinValue) return "new";
                TimeSpan left = card.Due - Learn.Now();
                if (left <= TimeSpan.Zero) return "due";
                return left.TotalDays >= 1 ? "in " + Math.Ceiling(left.TotalDays) + " days" : left.TotalHours >= 1 ? "in " + Math.Ceiling(left.TotalHours) + " h" : "in " + Math.Ceiling(left.TotalMinutes) + " min";
            }

            // A list's rows as the Budget's: a name over what it is, its value on the right; a row with a place to pick
            // opens that place.
            private void Fill(int at, List<string[]> rows)
            {
                ScrollPanel list = lists[at];
                list.SuspendLayout();
                list.AutoScrollPosition = Point.Empty;
                for (int i = list.Controls.Count - 1; i >= 0; i--) { Control gone = list.Controls[i]; list.Controls.RemoveAt(i); gone.Dispose(); }
                // One text size for every row: names and values 9.5 as her lists, notes under them 9 in the same face; a list
                // with no notes is single rows, each name level with its value.
                bool notes = rows.Exists(row => row[1].Length > 0);
                int tall = notes ? RowTall : 30, y = 0;
                foreach (string[] row in rows)
                {
                    string name = row[0], said = row[1], value = row[2], opens = row.Length > 3 ? row[3] : null;
                    bool jp = Japanese(name);
                    Color ink = opens != null && (opens == "check:" + Check || (picked != null && opens == picked.Name)) ? Cyan : White;
                    Note title = new Note { Text = name, Font = jp ? HeldKana(9.5f * Zoom) : Held(9.5f * Zoom), ForeColor = ink, BackColor = Ground, AutoEllipsis = true, UseMnemonic = false, Bounds = new Rectangle(Z(6), Z(y + 4), Z(ListWide - 120), Z(20)) };
                    list.Controls.Add(title);
                    if (said.Length > 0) list.Controls.Add(new Note { Text = said, Font = Held(9f * Zoom), ForeColor = Faint, BackColor = Ground, AutoEllipsis = true, UseMnemonic = false, Bounds = new Rectangle(Z(6), Z(y + 22), Z(ListWide - 120), Z(18)) });
                    list.Controls.Add(new Note { Text = value, Font = Held(9.5f * Zoom, true), ForeColor = value == "due" || value == "Off" ? Hot : value == "Getting it" ? Neon.Amber : Cyan, BackColor = Ground, AutoEllipsis = true, UseMnemonic = false, TextAlign = ContentAlignment.MiddleRight, Bounds = new Rectangle(Z(ListWide - 116), Z(y + 4), Z(104), Z(20)) });
                    if (opens != null)
                    {
                        string place = opens;
                        title.Cursor = Cursors.Hand;
                        title.Click += delegate { if (place.StartsWith("check:", StringComparison.Ordinal)) PickCheck(place.Substring(6)); else Pick(place); };
                    }
                    y += tall;
                }
                list.ResumeLayout(true);
                bars[at].Invalidate();
            }

            internal static bool Japanese(string text) { if (text == null) return false; foreach (char c in text) if (c >= 0x3000) return true; return false; }

            // Her look has no Japanese letters of its own, so kana and kanji are drawn in Windows' own Japanese face.
            internal static Font Kana(float size) { return new Font("Yu Gothic UI", size, FontStyle.Bold, GraphicsUnit.Point); }
            private static Font HeldKana(float size) { return Fonts.Of("Yu Gothic UI", size, FontStyle.Bold, GraphicsUnit.Point); }

            internal string State
            {
                get
                {
                    LearnBook book = Learn.Book;
                    LearnPlace place = Place();
                    string[] names = { "Cards", "Places", "Adventure", "Setup" };
                    List<string> shown = new List<string>();
                    foreach (Key answer in answers) if (answer.Visible) shown.Add(answer.Text);
                    return names[tab] + " | " + book.Language + " level " + book.Level + ", XP " + book.Xp + " | " + place.Name + " " + Learn.Learnt(place) + "/" + Learn.CardsOf(place).Count
                        + " | drill " + (Drill == null ? "none" : Drill.Set + " " + Drill.Phase + (Drill.Testing ? " test" : "") + " " + string.Join("/", Drill.Round.ConvertAll(one => one.Front).ToArray()) + " seen " + Drill.Seen + "/" + Drill.Items.Count) + " | answers " + string.Join("/", shown.ToArray())
                        + " | rows " + lists[0].Controls.Count + "/" + lists[1].Controls.Count + "/" + lists[2].Controls.Count + " | said " + (Said ?? "-");
                }
            }
        }

        // The right of the learner: this fight's figures, the foe with its HP, and the ground the answers sit on; on
        // Places the picked place's figures. Drawn as the Budget's boards are.
        private sealed class LearnBoard : Control
        {
            private readonly LearnSheet sheet;
            private readonly int part;

            internal LearnBoard(LearnSheet owner, int part)
            {
                sheet = owner;
                this.part = part;
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
                BackColor = Ground;
                AccessibleName = "Languages";
            }

            private float S { get { return sheet.Z1; } }
            private int Z(float value) { return (int)Math.Round(value * S); }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.Clear(Ground);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
                Rectangle box = new Rectangle(0, 0, (int)Math.Round(Width / S), (int)Math.Round(Height / S));
                LearnBook book = Learn.Book;
                LearnFight fight = sheet.Fight;
                int tab = sheet.TabShown;
                if (tab == 0) { if (part == 0) DrawFigures(g, box); else if (part == 1) DrawRound(g, box); return; }
                if (tab == 3)
                {
                    if (part != 0) return;
                    // The picked check as the 3D printing book's first entry: on or off, what it does and needs, its key.
                    Frame(g, box);
                    bool brain = sheet.Check == "brain", on = brain ? book.CheckByBrain : book.CheckByDictionary;
                    string why = !brain && sheet.Getting != null && sheet.Getting != "Getting it" ? sheet.Getting : null;
                    Write(g, on ? "On" : "Off", Type(10.5f * S, true), on ? Cyan : Hot, new Rectangle(box.X + 14, box.Y + 12, 200, 22), false);
                    string[] lines = brain
                        ? new[] { "A second free brain reads each new batch of cards and drops one it finds wrong.", "Cards come a little slower. Only the cards are sent, nothing of yours." }
                        : new[] { "Each new card's word and meaning looked up in JMdict; one it doesn't know is dropped.", "About 11 MB, fetched once from our release; 63 MB on this PC." };
                    for (int i = 0; i < lines.Length; i++) Write(g, lines[i], Type(9.5f * S, true), White, new Rectangle(box.X + 14, box.Y + 38 + i * 22, box.Width - 28, 20), false);
                    if (!brain) Write(g, why ?? LearnDictionary.Credit, Type(9f * S), why != null ? Hot : Faint, new Rectangle(box.X + 14, box.Y + 134, box.Width - 28, 20), false);
                    return;
                }
                if (tab == 2 && part == 2) { Frame(g, box); return; }
                if (tab == 2 && part == 0 && Learn.Story != null && sheet.Picked != null && Learn.Story.Place == sheet.Picked.Name)
                {
                    Frame(g, box);
                    int ly = box.Y + 10;
                    foreach (string line in Learn.Story.Lines)
                    {
                        Point at = new Point(Z(box.X + 14), Z(ly));
                        foreach (string piece in Pieces(Learn.Swapped(line, sheet.Picked)))
                        {
                            bool jp = LearnSheet.Japanese(piece);
                            using (Font face = jp ? LearnSheet.Kana(9.5f * S) : Type(9.5f * S))
                            {
                                TextRenderer.DrawText(g, piece, face, at, jp ? Cyan : White, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
                                at.X += TextRenderer.MeasureText(g, piece, face, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width;
                            }
                        }
                        ly += 22;
                    }
                    return;
                }
                if (tab == 2) { if (part == 0) { Frame(g, box); Write(g, "No stories yet", Type(9.5f * S), Faint, new Rectangle(box.X + 14, box.Y + 14, box.Width - 28, 24), false); } return; }
                if (tab == 1)
                {
                    if (part == 2 && sheet.Picked != null && sheet.Picked.Cards.Count > 0) { Frame(g, box); return; }
                    if (part != 0) return;
                    LearnPlace place = sheet.Picked;
                    if (place == null) return;
                    Figures(g, box, new[] { "Cards", "Learnt", "Due now" }, new[] { Learn.CardsOf(place).Count.ToString(CultureInfo.InvariantCulture), Learn.Learnt(place).ToString(CultureInfo.InvariantCulture), Learn.Due(book, place).FindAll(card => card.Due != DateTime.MinValue).Count.ToString(CultureInfo.InvariantCulture) }, new[] { White, Cyan, Hot });
                    return;
                }
                Frame(g, box);
                if (part == 0)
                {
                    bool on = fight != null && fight.Foe != null;
                    Figures(g, box, new[] { "Foe HP", "Your HP", "Combo", "XP if won" },
                        new[] { on ? fight.FoeHp + " / " + Learn.FoeHp : "-", fight == null ? "-" : fight.Hp + " / " + Learn.YourHp, fight == null ? "-" : "x" + fight.Combo, "+" + Learn.WinXp },
                        new[] { Hot, Cyan, Neon.Amber, White });
                }
                else if (part == 1)
                {
                    if (fight == null || fight.Foe == null)
                    {
                        string said = sheet.Said == "lost" ? "Beaten" : sheet.Said == "cleared" ? "All beaten for now" : "No cards yet";
                        Write(g, said, Type(10f * S, true), Faint, new Rectangle(box.X + 14, box.Y + 14, box.Width - 28, box.Height - 28), true);
                        return;
                    }
                    using (Font big = LearnSheet.Kana(30f * S)) Write(g, fight.Foe.Word, (Font)big.Clone(), White, new Rectangle(box.X, box.Y + 6, box.Width, 70), true);
                    Write(g, fight.Foe.Reading ?? "", Type(9f * S), Faint, new Rectangle(box.X, box.Y + 78, box.Width, 18), true);
                    Rectangle hp = new Rectangle(box.X + box.Width / 4, box.Y + 96, box.Width / 2, 8);
                    using (Brush empty = new SolidBrush(Edge)) g.FillRectangle(empty, Scaled(hp));
                    using (Brush full = new SolidBrush(Hot)) g.FillRectangle(full, Scaled(new Rectangle(hp.X, hp.Y, hp.Width * fight.FoeHp / Learn.FoeHp, hp.Height)));
                    // The card's sentence and its English, small, under the foe's HP.
                    if (!string.IsNullOrEmpty(fight.Foe.Sentence))
                        Write(g, fight.Foe.Sentence + (string.IsNullOrEmpty(fight.Foe.SentenceMeans) ? "" : "   " + fight.Foe.SentenceMeans), LearnSheet.Kana(8.5f * S), Faint, new Rectangle(box.X + 10, box.Y + 106, box.Width - 20, 18), true);
                }
            }

            // The stage's figures: cards seen of all, known, missed this round, and where its test stands.
            private void DrawFigures(Graphics g, Rectangle box)
            {
                Frame(g, box);
                LearnDrill drill = sheet.Drill;
                if (drill == null) return;
                string test = drill.Testing ? "on now" : drill.TestMissed.HasValue && drill.TestMissed.Value > 0 ? drill.TestMissed.Value + " missed" : sheet.SetPassed ? "passed" : drill.TestReady ? "ready" : "after all";
                string[] names = { "Seen", "Known", "Missed", "Test" };
                string[] values = { drill.Seen + " / " + drill.Items.Count, drill.Known.ToString(CultureInfo.InvariantCulture), drill.Phase == "result" ? drill.Missed.ToString(CultureInfo.InvariantCulture) : "-", test };
                Color[] colours = { White, Cyan, Hot, drill.TestReady && !drill.Testing ? Cyan : Faint };
                int each = (box.Width - 32) / names.Length;
                for (int i = 0; i < names.Length; i++)
                {
                    int x = box.X + 16 + each * i;
                    Write(g, names[i], Type(9f * S), Faint, new Rectangle(x, box.Y + 10, each - 8, 18), false);
                    Write(g, values[i], Display(18f * S), colours[i], new Rectangle(x, box.Y + 28, each - 8, 32), false);
                }
            }

            // The round's three cards: each its kana or word (a word with its English), its romaji while it is learnt,
            // the one picked lit while matching, and right or missed once all three are matched.
            private void DrawRound(Graphics g, Rectangle box)
            {
                Frame(g, box);
                LearnDrill drill = sheet.Drill;
                if (drill == null) return;
                bool words = drill.Set == LearnDrill.Words;
                for (int i = 0; i < drill.Round.Count; i++)
                {
                    LearnDrill.Item one = drill.Round[i];
                    Rectangle card = new Rectangle(box.X + 26 + i * (LearnSheet.CardSize + LearnSheet.CardGap), box.Y + LearnSheet.CardsTop, LearnSheet.CardSize, LearnSheet.CardSize);
                    bool lit = drill.Phase == "match" && drill.Picked == i;
                    using (Pen edge = new Pen(lit ? Cyan : Edge, lit ? 2 * S : 1)) g.DrawRectangle(edge, Scaled(new Rectangle(card.X, card.Y, card.Width - 1, card.Height - 1)));
                    using (Font big = LearnSheet.Kana((words ? 24f : 34f) * S)) Write(g, one.Front, (Font)big.Clone(), White, new Rectangle(card.X, card.Y + 12, card.Width, 66), true);
                    int y = card.Y + (words ? 82 : 92);
                    if (words && !string.IsNullOrEmpty(one.English)) { Write(g, one.English, Type(10f * S), Faint, new Rectangle(card.X + 6, y, card.Width - 12, 20), true); y += 20; }
                    if (drill.Phase == "learn") Write(g, one.Answer, Type(11f * S, true), Cyan, new Rectangle(card.X, y, card.Width, 20), true);
                    else if (drill.Phase == "result")
                    {
                        bool right = drill.Matched[i] == one.Answer;
                        Write(g, right ? "right" : "missed", Type(9f * S), right ? Cyan : Hot, new Rectangle(card.X + 8, card.Y + 4, 80, 18), false);
                        Write(g, one.Answer, Type(11f * S, true), Cyan, new Rectangle(card.X, y, card.Width, 20), true);
                        if (!right) Write(g, "you said " + drill.Matched[i], Type(9.5f * S), Faint, new Rectangle(card.X, y + 20, card.Width, 18), true);
                    }
                    else if (drill.Matched[i] != null) Write(g, drill.Matched[i], Type(10f * S), Faint, new Rectangle(card.X, y, card.Width, 20), true);
                }
            }

            // A card clicked while matching is the one its romaji goes to.
            protected override void OnMouseClick(MouseEventArgs e)
            {
                base.OnMouseClick(e);
                LearnDrill drill = sheet.Drill;
                if (sheet.TabShown != 0 || part != 1 || drill == null) return;
                for (int i = 0; i < drill.Round.Count; i++)
                    if (new Rectangle(Z(26 + i * (LearnSheet.CardSize + LearnSheet.CardGap)), Z(LearnSheet.CardsTop), Z(LearnSheet.CardSize), Z(LearnSheet.CardSize)).Contains(e.Location)) { sheet.PickCard(i); return; }
            }

            // A line cut where it turns between the language and English, so each piece is drawn in its own face.
            private static List<string> Pieces(string line)
            {
                List<string> pieces = new List<string>();
                System.Text.StringBuilder now = new System.Text.StringBuilder();
                bool? jp = null;
                foreach (char c in line)
                {
                    bool here = c >= 0x3000;
                    if (jp.HasValue && here != jp.Value && !char.IsWhiteSpace(c)) { pieces.Add(now.ToString()); now.Length = 0; }
                    if (!char.IsWhiteSpace(c) || !jp.HasValue) jp = here;
                    now.Append(c);
                }
                if (now.Length > 0) pieces.Add(now.ToString());
                return pieces;
            }

            private void Figures(Graphics g, Rectangle box, string[] names, string[] values, Color[] colours)
            {
                Frame(g, box);
                int each = (box.Width - 28) / names.Length;
                for (int i = 0; i < names.Length; i++)
                {
                    Rectangle cell = new Rectangle(box.X + 14 + each * i, box.Y + 28, each - 8, 70);
                    Write(g, names[i], Type(9f * S), Faint, new Rectangle(cell.X, cell.Y, cell.Width, 18), false);
                    Write(g, values[i], Display(20f * S), colours[i], new Rectangle(cell.X, cell.Y + 20, cell.Width, 40), false);
                }
            }

            private void Frame(Graphics g, Rectangle box)
            {
                using (Pen edge = new Pen(Edge)) g.DrawRectangle(edge, Scaled(new Rectangle(box.X, box.Y, box.Width - 1, box.Height - 1)));
            }

            private void Write(Graphics g, string text, Font font, Color colour, Rectangle at, bool centred)
            {
                using (font)
                using (Brush ink = new SolidBrush(colour))
                using (StringFormat format = new StringFormat { Alignment = centred ? StringAlignment.Center : StringAlignment.Near, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter })
                    g.DrawString(text ?? "", font, ink, Scaled(at), format);
            }

            private Rectangle Scaled(Rectangle r) { return new Rectangle(Z(r.X), Z(r.Y), Z(r.Width), Z(r.Height)); }
        }
    }

#if CHECKS
    internal sealed partial class Companion
    {
        // The learner's window on a book of stand-in cards: Cards shows the foe and four answers, a right answer hits it,
        // Places lists the six with Home open; pictures of both tabs.
        private void SmokeLearnWindow(List<string> checks, string output)
        {
            string keptWas = Learn.Kept;
            List<string> wrong = new List<string>();
            try
            {
                Learn.Kept = System.IO.Path.Combine(output, "learn-window.json");
                if (System.IO.File.Exists(Learn.Kept)) System.IO.File.Delete(Learn.Kept);
                Learn.Forget();
                LearnBook book = Learn.Book;
                foreach (string[] one in new[] { new[] { "ねこ", "neko", "cat" }, new[] { "いぬ", "inu", "dog" }, new[] { "さかな", "sakana", "fish" }, new[] { "とり", "tori", "bird" } })
                    book.Places[0].Cards.Add(new LearnCard { Word = one[0], Reading = one[1], Meaning = one[2] });
                book.Places[0].Cards[0].Sentence = "ねこ が いる。";
                book.Places[0].Cards[0].SentenceMeans = "There is a cat.";
                Learn.Save();
                mainframe.OpenLearn();
                mainframe.LearnTab(0);
                Application.DoEvents();
                // Dragged by the mouse, it keeps under the mouse as the Mainframe does (it bogged behind it).
                string paced = mainframe.LearnPace();
                if (paced != null) wrong.Add("a drag: " + paced);
                // The cards: three hiragana with their romaji, then matched without, then how many were missed.
                string state = mainframe.LearnState ?? "";
                LearnDrill drill = mainframe.LearnDrillNow;
                if (!state.StartsWith("Cards | Japanese level 1, XP 0 | Home 0/4 | drill hiragana learn ", StringComparison.Ordinal) || drill == null || drill.Round.Count != 3 || !state.Contains("seen 0/46")) wrong.Add("Cards: " + state);
                mainframe.LearnPicture(System.IO.Path.Combine(output, "learn-cards.png"));
                mainframe.LearnDrillKey("next");
                if (drill == null || drill.Phase != "match" || drill.Choices.Count != 3) wrong.Add("Next didn't bring the match: " + (mainframe.LearnState ?? ""));
                mainframe.LearnPicture(System.IO.Path.Combine(output, "learn-match.png"));
                mainframe.LearnMatchAll(false);
                if (drill == null || drill.Phase != "result" || drill.Missed != 3 || drill.Seen != 3 || drill.Known != 0) wrong.Add("a round all wrong: " + (drill == null ? "none" : drill.Phase + ", missed " + drill.Missed + ", seen " + drill.Seen + ", known " + drill.Known));
                mainframe.LearnPicture(System.IO.Path.Combine(output, "learn-result.png"));
                mainframe.LearnDrillKey("next");
                mainframe.LearnDrillKey("next");
                mainframe.LearnMatchAll(true);
                if (drill == null || drill.Missed != 0 || Learn.Book.Xp != 3 * LearnDrill.RightXp) wrong.Add("a round all right: missed " + (drill == null ? -1 : drill.Missed) + ", XP " + Learn.Book.Xp);
                // Every hiragana through a round, Test asks all 46, all right passes it and the stage goes on to katakana.
                foreach (LearnLetter letter in Learn.Book.Letters) if (letter.Set == LearnDrill.Hiragana) letter.Seen = true;
                mainframe.LearnDrillKey("next");
                mainframe.LearnDrillKey("next");
                mainframe.LearnMatchAll(true);
                mainframe.LearnDrillKey("test");
                int rounds = 0;
                while (drill != null && drill.Testing && rounds++ < 20) { mainframe.LearnMatchAll(true); mainframe.LearnDrillKey("next"); }
                if (drill == null || drill.Testing || rounds != 16 || Learn.Book.Stage != LearnDrill.Katakana || !Learn.Book.Passed.Contains(LearnDrill.Hiragana) || drill.Set != LearnDrill.Katakana)
                    wrong.Add("the hiragana test: " + rounds + " rounds, stage " + Learn.Book.Stage + ", passed " + string.Join(",", Learn.Book.Passed.ToArray()) + ", drill " + (drill == null ? "none" : drill.Set));
                // Words once katakana's test is passed: the word with its English, matched to its romaji.
                Learn.Book.Passed.Add(LearnDrill.Katakana);
                mainframe.LearnDrillKey("stage");
                drill = mainframe.LearnDrillNow;
                state = mainframe.LearnState ?? "";
                if (drill == null || drill.Set != LearnDrill.Words || drill.Round.Count != 3 || !drill.Round.Exists(one => one.Answer == "neko" || one.Answer == "inu" || one.Answer == "sakana" || one.Answer == "tori") || !drill.Round.TrueForAll(one => !string.IsNullOrEmpty(one.English)))
                    wrong.Add("words: " + state);
                mainframe.LearnDrillKey("next");
                mainframe.LearnPicture(System.IO.Path.Combine(output, "learn-words.png"));
                mainframe.LearnDrillKey("stage");
                mainframe.LearnTab(1);
                Application.DoEvents();
                state = mainframe.LearnState ?? "";
                if (!state.StartsWith("Places | ", StringComparison.Ordinal) || state.IndexOf("answers  |", StringComparison.Ordinal) < 0) wrong.Add("Places: " + state);
                mainframe.LearnPicture(System.IO.Path.Combine(output, "learn-places.png"));
                // The Adventure, from a stand-in brain: its story with a learnt word in the language, its three choices.
                Func<string, string, string> askWas = Learn.Ask;
                try
                {
                    Learn.Book.Places[0].Cards[0].Learnt = true;
                    Learn.Story = null;
                    Learn.Ask = delegate { return "{\"lines\":[\"You walk into the kitchen at home.\",\"A cat sleeps by the window.\",\"A dog looks up at you.\",\"Something smells of fish.\"],\"options\":[\"Say hello to the cat\",\"Feed the dog\",\"Look for the fish\"]}"; };
                    mainframe.LearnTab(2);
                    for (int i = 0; i < 80 && Learn.Story == null; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                    for (int i = 0; i < 10; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                    state = mainframe.LearnState ?? "";
                    if (!state.StartsWith("Adventure | ", StringComparison.Ordinal) || state.IndexOf("answers Say hello to the ねこ/Feed the dog/Look for the fish", StringComparison.Ordinal) < 0) wrong.Add("Adventure: " + state);
                    mainframe.LearnPicture(System.IO.Path.Combine(output, "learn-adventure.png"));
                }
                finally { Learn.Ask = askWas; Learn.Story = null; }
                mainframe.LearnTab(3);
                Application.DoEvents();
                state = mainframe.LearnState ?? "";
                bool wasOn = Learn.Book.CheckByBrain;
                mainframe.LearnSwitch();
                Application.DoEvents();
                if (!state.StartsWith("Setup | ", StringComparison.Ordinal) || Learn.Book.CheckByBrain == wasOn) wrong.Add("Setup: " + state + ", the second brain's key didn't switch it");
                mainframe.LearnPicture(System.IO.Path.Combine(output, "learn-setup.png"));
                mainframe.LearnSwitch();
                string crowded = mainframe.LearnCrowded;
                if (!string.IsNullOrEmpty(crowded)) wrong.Add("crowded: " + crowded);
                mainframe.CloseLearn();
            }
            finally { Learn.Kept = keptWas; Learn.Forget(); }
            if (wrong.Count > 0) throw new Exception("The learner's window went wrong: " + string.Join("; ", wrong.ToArray()));
            checks.Add("PASS the learner's window on the Budget window's parts: Cards shows three hiragana with their romaji, Next matches them without it, all wrong misses 3 and all right gives 6 XP; with every hiragana seen, Test asks all 46 in 16 rounds and all right passes it on to katakana; with katakana passed, words show with their English, matched to their romaji (learn-cards, learn-match, learn-result, learn-words.png); Places lists the places with no answers; the Adventure's story with a learnt word in the language and three choices; Setup's key switches the second brain; nothing crowded; dragged, it keeps under the mouse a frame at a time as the Mainframe does; learn-cards.png, learn-places.png, learn-adventure.png and learn-setup.png");
        }
    }
#endif
}
