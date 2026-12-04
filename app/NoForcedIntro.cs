#if CHECKS
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;

namespace CapriDesktop
{
    // No forced door intros until the new intro is done: after a fresh start, an update or the next start no door is on
    // unless picked, and an intro mod on plays only when its Toggles > Intros switch is.
    internal sealed partial class Companion
    {
        private sealed class NamedIntro : ICapriMod, ICapriIntroNames
        {
            public void Start(ICapriHost capri) { }
            public bool Heard(string words) { return false; }
            public void Stop() { }
            public string[] Intros { get { return new[] { "Door2" }; } }
        }

        internal void SmokeNoForcedIntro(List<string> checks, string output)
        {
            List<string> wrong = new List<string>();
            string keptWas = ModDirectory.KeptFolder;
            Func<string, bool> heardWas = Hands.AlsoHeard;
            Func<string> calledWas = Hands.AlsoCalled;
            string introsWas = preferences.Intros;
            bool allWas = preferences.IntrosAllOff;
            string root = Path.Combine(output, "no-forced-intro");
            Func<string, string, string> doors = delegate(string data, string intros)
            {
                Mods.Stock(data);
                Mods.DoorsOffOnce(data, intros);
                Mods list = new Mods(data);
                Mod door = list.All.Find(one => one.File.Id == Mods.DoorId);
                if (door == null) return Mods.DoorId + " was not laid";
                if (list.All.Exists(one => one.File.Id == Mods.RetiredDoorId)) return Mods.RetiredDoorId + " is still installed";
                return door.On ? Mods.DoorId : "";
            };
            // An install from before the doors were one mod, its own Door 2 installed and on or off.
            Action<string, bool> oldDoor2 = delegate(string data, bool on)
            {
                Mods.Stock(data);
                string mods = Path.Combine(data, "mods"), home = Path.Combine(mods, "intros");
                Directory.CreateDirectory(Path.Combine(home, Mods.RetiredDoorId + "-data"));
                File.WriteAllText(Path.Combine(home, Mods.RetiredDoorId + "-data", "shown"), "x");
                File.WriteAllText(Path.Combine(home, Mods.RetiredDoorId + Mods.CodeExtension), "// capri-mod: 1\n// id: door2-intro\n// name: Door 2 Intro\n// version: 1.29.0\n// author: Yuno\n// description: Door 2.\n");
                List<string> off = new List<string>(File.ReadAllLines(Path.Combine(mods, "off.txt")));
                off.Remove(Mods.RetiredDoorId);
                if (!off.Contains(Mods.DoorId)) off.Add(Mods.DoorId);
                if (!on) off.Add(Mods.RetiredDoorId);
                File.WriteAllLines(Path.Combine(mods, "off.txt"), off.ToArray());
            };
            try
            {
                // A fresh start: the door off, and again on the next start.
                string fresh = Path.Combine(root, "fresh");
                Directory.CreateDirectory(fresh);
                string first = doors(fresh, null), next = doors(fresh, null);
                if (first != "" || next != "") wrong.Add("fresh start: door on " + first + ", next start " + next);
                // An update over a build that laid the door in on: it goes off once, and stays as they set it after.
                string update = Path.Combine(root, "update");
                Directory.CreateDirectory(update);
                Mods.Stock(update);
                string offFile = Path.Combine(update, "mods", "off.txt");
                File.WriteAllLines(offFile, new List<string>(File.ReadAllLines(offFile)).FindAll(id => id != Mods.DoorId).ToArray());
                string updated = doors(update, null);
                if (updated != "") wrong.Add("update: door left on " + updated);
                File.WriteAllLines(offFile, new List<string>(File.ReadAllLines(offFile)).FindAll(id => id != Mods.DoorId).ToArray());
                string theirs = doors(update, null);
                if (theirs != Mods.DoorId) wrong.Add("after the update, the door switched on by hand didn't stay on: " + theirs);
                // An update where Door 2's intro was picked: the door stays on.
                string picked = Path.Combine(root, "picked");
                Directory.CreateDirectory(picked);
                Mods.Stock(picked);
                string pickedOff = Path.Combine(picked, "mods", "off.txt");
                File.WriteAllLines(pickedOff, new List<string>(File.ReadAllLines(pickedOff)).FindAll(id => id != Mods.DoorId).ToArray());
                string kept = doors(picked, "shatter,door2");
                if (kept != Mods.DoorId) wrong.Add("update with Door 2 picked: door " + (kept == "" ? "off" : kept));
                // Their own Door 2 from before: it goes, and Door Intro takes its switch, on if it was on.
                foreach (bool wasOn in new[] { true, false })
                {
                    string old = Path.Combine(root, wasOn ? "door2-on" : "door2-off");
                    Directory.CreateDirectory(old);
                    oldDoor2(old, wasOn);
                    string after = doors(old, wasOn ? "door2" : "");
                    if (after != (wasOn ? Mods.DoorId : "")) wrong.Add("their Door 2 " + (wasOn ? "on" : "off") + " before the doors were one: " + (after == "" ? "Door Intro off" : after));
                    if (Directory.Exists(Path.Combine(old, "mods", "intros", Mods.RetiredDoorId + "-data"))) wrong.Add("their Door 2's folder stayed");
                }
                // An intro mod on is only a choice for a start: none of its intros picked, it has no share.
                NamedIntro named = new NamedIntro();
                preferences.IntrosAllOff = false;
                preferences.Intros = "";
                int none = Mods.IntroShares(named);
                preferences.Intros = "door2";
                int one = Mods.IntroShares(named);
                if (none != 0 || one != 1) wrong.Add("an intro mod's share: " + none + " with nothing picked, " + one + " with Door 2 picked");
                if (ModList.StartIntro != ModList.Intro) wrong.Add("a start's intro isn't the Toggles pick");
            }
            finally
            {
                preferences.Intros = introsWas;
                preferences.IntrosAllOff = allWas;
                ModDirectory.KeptFolder = keptWas;
                Hands.AlsoHeard = heardWas;
                Hands.AlsoCalled = calledWas;
            }
            if (wrong.Count > 0) throw new Exception("No forced door intros until the new intro is done: " + string.Join("; ", wrong.ToArray()));
            checks.Add("PASS no forced door intros until the new intro is done: Door Intro is off after a fresh start or the next, an update over a door laid on turns it off once and leaves it alone once switched on, a picked Door 2 keeps it on, an old Door 2 mod goes with Door Intro taking its switch, and an intro mod with none of its intros picked has no share of a start");
        }
    }
}
#endif
