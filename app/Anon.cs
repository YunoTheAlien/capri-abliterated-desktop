namespace CapriDesktop
{
    // What every request she sends calls itself: a common browser, so none names her, her version or her home page.
    internal static class Anon
    {
        internal const string Agent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/141.0.0.0 Safari/537.36";

        // Asks this close together are one burst and keep one name; a name never lasts past the hour.
        internal static readonly System.TimeSpan Burst = System.TimeSpan.FromMinutes(5), Longest = System.TimeSpan.FromHours(1);

        private static readonly System.Random pick = new System.Random();
        private static string name;
        private static System.DateTime named, asked;

        // A made-up app name and version for a service that asks for one: letters only, nothing of hers.
        internal static string Client() { return Client(System.DateTime.UtcNow); }

        internal static string Client(System.DateTime now)
        {
            lock (pick)
            {
                if (name == null || now - asked > Burst || now - named >= Longest || now < asked)
                {
                    char[] letters = new char[pick.Next(5, 10)];
                    for (int i = 0; i < letters.Length; i++) letters[i] = (char)('a' + pick.Next(26));
                    name = new string(letters) + ":" + pick.Next(1, 10);
                    named = now;
                }
                asked = now;
                return name;
            }
        }
    }
}
