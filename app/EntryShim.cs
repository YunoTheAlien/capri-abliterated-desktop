using System;

// The starter is pinned and asks for this type by its old full name, so this one class keeps the old namespace.
namespace CapriDesktop
{
    // Her starter's way in: .NET hosting calls a static int method taking one string, on the starter's thread. Her
    // arguments are read again from the process, the same as Main would get them.
    public static class Entry
    {
        public static int Start(string commandLine)
        {
            string[] all = Environment.GetCommandLineArgs();
            string[] args = new string[Math.Max(0, all.Length - 1)];
            Array.Copy(all, 1, args, 0, args.Length);
            return DesktopNeon.Program.Main(args);
        }
    }
}
