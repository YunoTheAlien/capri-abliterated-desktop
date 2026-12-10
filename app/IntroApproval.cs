#if CHECKS
using System;
using System.Collections.Generic;
using System.IO;

namespace CapriDesktop
{
    internal sealed partial class Companion
    {
        // A checked mod with no approval written here, turned on in Mods, keeps its switch when the list is read again (as
        // removing another mod reads it): it was running unapproved and came back changed and off.
        internal void SmokeIntroApproval(List<string> checks, string output)
        {
            string data = Path.Combine(output, "intro-approval");
            Directory.CreateDirectory(data);
            Mods.Stock(data);
            string approvedFile = Path.Combine(data, "mods", "approved.txt");
            Dictionary<string, string> approved = Mods.ApprovedAt(approvedFile);
            approved.Remove(Mods.DoorId);
            Mods.WriteApprovedAt(approvedFile, approved);
            Mods list = new Mods(data);
            if (ModList != null) { list.HostFor = ModList.HostFor; list.HeardSpeech = ModList.HeardSpeech; list.SkinChanged = ModList.SkinChanged; list.PluginsChanged = ModList.PluginsChanged; }
            Mod door = list.All.Find(one => one.File.Id == Mods.DoorId);
            if (door == null) throw new Exception(Mods.DoorId + " was not laid");
            bool asked = false;
            bool set = list.Set(door, true, delegate { asked = true; return true; });
            Mods again = new Mods(data);
            Mod after = again.All.Find(one => one.File.Id == Mods.DoorId);
            bool kept = after != null && after.On && !after.Changed && Mods.ApprovedAt(approvedFile).ContainsKey(Mods.DoorId);
            foreach (string id in list.RunningIds()) list.Set(list.All.Find(one => one.File.Id == id), false, null);
            if (!set || !kept) throw new Exception("A checked mod turned on didn't keep its switch when the list was read again: set " + set + ", asked " + asked + ", on " + (after != null && after.On) + ", changed " + (after != null && after.Changed));
            checks.Add("PASS a checked mod with no approval here, turned on in Mods, has its approval written, so reading the list again (as removing another mod does) keeps it on and not changed");
        }
    }
}
#endif
