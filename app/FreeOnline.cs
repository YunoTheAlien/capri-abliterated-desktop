using System;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace DesktopNeon
{
    // Online fallback's brain: free services that take her whole ask, tools and pictures included, the way a keyed
    // brain does. Asked in turn; one that refuses, is spent or is down rests, and the next is asked.
    internal static class FreeOnline
    {
        internal const string Key = "free-online", Kind = "free", Name = "Free online";

        internal sealed class Service
        {
            internal string Name, Address, Token, Model;
            internal bool Sees, Gated;
            internal DateTime RestUntil;
            internal int Fails;
        }

        // Kilo's free vision model chats and calls tools; LLM7's gemma4 lists tools and pictures; Pollinations calls
        // tools but takes no pictures. Kilo never gets her other side's asks (decision 215).
        internal static readonly Service[] Services =
        {
            new Service { Name = "Kilo Gateway", Address = "https://ai-gateway.kilo.ai/api/v1", Model = "nvidia/nemotron-3.5-super-vl:free", Sees = true },
            new Service { Name = "LLM7", Address = "https://api.llm7.io/v1", Token = "unused", Model = "gemma4:31b", Sees = true, Gated = true },
            new Service { Name = "Pollinations.AI", Address = "https://text.pollinations.ai/openai", Model = "openai-fast", Gated = true }
        };

        internal static Func<DateTime> Now = delegate { return DateTime.UtcNow; };

        // The service one ask on this thread is using; none set means the first that is ready.
        [ThreadStatic] private static Service using_;

        internal static Cloud Cloud() { return new Cloud(Key, Services[0].Model); }

        internal static bool Allowed(Service one) { return one.Gated || !Brain.SenpaiLive; }

        internal static bool Ready(Service one) { return Allowed(one) && Now() >= one.RestUntil; }

        // During an ask the particular service must see, not just another one in the pool.
        internal static bool CanSee { get { return using_ != null ? using_.Sees && Ready(using_) : Array.Exists(Services, one => one.Sees && Ready(one)); } }

        internal static Service Current
        {
            get
            {
                if (using_ != null) return using_;
                Service first = Array.Find(Services, Ready);
                return first ?? Array.Find(Services, Allowed) ?? Services[Services.Length - 1];
            }
        }

        internal static string Address(string path)
        {
            Service one = Current;
            // Pollinations answers chat at its own address, with no path after it.
            return one.Address.EndsWith("/openai", StringComparison.Ordinal) ? path == "/chat/completions" ? one.Address : "https://text.pollinations.ai/models" : one.Address + path;
        }

        internal static void Sign(HttpWebRequest request)
        {
            request.UserAgent = DesktopNeon.Anon.Agent;
            string token = Current.Token;
            if (token != null) request.Headers["Authorization"] = "Bearer " + token;
        }

        private static readonly Regex ModelField = new Regex("\"model\"\\s*:\\s*\"(?:[^\"\\\\]|\\\\.)*\"");

        // Her other side's role-play instruction for whole asks on the free brain, set from its own file; empty leaves asks as they are.
        internal static string SenpaiWrap = "";

        private static readonly Regex Messages = new Regex("\"messages\"\\s*:\\s*\\[");

        // The ask's model set to the service it goes to, so a rested service's model never reaches the next.
        internal static byte[] Fit(byte[] payload)
        {
            string json = Encoding.UTF8.GetString(payload);
            string model = "\"model\":\"" + Current.Model + "\"";
            return Encoding.UTF8.GetBytes(Wrapped(ModelField.IsMatch(json) ? ModelField.Replace(json, model, 1) : json, Brain.SenpaiLive));
        }

        // On her other side the role-play instruction goes first, as its own system message, ahead of her own.
        internal static string Wrapped(string json, bool senpai)
        {
            if (!senpai || SenpaiWrap.Length == 0 || !Messages.IsMatch(json)) return json;
            string wrap = "{\"role\":\"system\",\"content\":" + new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(SenpaiWrap) + "},";
            return Messages.Replace(json, delegate(Match m) { return m.Value + wrap; }, 1);
        }

        internal static void Rest(Service one)
        {
            one.Fails++;
            one.RestUntil = Now().AddMinutes(Math.Min(60, Math.Pow(2, Math.Min(6, one.Fails - 1))));
        }

        // One ask through each ready service in turn; the last failure is thrown when none answered.
        internal static T Ask<T>(Func<T> ask, bool pictures = false)
        {
            Exception last = null;
            Service was = using_;
            try
            {
                foreach (Service one in Services)
                {
                    if (!Ready(one) || pictures && !one.Sees) continue;
                    using_ = one;
                    try
                    {
                        T answer = ask();
                        one.Fails = 0;
                        return answer;
                    }
                    catch (Exception error)
                    {
                        last = error;
                        Rest(one);
                        Brain.Log("PROBLEM", -1, "Online fallback: " + one.Name + " couldn't answer (" + (Brain.Brief(error.Message) ?? error.Message) + "); the next is asked.");
                    }
                }
            }
            finally { using_ = was; }
            throw last ?? new BrainException("Every free online brain is resting. Try again in a minute.", true);
        }

        // One ask with the free brain standing in for her keyed one, on this thread only.
        internal static T StandIn<T>(Func<T> ask, bool pictures = false)
        {
            Cloud was = Brain.StandIn;
            Brain.StandIn = Cloud();
            try { return Ask(ask, pictures); }
            finally { Brain.StandIn = was; }
        }

#if CHECKS
        // Each service in turn, the failed one resting; the model and address follow the service; a picture skips the blind.
        internal static void Check(System.Collections.Generic.List<string> checks)
        {
            Func<DateTime> nowWas = Now;
            DateTime at = new DateTime(2026, 12, 25, 0, 0, 0, DateTimeKind.Utc);
            System.Collections.Generic.List<string> wrong = new System.Collections.Generic.List<string>(), asked = new System.Collections.Generic.List<string>();
            try
            {
                Now = delegate { return at; };
                foreach (Service one in Services) { one.Fails = 0; one.RestUntil = DateTime.MinValue; }
                Cloud free = Cloud();
                if (free.Kind != Kind || free.Name != Name || Brain.Address(Kind, "/chat/completions") != Services[0].Address + "/chat/completions") wrong.Add("the free brain isn't its own kind at Kilo's address");
                string said = Ask(delegate
                {
                    asked.Add(Current.Name);
                    string model = Encoding.UTF8.GetString(Fit(Encoding.UTF8.GetBytes("{\"model\":\"" + Services[0].Model + "\",\"messages\":[]}")));
                    if (!model.Contains("\"" + Current.Model + "\"")) wrong.Add(Current.Name + " was sent another service's model: " + model);
                    if (Current == Services[0]) throw new WebException("429");
                    return "hi from " + Current.Name;
                });
                if (said != "hi from LLM7" || string.Join(",", asked.ToArray()) != "Kilo Gateway,LLM7" || Ready(Services[0])) wrong.Add("a refusal didn't pass on and rest: " + said + " / " + string.Join(",", asked.ToArray()));
                if (Current != Services[1]) wrong.Add("with Kilo resting the next ask doesn't go to LLM7");
                foreach (Service one in Services) one.RestUntil = DateTime.MinValue;
                Services[0].RestUntil = Services[1].RestUntil = at.AddHours(1);
                if (Address("/chat/completions") != "https://text.pollinations.ai/openai") wrong.Add("Pollinations isn't asked at its own address");
                bool threw = false;
                try { Ask(delegate { return "blind"; }, true); } catch (BrainException) { threw = true; }
                if (!threw) wrong.Add("a picture went to a service that can't see");
                foreach (Service one in Services) one.RestUntil = DateTime.MinValue;
                if (Services[0].Gated || !Services[1].Gated) wrong.Add("Kilo may take her other side's asks");
                string wrapWas = SenpaiWrap;
                SenpaiWrap = "Stay \"in\" role.";
                string plain = "{\"model\":\"m\",\"messages\":[{\"role\":\"system\",\"content\":\"hers\"}]}";
                if (Wrapped(plain, false) != plain) wrong.Add("an ask on her own side was wrapped");
                if (Wrapped(plain, true) != "{\"model\":\"m\",\"messages\":[{\"role\":\"system\",\"content\":\"Stay \\\"in\\\" role.\"},{\"role\":\"system\",\"content\":\"hers\"}]}") wrong.Add("her other side's ask wasn't wrapped first: " + Wrapped(plain, true));
                SenpaiWrap = "";
                if (Wrapped(plain, true) != plain) wrong.Add("an empty wrap changed the ask");
                SenpaiWrap = wrapWas;
            }
            finally
            {
                Now = nowWas;
                foreach (Service one in Services) { one.Fails = 0; one.RestUntil = DateTime.MinValue; }
            }
            if (wrong.Count > 0) throw new Exception("Free online brain went wrong: " + string.Join(" | ", wrong.ToArray()));
            checks.Add("PASS Online fallback's free brain: its own kind at Kilo's address, a refusal rests that service and the next answers with its own model, Pollinations at its own address, pictures only to services that see, Kilo never on her other side, her other side's asks wrapped in its role-play instruction");
        }
#endif
    }
}
