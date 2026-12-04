using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace CapriDesktop
{
    // Videos on YouTube for a mod's words (a lesson's name), read on each Capri as it runs: each one's
    // title and, where YouTube gives them, its captions as plain words. Only the words go out; nothing is signed in.
    internal static class LessonVideos
    {
        private const int Most = 3, CaptionsMost = 1500;

        // A check's stand-in pages; while one is set nothing goes out, and checks with none find nothing.
        internal static Func<string, string> StandIn;

        internal static string[] Find(string words)
        {
            if (string.IsNullOrWhiteSpace(words)) return new string[0];
            Func<string, string> fetch = StandIn ?? Get;
            string page = fetch("https://www.youtube.com/results?hl=en&search_query=" + Uri.EscapeDataString(words));
            List<string> found = new List<string>();
            foreach (string[] video in VideosIn(page))
            {
                string captions = null;
                try
                {
                    string track = TrackIn(fetch("https://www.youtube.com/watch?hl=en&v=" + video[0]));
                    if (track != null) captions = TextIn(fetch(track));
                }
                catch (Exception error) { Brain.Log("videos", -1, "No captions for " + video[1] + ": " + error.Message); }
                found.Add(string.IsNullOrEmpty(captions) ? video[1] : video[1] + ": " + captions);
            }
            return found.ToArray();
        }

        private static string Get(string address)
        {
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;
            HttpWebRequest request = (HttpWebRequest)WebRequest.Create(address);
            request.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/141.0.0.0 Safari/537.36";
            request.Headers["Accept-Language"] = "en";
            request.Timeout = 10000;
            request.ReadWriteTimeout = 10000;
            // Nothing off YouTube is followed.
            request.AllowAutoRedirect = false;
            using (WebResponse response = request.GetResponse())
            using (StreamReader reader = new StreamReader(response.GetResponseStream(), Encoding.UTF8))
            {
                char[] buffer = new char[8192];
                StringBuilder text = new StringBuilder();
                int read;
                while ((read = reader.Read(buffer, 0, buffer.Length)) > 0)
                {
                    text.Append(buffer, 0, read);
                    if (text.Length > 4000000) throw new IOException("YouTube sent too much.");
                }
                return text.ToString();
            }
        }

        // The search page's videos, each its id and title, in its order.
        internal static List<string[]> VideosIn(string page)
        {
            List<string[]> found = new List<string[]>();
            const string mark = "\"videoRenderer\":{\"videoId\":\"";
            int at = (page ?? "").IndexOf(mark, StringComparison.Ordinal);
            while (at >= 0 && found.Count < Most)
            {
                int next = page.IndexOf(mark, at + mark.Length, StringComparison.Ordinal);
                string one = page.Substring(at, (next < 0 ? page.Length : next) - at);
                Match id = Regex.Match(one, "^\"videoRenderer\":\\{\"videoId\":\"([\\w-]{11})\"");
                Match title = Regex.Match(one, "\"title\":\\{\"runs\":\\[\\{\"text\":\"((?:[^\"\\\\]|\\\\.)*)\"");
                if (id.Success && title.Success && !found.Exists(had => had[0] == id.Groups[1].Value))
                    found.Add(new[] { id.Groups[1].Value, Unjson(title.Groups[1].Value) });
                at = next;
            }
            return found;
        }

        // A watch page's caption file, English first, only ever on YouTube itself; null when it lists none.
        internal static string TrackIn(string watch)
        {
            int at = (watch ?? "").IndexOf("\"captionTracks\":[", StringComparison.Ordinal);
            if (at < 0) return null;
            string tracks = watch.Substring(at, Math.Min(20000, watch.Length - at));
            string first = null;
            foreach (Match one in Regex.Matches(tracks, "\"baseUrl\":\"((?:[^\"\\\\]|\\\\.)*)\".{0,600}?\"languageCode\":\"([\\w-]+)\"", RegexOptions.Singleline))
            {
                string address = Unjson(one.Groups[1].Value);
                if (!address.StartsWith("https://www.youtube.com/", StringComparison.Ordinal)) continue;
                if (one.Groups[2].Value.StartsWith("en", StringComparison.Ordinal)) return address;
                if (first == null) first = address;
            }
            return first;
        }

        // A caption file's words, as plain text and cut short; null when it has none (YouTube refused it).
        internal static string TextIn(string captions)
        {
            StringBuilder said = new StringBuilder();
            foreach (Match one in Regex.Matches(captions ?? "", "<(text|p)\\b[^>]*>(.*?)</\\1>", RegexOptions.Singleline))
            {
                string words = WebUtility.HtmlDecode(WebUtility.HtmlDecode(Regex.Replace(one.Groups[2].Value, "<[^>]*>", " ")));
                said.Append(Regex.Replace(words, "<[^>]*>", " ")).Append(' ');
                if (said.Length > CaptionsMost) break;
            }
            string text = Regex.Replace(said.ToString(), "\\s+", " ").Trim();
            if (text.Length > CaptionsMost) text = text.Substring(0, text.LastIndexOf(' ', CaptionsMost) > 0 ? text.LastIndexOf(' ', CaptionsMost) : CaptionsMost);
            return text.Length == 0 ? null : text;
        }

        private static string Unjson(string text)
        {
            return Regex.Replace(text, "\\\\(u[0-9a-fA-F]{4}|.)", delegate(Match one)
            {
                string code = one.Groups[1].Value;
                if (code.Length == 5) return ((char)Convert.ToInt32(code.Substring(1), 16)).ToString();
                return code == "n" ? " " : code == "t" ? " " : code;
            });
        }

        // With stand-in pages, nothing sent: titles in order, a caption file read as words, one refused leaving its title,
        // a file off YouTube never fetched.
#if CHECKS
        internal static void Check(List<string> checks)
        {
            Func<string, string> was = StandIn;
            List<string> asked = new List<string>();
            try
            {
                StandIn = delegate(string address)
                {
                    asked.Add(address);
                    if (address.Contains("/results?")) return "var ytInitialData = {\"contents\":[{\"videoRenderer\":{\"videoId\":\"aaaaaaaaaa1\",\"thumbnail\":{\"thumbnails\":[{\"url\":\"x\"}]},\"title\":{\"runs\":[{\"text\":\"Lesson 1, Exercise 1: Superimposed Lines \\u0026 more\"}]}}},"
                        + "{\"videoRenderer\":{\"videoId\":\"bbbbbbbbbb2\",\"title\":{\"runs\":[{\"text\":\"Lesson 1: Ghosted Lines\"}]}}},{\"videoRenderer\":{\"videoId\":\"cccccccccc3\",\"title\":{\"runs\":[{\"text\":\"Off site\"}]}}}]};";
                    // Caption files first: their addresses carry the video id too.
                    if (address.Contains("timedtext?v=aaaaaaaaaa1")) return "<transcript><text start=\"0\" dur=\"2\">Draw from your shoulder,</text><text start=\"2\" dur=\"2\">it&amp;#39;s smoother.</text></transcript>";
                    if (address.Contains("timedtext?v=bbbbbbbbbb2")) return "";
                    if (address.Contains("v=aaaaaaaaaa1")) return "\"captionTracks\":[{\"baseUrl\":\"https://www.youtube.com/api/timedtext?v=aaaaaaaaaa1\\u0026lang=en\",\"name\":{\"simpleText\":\"English\"},\"languageCode\":\"en\"}]";
                    if (address.Contains("v=bbbbbbbbbb2")) return "\"captionTracks\":[{\"baseUrl\":\"https://www.youtube.com/api/timedtext?v=bbbbbbbbbb2\\u0026lang=en\",\"languageCode\":\"en\"}]";
                    if (address.Contains("v=cccccccccc3")) return "\"captionTracks\":[{\"baseUrl\":\"https://elsewhere.example/captions\",\"languageCode\":\"en\"}]";
                    throw new WebException("not a stand-in page: " + address);
                };
                string[] found = Find("Drawabox Lesson 1: lines");
                List<string> wrong = new List<string>();
                if (found.Length != 3) wrong.Add(found.Length + " videos");
                else
                {
                    if (found[0] != "Lesson 1, Exercise 1: Superimposed Lines & more: Draw from your shoulder, it's smoother.") wrong.Add("the first read " + found[0]);
                    if (found[1] != "Lesson 1: Ghosted Lines") wrong.Add("a refused caption file read " + found[1]);
                    if (found[2] != "Off site") wrong.Add("a caption file off YouTube read " + found[2]);
                }
                if (asked.Exists(address => !address.StartsWith("https://www.youtube.com/", StringComparison.Ordinal))) wrong.Add("a page off YouTube was asked for");
                if (!asked[0].Contains("search_query=Drawabox%20Lesson%201%3A%20lines")) wrong.Add("the search went out as " + asked[0]);
                if (wrong.Count > 0) throw new Exception("Her lesson videos went wrong: " + string.Join("; ", wrong.ToArray()));
                checks.Add("PASS a lesson's videos from stand-in pages, nothing sent: their titles in order, a caption file read as plain words, a refused one leaving its title, one off YouTube never fetched");
            }
            finally { StandIn = was; }
        }
#endif
    }
}
