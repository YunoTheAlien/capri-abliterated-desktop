using System;
using System.Drawing;
using System.IO;

namespace DesktopNeon
{
    internal sealed partial class Companion
    {
        // House uses this published interface for groceries and artwork. Older builds
        // can still call its town methods without creating a window or touching a save.
        private sealed partial class ModHost : INeonDive
        {
            byte[] INeonDive.ReadArt(string name)
            {
                if (over || (id != "neoni" && id != "neoni-house") || string.IsNullOrEmpty(name) || ModWeb.PagePath(name) != name || name.Contains("/")) return null;
                return ModWeb.Read(Path.Combine(Folder, "art"), name);
            }

            string[] INeonDive.FoodLists()
            {
                return over || (id != "neoni" && id != "neoni-house") ? new string[0] : ModWeb.FoodLists(Path.Combine(Folder, "art"));
            }

            void INeonDive.Household(Func<string, int, string> read, Func<string, Bitmap> icon) { }
            void INeonDive.Prepare(Func<Bitmap> sheet) { }
            void INeonDive.OpenDive() { }
            void INeonDive.HeadFor(string place) { }
            bool INeonDive.Visiting { get { return false; } }
            bool INeonDive.HasTown { get { return false; } }
            void INeonDive.DrawTown(Graphics g, Size size, float zoom, ref PointF offset, bool follow) { }
        }
    }
}
