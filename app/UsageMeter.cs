using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text.RegularExpressions;

namespace CapriDesktop
{
    [DataContract]
    internal sealed class UsageOption
    {
        [DataMember(Name = "include_usage")] internal bool Include = true;
    }

    [DataContract]
    internal sealed class TokenReport
    {
        [DataMember(Name = "prompt_tokens")] public object Input;
        [DataMember(Name = "completion_tokens")] public object Output;
        [DataMember(Name = "cost")] public object Cost;
        [DataMember(Name = "prompt_tokens_details")] public TokenDetail Detail;
        [DataMember(Name = "prompt_cache_hit_tokens")] public object Cache;
    }

    [DataContract]
    internal sealed class TokenDetail
    {
        [DataMember(Name = "cached_tokens")] public object Cached;
    }

    // Amounts are estimates. Keep only daily totals by service and model. No prompts, responses, account IDs or keys.
    internal static class UsageMeter
    {
        internal static string Folder;
        private static readonly object gate = new object();
        private static readonly CultureInfo invariant = CultureInfo.InvariantCulture;
        [DataContract]
        private sealed class Total
        {
            [DataMember] internal string Day, Kind, Model;
            [DataMember] internal decimal Dollars;
            [DataMember] internal long Input, Output;
            [DataMember] internal int Missing, Calls;
        }

        // Conservative exact-name subset of the Capri 1.0.4 Spend.cs snapshot, USD per million.
        // Never infer a price from a nearby model name. Prefer the provider's own reported amount.
        private static readonly Dictionary<string, decimal[]> rates = new Dictionary<string, decimal[]>(StringComparer.Ordinal)
        {
            { "anthropic|claude-haiku-5-5", new[] { .1m, .01m, .5m } },
            { "anthropic|claude-sonnet-5-5", new[] { 2m, .1m, 10m } },
            { "anthropic|claude-opus-5-5", new[] { 4m, .2m, 20m } },
            { "openai|gpt-6.2-astra", new[] { 8m, .4m, 40m } },
            { "openai|gpt-6.1-terra", new[] { .50m, .025m, 2.50m } },
            { "openai|gpt-6-luna", new[] { .05m, .005m, .25m } },
            { "google|gemini-2.5-pro", new[] { 1.25m, .125m, 10m } },
            { "google|gemini-2.5-flash", new[] { .30m, .03m, 2.50m } },
            { "google|gemini-2.5-flash-lite", new[] { .10m, .01m, .40m } },
            { "google|gemini-3-pro", new[] { 2m, .2m, 12m } },
            { "google|gemini-3.1-pro", new[] { 2m, .2m, 12m } },
            { "google|gemini-3.1-flash-lite", new[] { .25m, .025m, 1.50m } },
            { "google|gemini-3.5-flash", new[] { 1.50m, .15m, 9m } },
            { "deepseek|deepseek-v4-pro", new[] { 1.32m, .044m, 3.96m } },
            { "deepseek|deepseek-flash", new[] { .30m, .006m, 1.20m } },
            { "deepseek|deepseek-v4-flash", new[] { .30m, .006m, 1.20m } }
        };

        internal static string Cheaper(string kind, string chosen, ICollection<string> offered)
        {
            decimal[] best;
            if (!rates.TryGetValue(kind + "|" + chosen, out best)) return null;
            string result = null;
            foreach (string candidate in offered)
            {
                decimal[] price;
                if (!rates.TryGetValue(kind + "|" + candidate, out price)) continue;
                if (price[0] >= best[0] || price[1] > best[1] || price[2] >= best[2]) continue;
                result = candidate;
                best = price;
            }
            return result;
        }

        private static decimal? Value(object value)
        {
            decimal amount;
            return value != null && decimal.TryParse(Convert.ToString(value, invariant), NumberStyles.Float, invariant, out amount)
                && amount >= 0 && amount < 10000000000m ? (decimal?)amount : null;
        }

        private static string PathFor(DateTime date)
        {
            return Path.Combine(Folder, "api-" + date.ToString("yyyy-MM", invariant) + ".json");
        }

        private static List<Total> Read(string path)
        {
            if (!File.Exists(path)) return new List<Total>();
            using (Stream file = File.OpenRead(path))
                return (List<Total>)new DataContractJsonSerializer(typeof(List<Total>)).ReadObject(file);
        }

        private static void Record(DateTime date, string kind, string model, long input, long cached, long stored, long output, decimal? told)
        {
            if (Folder == null || model == null || !Regex.IsMatch(model, @"\A[A-Za-z0-9._:/@+-]{1,150}\z")) return;
            decimal[] rate;
            if (told == null && input >= 0 && output >= 0 && cached >= 0 && stored >= 0 && rates.TryGetValue(kind + "|" + model, out rate))
                told = (input * rate[0] + cached * rate[1] + stored * rate[0] * 1.25m + output * rate[2]) / 1000000m;
            string day = date.ToString("yyyy-MM-dd", invariant);
            lock (gate)
            {
                string path = PathFor(date);
                List<Total> items = Read(path);
                Total row = items.Find(t => t.Kind == kind && t.Model == model && t.Day == day);
                if (row == null) { row = new Total { Day = day, Kind = kind, Model = model }; items.Add(row); }
                row.Calls++;
                if (told.HasValue) row.Dollars += told.Value;
                else row.Missing++;
                if (input >= 0) row.Input += input + cached + stored;
                if (output >= 0) row.Output += output;
                Directory.CreateDirectory(Folder);
                string temp = path + ".new";
                using (Stream file = File.Create(temp)) new DataContractJsonSerializer(typeof(List<Total>)).WriteObject(file, items);
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
            }
        }

        internal static void Count(Cloud remote, string model, TokenReport usage, ClaudeUsage claude)
        {
            if (Folder == null || remote == null || remote.Plan || remote.Code || remote.Kind == "local" || remote.Kind == "nvidia"
                || string.IsNullOrEmpty(model) || model.EndsWith(":free", StringComparison.Ordinal)) return;
            try
            {
                DateTime now = DateTime.Now;
                if (claude != null)
                {
                    if (claude.Iterations != null && claude.Iterations.Length > 0)
                    {
                        foreach (ClaudeIteration step in claude.Iterations)
                            if (step != null) Record(now, remote.Kind, step.Model ?? model, step.Fresh, step.Cached, step.Stored, step.Written, null);
                        return;
                    }
                    Record(now, remote.Kind, model, claude.Fresh, claude.Cached, claude.Stored, claude.Written, null);
                    return;
                }
                if (usage == null) usage = new TokenReport();
                long input = (long)(Value(usage.Input) ?? -1), output = (long)(Value(usage.Output) ?? -1);
                long cached = (long)(Value(usage.Detail == null ? null : usage.Detail.Cached) ?? Value(usage.Cache) ?? 0);
                Record(now, remote.Kind, model, input - cached, cached, 0, output, Value(usage.Cost));
            }
            catch (Exception) { /* A damaged or read-only meter must never interrupt an answer. */ }
        }

#if CHECKS
        internal static void Check(List<string> checks, string output)
        {
            string was = Folder;
            try
            {
                Folder = Path.Combine(output, "cost-" + Guid.NewGuid().ToString("N"));
                DateTime now = DateTime.Now;
                Cloud paid = new Cloud("AIza-test", "gemini-2.5-pro");
                TokenReport usage = new TokenReport { Input = 1000000, Output = 1000000, Cache = 200000 };
                Count(new Cloud(51234, "local"), "local", usage, null);
                Count(paid, "example:free", usage, null);
                if (Directory.Exists(Folder)) throw new Exception("Paid meter included local or free calls.");
                Count(paid, paid.Model, usage, null);
                if (!Report(now, false, 1).Contains("~$11.025")) throw new Exception("Wrong cached charge " + Report(now, false, 1));
                Count(paid, "unknown", null, null);
                if (!Report(now, true, 0).Contains("1 unpriced") || !Report(now, true, 2).Contains("unknown")) throw new Exception("An unpriced ask appeared free.");
                DateTime first = new DateTime(2020, 2, 1);
                Record(first, "custom", "one", 0, 0, 0, 0, 1.2m);
                Record(first.AddDays(1), "custom", "two", 0, 0, 0, 0, 2m);
                if (!Report(first, false, 0).Contains("~$1.20") || !Report(first, true, 0).Contains("~$3.20")
                    || !Report(first.AddMonths(1), true, 0).Contains("no recorded")) throw new Exception("Spend periods mixed");
                string chunks = "data: {\"choices\":[{\"index\":0,\"delta\":{\"content\":\"secret\"}}]}\n\ndata: {\"usage\":{\"prompt_tokens\":12,\"completion_tokens\":8,\"cost\":0.03},\"choices\":[]}\n\ndata: [DONE]\n\n";
                using (MemoryStream stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(chunks)))
                {
                    CompletionReply reply = Brain.ReadCompletion(stream);
                    Count(paid, "unknown", reply.Usage, null);
                    if (!Report(now, false, 2).Contains("~$0.03")) throw new Exception("Missing stream cost");
                }
                OpenAiRequest body = new OpenAiRequest { Stream = true, ReportUsage = true };
                string streamJson = System.Text.Encoding.UTF8.GetString(Brain.Json(body));
                body.Stream = false;
                if (!streamJson.Contains("\"stream_options\":{\"include_usage\":true}") || System.Text.Encoding.UTF8.GetString(Brain.Json(body)).Contains("stream_options"))
                    throw new Exception("Stream usage request shape");
                string ledger = File.ReadAllText(PathFor(now));
                if (ledger.Contains("secret") || ledger.Contains("AIza-test")) throw new Exception("Spend contained private data");
                if (Cheaper("google", "gemini-2.5-pro", new[] { "gemini-2.5-flash", "gemini-2.5-flash-lite" }) != "gemini-2.5-flash-lite"
                    || Cheaper("google", "unknown", new[] { "gemini-2.5-flash" }) != null) throw new Exception("Unsafe model comparison");
                checks.Add("PASS metering covers daily and monthly totals, cache, missing prices, free and local exclusions, streaming usage, privacy and cheaper listed alternatives");
            }
            finally { Folder = was; }
        }
#endif

        internal static string Report(DateTime date, bool month, int number)
        {
            try
            {
                List<Total> rows;
                lock (gate) rows = Read(PathFor(date));
                string today = date.ToString("yyyy-MM-dd", invariant);
                SortedDictionary<string, Total> groups = new SortedDictionary<string, Total>(StringComparer.Ordinal);
                Total sum = new Total();
                foreach (Total row in rows)
                {
                    if (!month && row.Day != today) continue;
                    string key = row.Kind + "/" + row.Model;
                    Total group;
                    if (!groups.TryGetValue(key, out group)) groups[key] = group = new Total { Model = key };
                    foreach (Total part in new[] { sum, group })
                    {
                        part.Dollars += row.Dollars;
                        part.Missing += row.Missing;
                        part.Calls += row.Calls;
                    }
                }
                if (number < 0 || number > groups.Count) return "No such model";
                Total show = number == 0 ? sum : new List<Total>(groups.Values)[number - 1];
                string title = number == 0 ? (month ? "Month" : "Today") : number + "/" + groups.Count + " " + show.Model;
                if (show.Calls == 0) return title + " · no recorded calls";
                return title + " · " + (show.Calls == show.Missing ? "unknown" : "~$" + show.Dollars.ToString("0.00####", invariant))
                    + (show.Missing > 0 ? " · " + show.Missing + " unpriced" : "") + (number == 0 ? " · " + groups.Count + " models" : "");
            }
            catch (Exception) { return "Cost data unavailable"; }
        }
    }
}
