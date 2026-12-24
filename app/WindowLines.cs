using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace DesktopNeon
{
#if CHECKS
    internal sealed partial class Mainframe
    {
        // Her windows pictured as they open, each with every part on it written out (kind, words, place, size, how deep it
        // sits), so their edges can be drawn on a grid and lined up. How many were pictured.
        internal int WindowLines(string folder, List<string> said)
        {
            Directory.CreateDirectory(folder);
            List<KeyValuePair<string, Func<Form>>> windows = new List<KeyValuePair<string, Func<Form>>>
            {
                new KeyValuePair<string, Func<Form>>("security", delegate { return new SecuritySheet(this, zoom); }),
                new KeyValuePair<string, Func<Form>>("remote-qr", delegate { return Remote(0); }),
                new KeyValuePair<string, Func<Form>>("remote-ask", delegate { return Remote(1); }),
                new KeyValuePair<string, Func<Form>>("remote-phones", delegate { return Remote(2); }),
                new KeyValuePair<string, Func<Form>>("streaming", delegate { return new StreamingSheet(this, zoom, neonApp.StreamMenu, null); }),
                new KeyValuePair<string, Func<Form>>("workspace", delegate { return new WorkSheet(this, zoom); }),
                new KeyValuePair<string, Func<Form>>("resources", delegate { return new ResourcesSheet(this, zoom, false); }),
                new KeyValuePair<string, Func<Form>>("voice-layers", delegate { return new LayersSheet(this, zoom); }),
                new KeyValuePair<string, Func<Form>>("mic-mix", delegate { return new MixSheet(this, zoom); }),
                new KeyValuePair<string, Func<Form>>("mods", delegate { return new ModsSheet(this, zoom); }),
                new KeyValuePair<string, Func<Form>>("mod-maker", delegate { return new ModHelperSheet(this, zoom); }),
                new KeyValuePair<string, Func<Form>>("conflicts", delegate { return new ConflictsSheet(this, zoom); }),
                new KeyValuePair<string, Func<Form>>("budget", delegate { return new BudgetSheet(this, zoom); }),
                new KeyValuePair<string, Func<Form>>("languages", delegate { return new LearnSheet(this, zoom); }),
                new KeyValuePair<string, Func<Form>>("mail", delegate { return new MailSheet(this, zoom); }),
                new KeyValuePair<string, Func<Form>>("brain-provider", delegate { return new ProviderSheet(this, zoom); }),
                new KeyValuePair<string, Func<Form>>("voice-server", delegate { return new ServerSheet(this, zoom); }),
                new KeyValuePair<string, Func<Form>>("extras", delegate { return new ExtrasSheet(this, zoom); }),
                new KeyValuePair<string, Func<Form>>("growth", delegate { return new GrowthSheet(this, zoom); }),
            };
            int pictured = 0;
            foreach (KeyValuePair<string, Func<Form>> one in windows)
            {
                Form window = one.Value();
                try
                {
                    window.StartPosition = FormStartPosition.Manual;
                    window.Location = new Point(-30000, 0);
                    window.Show(this);
                    Idle(700);
                    using (Bitmap picture = new Bitmap(window.Width, window.Height))
                    {
                        window.DrawToBitmap(picture, new Rectangle(Point.Empty, window.Size));
                        picture.Save(Path.Combine(folder, one.Key + ".png"));
                    }
                    List<string> parts = new List<string> { "zoom|" + zoom.ToString(System.Globalization.CultureInfo.InvariantCulture) + "|" + window.Width + "|" + window.Height };
                    Action<Control, int> walk = null;
                    walk = delegate(Control parent, int depth)
                    {
                        foreach (Control part in parent.Controls)
                        {
                            if (!Meant(part)) continue;
                            Rectangle at = window.RectangleToClient(part.RectangleToScreen(new Rectangle(Point.Empty, part.Size)));
                            string words = (part.Text ?? "").Replace("|", "/").Replace("\r", " ").Replace("\n", " ");
                            parts.Add(part.GetType().Name + "|" + words + "|" + at.X + "|" + at.Y + "|" + at.Width + "|" + at.Height + "|" + depth);
                            Head head = part as Head;
                            if (head != null && head.Span > 0)
                            {
                                RectangleF band = head.Band(ScaleOf(window));
                                parts.Add("Band|" + words + "|" + (int)band.Left + "|" + (int)band.Top + "|" + (int)band.Width + "|" + (int)band.Height + "|" + depth);
                            }
                            walk(part, depth + 1);
                        }
                    };
                    walk(window, 0);
                    File.WriteAllLines(Path.Combine(folder, one.Key + ".txt"), parts.ToArray());
                    said.Add(one.Key + " " + (parts.Count - 1));
                    pictured++;
                }
                finally { window.Close(); window.Dispose(); }
            }
            return pictured;
        }

        // Remote filled as she shows it: a QR to pair, a phone asking, and two phones paired.
        private Form Remote(int state)
        {
            RemoteView view = new RemoteView { On = true, Ready = true, Status = "online" };
            view.Phones.Add(new RemoteDevice { Id = RemoteCrypto.B64u(new byte[16]), Name = "Pixel 9 Pro XL", Added = new DateTime(2026, 11, 8, 9, 30, 0, DateTimeKind.Utc) });
            view.Phones.Add(new RemoteDevice { Id = RemoteCrypto.B64u(RemoteCrypto.Random(16)), Name = "iPad", Added = new DateTime(2026, 11, 7, 9, 30, 0, DateTimeKind.Utc) });
            view.Online.Add(view.Phones[0].Id);
            if (state == 0) { view.Qr = RemoteCrypto.QrUrl(RemoteCrypto.B64u(new byte[16]), RemoteCrypto.B64u(new byte[16]), RemoteCrypto.B64u(new byte[32])); view.QrSeconds = 600; }
            if (state == 1) view.Ask = new RemoteAsk { Pending = "p", Name = "Samsung Galaxy S26 Ultra", Code = "318 338", App = "remote-web/0.1.0" };
            RemoteSheet sheet = new RemoteSheet(this, zoom, false);
            sheet.Fill(view);
            return sheet;
        }
    }
#endif
}
