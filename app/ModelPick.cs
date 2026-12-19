using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Drawing;
using System.Windows.Forms;

namespace CapriDesktop
{
    // After an update, once: when the worn personality file names no model, the set-up card opens on MODEL alone. Done
    // wears the pick and puts its personality in unless they keep their own, backing up the worn file first. Closing
    // changes nothing and asks again.
    internal sealed partial class Companion
    {
        // Where the worn personality file is backed up on Done, shown on the card; a new name each time, never one in use.
        internal string ModelPickBackup;
        private bool refreshAfterWear;

        internal bool WantsModelPick()
        {
            return preferences.Welcomed && preferences.FirstRunStep == FirstRun.None && !preferences.ModelPickDone && !WornNamesModel();
        }

        // Whether the worn personality file's name= line names a model: hers, or one she has.
        internal bool WornNamesModel()
        {
            string text = null, name;
            string[] heard;
            try { if (Brain.PersonalityPath != null && File.Exists(Brain.PersonalityPath)) text = File.ReadAllText(Brain.PersonalityPath); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            Brain.Named(text, out name, out heard);
            if (name == null) return false;
            if (string.Equals(name, Brain.DefaultName, StringComparison.OrdinalIgnoreCase)) return true;
            return FirstRunModels().Exists(one => string.Equals(one.Name, name, StringComparison.OrdinalIgnoreCase));
        }

        internal Mainframe.FirstRunCard OpenModelPick()
        {
            Said.Know(FirstRun.Lines);
            if (FirstRunShowing) firstRun.Dispose();
            ModelPickBackup = Brain.PersonalityPath == null ? null : SpareFiles.Name(Brain.PersonalityPath);
            firstRun = mainframe.NewFirstRun(0);
            firstRun.ModelOnly = true;
            firstRun.Chosen = ModelWorn;
            if (!testing)
            {
                Rectangle area = Screen.FromRectangle(Bounds).WorkingArea;
                int bubbleLeft, bubbleRight;
                BubbleSpan(area, out bubbleLeft, out bubbleRight);
                int aside = Mainframe.FirstRunCard.Nudge(Bounds, bubbleLeft, bubbleRight, area, firstRun.Width, firstRun.Unit);
                if (aside != 0) { anchor = new Point(anchor.X + aside, anchor.Y); Location = anchor; }
            }
            firstRun.Begin(FirstRun.Me, preferences.FirstRunPick, false);
            firstRun.Show();
            return firstRun;
        }

        // Done: the worn file backed up, asked no more, the pick worn and, unless they keep their own, its personality in.
        // A model from the Mods directory comes down first, and its personality goes in once it's on.
        internal void ModelPickDone(string id, bool keepOwn)
        {
            string worn = Brain.PersonalityPath;
            BackUpPersonality(worn, ModelPickBackup);
            preferences.ModelPickDone = true;
            SavePreferences();
            if (ModList == null) return;
            FirstModel model = FirstRunModels().Find(one => string.Equals(one.Id, id, StringComparison.OrdinalIgnoreCase));
            if (model != null && model.Listing != null)
            {
                refreshAfterWear = !keepOwn;
                FirstRunModel(model.Id);
                return;
            }
            try { ModList.Wear(id == null || id == Mods.OwnModel ? null : id); }
            catch (ModException error) { Brain.Log("files", -1, "The model picked couldn't be put on: " + error.Message); }
            if (!keepOwn) StockWornPersonality(worn);
            mainframe.Sync();
        }

        // A copy of a personality file beside it, under the name given or the next spare one when that's taken.
        private static void BackUpPersonality(string from, string to)
        {
            try
            {
                if (string.IsNullOrEmpty(from) || !File.Exists(from)) return;
                if (string.IsNullOrEmpty(to) || File.Exists(to)) to = SpareFiles.Name(from);
                File.Copy(from, to, false);
            }
            catch (IOException error) { Brain.Log("files", -1, "The personality file couldn't be backed up: " + error.Message); }
            catch (UnauthorizedAccessException error) { Brain.Log("files", -1, "The personality file couldn't be backed up: " + error.Message); }
        }

        // The worn model's own personality in place: a pack's copy made again from the pack, or her default for her. A file
        // replaced that wasn't the one backed up on the card is backed up too. A pack without one leaves hers be.
        private void StockWornPersonality(string backedUp)
        {
            string pack = SkinFolder, stock = pack == null ? null : Path.Combine(pack, Brain.PersonalityName);
            try
            {
                if (stock != null && File.Exists(stock))
                {
                    string kept = KeptPersonality(pack);
                    if (!Same(kept, backedUp)) BackUpPersonality(kept, null);
                    Directory.CreateDirectory(Path.GetDirectoryName(kept));
                    File.WriteAllText(kept, CapriDesktop.Notes.Marked(CapriDesktop.Notes.ReadAll(stock)), new UTF8Encoding(false));
                }
                else if (pack == null && !string.IsNullOrEmpty(ownPersonality))
                {
                    if (!Same(ownPersonality, backedUp)) BackUpPersonality(ownPersonality, null);
                    if (File.Exists(ownPersonality)) File.Delete(ownPersonality);
                }
            }
            catch (IOException error) { Brain.Log("files", -1, "The model's personality couldn't be put in: " + error.Message); }
            catch (UnauthorizedAccessException error) { Brain.Log("files", -1, "The model's personality couldn't be put in: " + error.Message); }
            WearPersonality();
            Brain.MakePersonality();
            mainframe.ShowPersonality();
        }

#if CHECKS
        // No card when the worn file names a model; with none, MODEL alone with the worn model picked and the backup beside
        // the worn file. Closing changes nothing; keeping their own leaves it and backs it up; Capri puts her default in.
        private void SmokeModelPick(List<string> checks, string output)
        {
            List<string> wrong = new List<string>();
            string path = Brain.PersonalityPath, was = path != null && File.Exists(path) ? File.ReadAllText(path) : null;
            bool welcomed = preferences.Welcomed, done = preferences.ModelPickDone;
            int step = preferences.FirstRunStep;
            List<string> sparesWere = SpareFiles.Of(path);
            const string custom = "# Who she is\r\nTheir own words, with no name line.\r\n";
            Action pump = delegate { for (int i = 0; i < 30; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(10); } };
            Mainframe.FirstRunCard card = null;
            try
            {
                preferences.Welcomed = true;
                preferences.FirstRunStep = FirstRun.None;
                preferences.ModelPickDone = false;
                File.WriteAllText(path, "<!--\nname=Capri\n-->\nHers.\n");
                if (WantsModelPick()) wrong.Add("a file naming Capri still asked for a model");
                File.WriteAllText(path, custom);
                if (!WantsModelPick()) wrong.Add("a file naming no model didn't ask");
                // Closed without Done: nothing changes, and it asks again.
                card = OpenModelPick();
                pump();
                if (card.Count != "" || !string.Equals(card.Chosen, ModelWorn, StringComparison.OrdinalIgnoreCase) || card.BackupShown != ModelPickBackup || card.BackupShown == null || !Same(Path.GetDirectoryName(card.BackupShown), Path.GetDirectoryName(path)))
                    wrong.Add("the card: count '" + card.Count + "', picked " + card.Chosen + " for " + ModelWorn + ", backup beside the worn file " + (card.BackupShown != null && Same(Path.GetDirectoryName(card.BackupShown), Path.GetDirectoryName(path))));
                string crowded = card.Crowded();
                if (crowded != null) wrong.Add("the card is crowded: " + crowded);
                WindowPicture.Save(card, Path.Combine(output, "update-model-pick.png"));
                string originalBackup = ModelPickBackup;
                ModelPickBackup = Path.Combine(Path.GetDirectoryName(path), new string('a', 200), Path.GetFileName(originalBackup));
                card.Redraw();
                pump();
                WindowPicture.Save(card, Path.Combine(output, "update-model-pick-long.png"));
                TextBox backup = null;
                SlimBar backupBar = null;
                foreach (Control control in card.Controls)
                {
                    if (control.AccessibleName == "Personality backup path") backup = control as TextBox;
                    if (control is SlimBar) backupBar = (SlimBar)control;
                }
                // Its own bar beside it, not Windows', pages it to the end.
                bool paged = backupBar != null && !backupBar.AtEnd;
                for (int i = 0; paged && i < 20 && !backupBar.AtEnd; i++) backupBar.Page(true);
                if (backup == null || !backup.ReadOnly || backup.ScrollBars != ScrollBars.None || !paged || !backupBar.AtEnd || backupBar.Left < backup.Right || card.BackupShown != ModelPickBackup)
                    wrong.Add("the long backup path cannot be scrolled on her own bar or copied in full");
                ModelPickBackup = originalBackup;
                card.Redraw();
                pump();
                List<FirstModel> choices = FirstRunModels();
                int original = choices.Count;
                try
                {
                    for (int i = original; i < 23; i++) choices.Add(new FirstModel { Id = "test-" + i, Name = "Model " + i, PictureRequested = true });
                    FirstModelsVersion++;
                    pump();
                    card.KeepOwn = true;
                    card.CheckModelPages();
                    card.PickHerModel("test-22");
                    WindowPicture.Save(card, Path.Combine(output, "update-model-last-page.png"));
                    card.FirstModelPage();
                    if (card.Chosen != "test-22" || !card.KeepOwn || ModelWorn == "test-22" || File.ReadAllText(path) != custom)
                        wrong.Add("browsing did not keep the pending choice and checkbox separate from the worn model");
                }
                finally { choices.RemoveRange(original, choices.Count - original); FirstModelsVersion++; }
                card.Close();
                pump();
                if (preferences.ModelPickDone || File.ReadAllText(path) != custom || SpareFiles.Of(path).Count != sparesWere.Count || !WantsModelPick()) wrong.Add("closing the card changed something, or it won't ask again");
                // Their own kept: the file as it was, its backup made, asked no more.
                card = OpenModelPick();
                pump();
                string kept = card.BackupShown;
                card.KeepOwn = true;
                card.Next();
                pump();
                if (!preferences.ModelPickDone || File.ReadAllText(path) != custom || !File.Exists(kept) || File.ReadAllText(kept) != custom || WantsModelPick())
                    wrong.Add("keeping their own: asked no more " + preferences.ModelPickDone + ", file unchanged " + (File.ReadAllText(path) == custom) + ", backup " + File.Exists(kept));
                // Capri picked: her default in place of theirs, theirs backed up under a new name.
                preferences.ModelPickDone = false;
                card = OpenModelPick();
                pump();
                string replaced = card.BackupShown;
                card.Chosen = Mods.OwnModel;
                card.Next();
                pump();
                string now = File.Exists(Brain.PersonalityPath) ? File.ReadAllText(Brain.PersonalityPath) : "";
                if (!preferences.ModelPickDone || now == custom || now.IndexOf(Brain.NameKey + "=" + Brain.DefaultName, StringComparison.Ordinal) < 0 || replaced == kept || !File.Exists(replaced) || File.ReadAllText(replaced) != custom)
                    wrong.Add("Capri picked: her default in " + (now.IndexOf(Brain.NameKey + "=" + Brain.DefaultName, StringComparison.Ordinal) >= 0) + ", theirs backed up as a new file " + (replaced != kept && File.Exists(replaced)));
            }
            finally
            {
                if (card != null && !card.IsDisposed) card.Close();
                try
                {
                    if (was != null) File.WriteAllText(path, was); else if (File.Exists(path)) File.Delete(path);
                    foreach (string spare in SpareFiles.Of(path)) if (!sparesWere.Contains(spare)) File.Delete(spare);
                }
                catch (IOException) { }
                Brain.PersonalityPath = path;
                preferences.Welcomed = welcomed;
                preferences.ModelPickDone = done;
                preferences.FirstRunStep = step;
            }
            if (wrong.Count > 0) throw new Exception("The one-time model pick went wrong: " + string.Join("; ", wrong.ToArray()));
            checks.Add("PASS the one-time model pick: no card when the worn personality names a model; with no name, MODEL alone with the worn model picked and the backup beside the worn file; closing changes nothing and asks again; keeping their own leaves it and backs it up; Capri picked puts her default in and backs theirs up under a new name; asked no more after Done (update-model-pick.png)");
        }
#endif
    }
}
