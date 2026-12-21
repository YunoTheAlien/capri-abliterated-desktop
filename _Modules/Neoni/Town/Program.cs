namespace Neoni;

internal static class Program
{
    [System.STAThread]
    private static int Main() => Standalone.Run(house: false);
}
