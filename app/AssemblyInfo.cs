using System.Reflection;
using System.Runtime.InteropServices;

// The bridge for old installs says what it is in its own details.
#if ONEPROGRAM
[assembly: AssemblyTitle("DesktopNeon setup for older installs")]
#else
[assembly: AssemblyTitle("DesktopNeon desktop companion")]
#endif
[assembly: AssemblyDescription("An unofficial desktop companion")]
[assembly: AssemblyCompany("DesktopNeon fan project")]
[assembly: AssemblyProduct("DesktopNeon")]
[assembly: AssemblyCopyright("Copyright 2026 Lachy; fork by Yuno")]
[assembly: AssemblyVersion("0.9.1")]
[assembly: AssemblyFileVersion("0.10.627")]
[assembly: ComVisible(false)]
