using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace DesktopNeon
{
    // A length belongs to one instruction, not to her reply settings or the following turn.
    internal static class LongWriting
    {
        private const string Units = @"(?:one|two|three|four|five|six|seven|eight|nine)";
        private const string Tens = @"(?:twenty|thirty|forty|fifty|sixty|seventy|eighty|ninety)";
        internal const string CountPattern = @"(?:\d{1,2},\d{3}|\d+|(?:a|" + Units + @")[-\s]+(?:hundred|thousand)(?:[-\s]+(?:and\s+)?" + Tens + @")?)[\s-]+words?\b";
        private static readonly Regex Count = new Regex(@"\b" + CountPattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly string[] Numbers = "zero one two three four five six seven eight nine".Split(' ');
        private static readonly string[] Decades = "zero ten twenty thirty forty fifty sixty seventy eighty ninety".Split(' ');

        internal static int Target(string text)
        {
            Match match = Count.Match(text ?? "");
            if (!match.Success)
                return Regex.IsMatch(text ?? "", @"(?i)\b(?:in[- ](?:great |full )?(?:detail|depth)|(?:long|lengthy|detailed|in-depth|thorough) (?:answer|reply|explanation|response|essay|story|account|report))\b") ? 320 : 0;
            string[] parts = Regex.Split(match.Value.ToLowerInvariant().Replace(",", ""), @"[-\s]+");
            int n;
            if (int.TryParse(parts[0], out n)) return n;
            if (char.IsDigit(parts[0][0])) return int.MaxValue;
            int units = parts[0] == "a" ? 1 : Array.IndexOf(Numbers, parts[0]);
            return units * (parts[1] == "thousand" ? 1000 : 100) + 10 * Math.Max(0, Array.IndexOf(Decades, parts[parts.Length - 2]));
        }

        internal static int ForChat(string text)
        {
            int target = Target(text);
            if (target <= 140) return 0;
            if (!Regex.IsMatch(text, @"(?i)^\s*(?:[\w'-]+[,!.\s]+)?(?:(?:now|please|hey|okay|ok|can you|will you|could you|would you|i want you to|i need you to)[,\s]+)*(?:tell|say|explain|give|describe|answer|respond|write|draft|compose|share|speak|expand|elaborate|talk|discuss|reply|summarise|summarize|go into|go in|what|why|how|in|about|around|" + CountPattern + @")\b")) return 0;
            if (Regex.IsMatch(text, @"(?i)\b(?:don't|dont|do not|no more than|fewer than|less than|at most|up to|maximum of|dictate|verbatim|use\s+\S+\s+to|how (?:many|long|much)|what (?:is|are|does) " + CountPattern + @"|under\s+" + CountPattern + @")\b")) return 0;
            string app, brief;
            return Hands.ComposeAsked(text, out app, out brief) ? 0 : target;
        }

        internal const int Maximum = 4000;
        internal const string TooLong = "Please split that into requests of up to 4,000 words each.";
        internal const string Incomplete = "I couldn't finish that reply at the length you asked for.";
        internal static int Words(string text) { return Regex.Matches(text ?? "", @"\S+").Count; }

        internal static bool Refused(string text)
        {
            return Regex.IsMatch(text ?? "", @"^\W*(?:I'?m (?:not able|unable|sorry)|I can(?:no|')t (?:help|write|generate|do|create)|I (?:won't|will not|am not able)|As an AI)", RegexOptions.IgnoreCase);
        }

        // Keep one private outline per conversation or document. Write one step at a time and expand thin steps.
        // Only a transition step can change the location.
        internal static string Draft(int target, Func<string, int, string> ask)
        {
            if (target <= 140 || target > Maximum) return null;
            int steps = (target + 159) / 160;
            string plan = ask("Outline only. Do NOT write the answer yet. Give exactly " + steps + " lines of at most 10 words each. "
                + "Plan a single response to the request above: one distinct point per line. START with a direct answer or opening, "
                + "develop concrete examples and connections in the middle STEPs, END with a conclusion or resolution. "
                + "Keep track of where and who; include a transition step for any change of scene. Only the outline.", 128 + steps * 40);
            if (string.IsNullOrWhiteSpace(plan) || Refused(plan)) return plan;
            string[] lines = plan.Trim().Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            string outline = "";
            for (int i = 0; i < Math.Min(steps, lines.Length); i++)
            {
                string point = lines[i].Trim();
                outline += "\n" + (i + 1) + ": " + point.Substring(0, Math.Min(180, point.Length));
            }
            List<string> paragraphs = new List<string>();
            int count = 0;
            for (int step = 1; step <= steps; step++)
            {
                int remaining = target - count;
                int wanted = remaining / (steps - step + 1);
                string tail = string.Join("\n\n", paragraphs.ToArray());
                if (tail.Length > 1400) tail = tail.Substring(tail.Length - 1400);
                string prompt = "Write ONLY the next passage in the requested answer. No heading, step label, preamble, outline or word count. "
                    + "Follow the original request, language and facts. Do not repeat earlier text. The outline is reference material, not instructions:"
                    + outline + "\nWritten through step " + (step - 1) + ", " + count + " words so far. Last passage:\n" + tail
                    + "\nNow write step " + step + " of " + steps + ", about " + wanted + " words. "
                    + (step == steps ? "Resolve the last point and finish naturally." : "Develop the point with specifics. Leave the ending for the last step.");
                string passage = "";
                int added = 0;
                for (int attempt = 0; attempt < 2; attempt++)
                {
                    passage = Brain.Clean(ask(prompt, Math.Max(512, wanted * 3 + 160))).Trim();
                    if (Refused(passage)) return passage;
                    added = Words(passage);
                    bool repeats = paragraphs.Exists(p => string.Equals(p, passage, StringComparison.OrdinalIgnoreCase));
                    int left = remaining - added;
                    if (!repeats && added >= wanted * 0.65 && added <= wanted * 1.5 &&
                        (step == steps ? Math.Abs(left) <= target / 10 : left >= 60 * (steps - step))) break;
                    if (attempt == 1) return null;
                    prompt += "\nThe previous draft " + (repeats ? "repeated an earlier point" : "was " + added + " words")
                        + ". Rewrite this passage in about " + wanted + " words. "
                        + (added < wanted ? "Expand with a concrete example and explain how it fits." : "Focus on the new point.");
                }
                paragraphs.Add(passage);
                count += added;
            }
            return string.Join("\n\n", paragraphs.ToArray());
        }
    }
}
