using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace CapriDesktop
{
    // A reflex asking her brain about its game: the job window's picture and a short question, the reply back on a later
    // tick as plain text. Never on the reflex's own clock; the graph goes on ticking while it waits.
    internal static class SkillsAsk
    {
        internal const int HourMost = 10, QuestionMost = 300, ChoicesMost = 10, ReplyTokens = 200, ReplyMost = 500, Longest = 768, Quality = 70;
        internal const double Spacing = 3, Hour = 3600;
        internal const string Told = "The picture and the question come from a game. Reply with a short answer for a reflex: one plain sentence at most, or exactly one of the choices when choices are listed.";
        internal const string AskNodes = "Capri.SkillsNodes.brain-";

        // Her brain's own seeing call, set by her: a picture, what it's told and what to ask, and its reply. It never
        // starts a brain or falls back to another.
        internal static Func<byte[], string, string, string> See;
        // The job window's client area as a JPEG, or null; checks stand in for it.
        internal static Func<IntPtr, byte[]> Picture = Shot;

        internal static void Hook(SkillsRules rules)
        {
            string[][] outs = { new[] { "answer", "text" }, new[] { "pick", "text" }, new[] { "done", "true/false" } };
            string[][] needs = { new[] { "question", "text" }, new[] { "choices", "text" }, new[] { "request", "text" } };
            rules.Hook(new SkillsHook { Name = "brain.ask", Ins = new[] { new[] { "about", "text" } }, Outs = outs, Needs = needs, Act = Act });
        }

        private static object Act(SkillsContext context, Dictionary<string, object> values)
        {
            SkillsJob job = SkillsJobs.JobOf(context.Brain);
            string question = SkillsData.Text(context.Set("question")).Trim(), request = SkillsData.Text(context.Set("request")).Trim();
            List<string> choices = Choices(SkillsData.Text(context.Set("choices")));
            string why = job == null ? "refused: no job runs it"
                : question.Length == 0 ? "refused: no question"
                : question.Length > QuestionMost ? "refused: the question is over " + QuestionMost + " characters"
                : choices == null ? "refused: over " + ChoicesMost + " choices"
                : See == null ? "refused: no eyes"
                : SkillsGuard.Front() != job.Window ? "busy: its window isn't in front"
                : job.Asks.Take();
            if (why != null) return Refused(context, job, question, why);
            byte[] jpeg;
            try { jpeg = Picture(job.Window); }
            catch (Exception caught) { jpeg = null; CapriDesktop.Brain.Caught(caught); }
            if (jpeg == null) { job.Asks.Done(); return Refused(context, job, question, "failed: no picture of its window"); }
            string about = SkillsData.Text(context.In("about")).Trim();
            string user = "Game: " + job.App + "\nQuestion: " + question + (about.Length > 0 ? "\nAbout: " + Cut(about, QuestionMost) : "")
                + (choices.Count > 0 ? "\nChoices: " + string.Join(", ", choices.ToArray()) : "")
                + (request.Length > 0 ? "\nReply with a node request's JSON: need, ins, outs, game and seen." : "");
            string reply = null, failed = null;
            int finished = 0;
            Stopwatch took = Stopwatch.StartNew();
            ThreadPool.QueueUserWorkItem(delegate
            {
                try { reply = See(jpeg, Told, user); }
                catch (Exception caught) { failed = caught.Message; }
                finally { job.Asks.Done(); Thread.VolatileWrite(ref finished, 1); }
            });
            return new SkillsStep
            {
                Wait = () =>
                {
                    if (Thread.VolatileRead(ref finished) == 0) return SkillsStep.Holding;
                    string answer = failed == null ? Plain(reply) : "";
                    string pick = failed == null ? Picked(answer, choices) : "";
                    // A request is only written for later, through the reflex tool's own checks; nothing in a reply is run.
                    if (failed == null && request.Length > 0) answer = SkillsTool.Do(job.App, new ToolArguments { Action = "request", Name = request, Text = answer });
                    job.Hands.Noted("brain.ask " + Cut(question, 60) + ": " + (failed == null ? answer.Length + " characters" : "failed, " + Cut(failed, 80)) + " in " + took.ElapsedMilliseconds + " ms");
                    context.Out("answer", answer);
                    context.Out("pick", pick);
                    context.Out("done", failed == null);
                    if (failed != null) context.Brain.Refused("brain.ask", "failed: " + failed);
                    return "";
                }
            };
        }

        private static object Refused(SkillsContext context, SkillsJob job, string question, string why)
        {
            if (job != null) job.Hands.Noted("brain.ask " + Cut(question, 60) + ": " + why);
            context.Brain.Refused("brain.ask", why);
            return false;
        }

        // The choices a comma list gives, each cut to 40 characters; null over ChoicesMost.
        internal static List<string> Choices(string list)
        {
            List<string> all = new List<string>();
            foreach (string one in (list ?? "").Split(','))
            {
                string choice = Cut(one.Trim(), 40);
                if (choice.Length > 0 && !all.Contains(choice)) all.Add(choice);
            }
            return all.Count > ChoicesMost ? null : all;
        }

        // A reply as plain text: one line, no control characters, ReplyMost at most.
        internal static string Plain(string reply)
        {
            string text = Regex.Replace(reply ?? "", @"[\x00-\x1F\x7F]+", " ");
            return Cut(Regex.Replace(text, @"\s+", " ").Trim(), ReplyMost);
        }

        // The choice the whole reply names, ignoring case and end punctuation; otherwise none.
        internal static string Picked(string answer, List<string> choices)
        {
            string said = (answer ?? "").Trim().TrimEnd('.', '!', '?').Trim();
            foreach (string choice in choices) if (string.Equals(said, choice, StringComparison.OrdinalIgnoreCase)) return choice;
            return "";
        }

        private static string Cut(string text, int most) { return text.Length <= most ? text : text.Substring(0, most); }

        // Its client area off the screen, Longest on its long side, as a JPEG kept only in memory.
        internal static byte[] Shot(IntPtr window)
        {
            Rectangle area = Computer.ClientArea(window);
            if (area.Width <= 0 || area.Height <= 0) return null;
            using (Bitmap whole = new Bitmap(area.Width, area.Height, PixelFormat.Format24bppRgb))
            {
                using (Graphics g = Graphics.FromImage(whole)) Native.CopyScreen(g, area);
                return Jpeg(whole);
            }
        }

        internal static byte[] Jpeg(Bitmap picture)
        {
            double scale = Math.Min(1.0, (double)Longest / Math.Max(picture.Width, picture.Height));
            int width = Math.Max(1, (int)Math.Round(picture.Width * scale)), height = Math.Max(1, (int)Math.Round(picture.Height * scale));
            using (Bitmap small = new Bitmap(width, height, PixelFormat.Format24bppRgb))
            {
                using (Graphics g = Graphics.FromImage(small))
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.DrawImage(picture, 0, 0, width, height);
                }
                ImageCodecInfo codec = Array.Find(ImageCodecInfo.GetImageEncoders(), found => found.FormatID == ImageFormat.Jpeg.Guid);
                using (EncoderParameters options = new EncoderParameters(1))
                using (MemoryStream output = new MemoryStream())
                {
                    options.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, (long)Quality);
                    small.Save(output, codec, options);
                    return output.ToArray();
                }
            }
        }
    }

    // One job's asks: HourMost in any rolling hour, one at a time, Spacing seconds apart.
    internal sealed class SkillsAsks
    {
        private readonly object gate = new object();
        private readonly Queue<double> times = new Queue<double>();
        private bool flying;
        private double last = double.NegativeInfinity;
        internal Func<double> Now;

        internal SkillsAsks(Func<double> now) { Now = now; }

        internal int InHour { get { lock (gate) { Drop(Now()); return times.Count; } } }

        // Null when an ask may go now (and it is counted), else why not.
        internal string Take()
        {
            lock (gate)
            {
                double now = Now();
                Drop(now);
                if (flying) return "busy: an ask is in flight";
                if (now - last < SkillsAsk.Spacing) return "busy: " + SkillsAsk.Spacing + " s between asks";
                if (times.Count >= SkillsAsk.HourMost) return "limit: " + SkillsAsk.HourMost + " asks this hour";
                times.Enqueue(now);
                last = now;
                flying = true;
                return null;
            }
        }

        internal void Done() { lock (gate) flying = false; }

        private void Drop(double now) { while (times.Count > 0 && now - times.Peek() >= SkillsAsk.Hour) times.Dequeue(); }
    }
}
