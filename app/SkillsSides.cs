using System;
using System.Collections.Generic;
using System.Drawing;

namespace CapriDesktop
{
    // A game's sides by kind (ally, neutral or enemy), the keys and buttons that hit in it, and where it aims as a share
    // of its client area. From that game's settings; a kind not named is neutral, and with no ally kind no hit is refused.
    internal sealed class SkillsSides
    {
        internal const string Ally = "ally", Neutral = "neutral", Enemy = "enemy";
        // A hit needs boxes from a frame offered this recently, in seconds.
        internal const double FreshFor = 0.1;
        private readonly object gate = new object();
        private readonly Dictionary<string, string> kinds = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<short> keys = new HashSet<short>();
        private readonly HashSet<int> buttons = new HashSet<int> { 0x0002 };
        private double aimX = 0.5, aimY = 0.5;

        internal string Of(string kind)
        {
            string side;
            lock (gate) return kinds.TryGetValue(kind ?? "", out side) ? side : Neutral;
        }

        internal bool AnyAlly { get { lock (gate) return kinds.ContainsValue(Ally); } }

        internal bool Set(string kind, string side)
        {
            kind = (kind ?? "").Trim();
            if (kind.Length == 0 || (side != Ally && side != Neutral && side != Enemy)) return false;
            lock (gate) kinds[kind] = side;
            return true;
        }

        // The hits by name: left, right and middle for buttons, else a key. False when one isn't known; none are then set.
        internal bool Hits(IEnumerable<string> names)
        {
            HashSet<short> keyed = new HashSet<short>();
            HashSet<int> pressed = new HashSet<int>();
            foreach (string one in names)
            {
                string name = (one ?? "").Trim().ToLowerInvariant();
                if (name == "left" || name == "right" || name == "middle") { pressed.Add(SkillsHands.ButtonOf(name)); continue; }
                short code = name.Length == 0 ? (short)0 : Computer.Code(name);
                if (code == 0) return false;
                keyed.Add((short)(code & 0xFF));
            }
            lock (gate)
            {
                keys.Clear(); keys.UnionWith(keyed);
                buttons.Clear(); buttons.UnionWith(pressed);
            }
            return true;
        }

        internal bool HitKey(short code) { lock (gate) return keys.Contains((short)(code & 0xFF)); }
        internal bool HitButton(int down) { lock (gate) return buttons.Contains(down); }

        internal void Aim(double x, double y)
        {
            lock (gate) { aimX = Math.Max(0, Math.Min(1, x)); aimY = Math.Max(0, Math.Min(1, y)); }
        }

        internal Point AimIn(Rectangle area)
        {
            lock (gate) return new Point(area.X + (int)Math.Round(area.Width * aimX), area.Y + (int)Math.Round(area.Height * aimY));
        }
    }
}
