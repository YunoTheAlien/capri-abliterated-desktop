# Neoni for Windows

Run **NeoniTown.exe** to start at the cedar mill or **NeoniHouse.exe** to start inside the house. Keep the files together. Each launcher needs its own .dll, .deps.json and .runtimeconfig.json, Neoni.Scene.dll and the .NET 10 Windows Desktop runtime. Neither launcher needs the other program, DesktopNeon or an installed BlockPlacer game.

WASD walks, Q and E rotate, C changes the cutaway and F5 saves. Both entry points use the same day under %LOCALAPPDATA%\DesktopNeon\Neoni\TimberRoad01. On first standalone use a previous TimberRoad01 day is copied if one exists. The original stays in place. An unreadable day disables saving for that session.

## House practice and Town conversations

In House, start on the ground floor between the entrance and kitchen. Press L to practise one lunch. Press L again or walk to take control. Press L to resume. One practice batch serves two meals and uses no Town funds. Press F5 to save progress and learned approaches. Pause with P.

In Town, press Y beside a resident and B for a story or follow-up. Every full heart opens a stage through ten hearts. The first chat each day earns 1/16 heart. Gifts, help and completed outings also count. Each resident left alone for a full game day has a 20% chance to lose a quarter heart. F5 saves the current day.

## Build

From the source root with the .NET 10 SDK, run `powershell -NoProfile -ExecutionPolicy Bypass -File _Modules/Neoni/build.ps1 -Verify`. Add `-InstallTest` for appTest/Neoni. The ordinary build produces appBuildOutput/NeoniNative/Neoni. Shared world and rendering sources are linked at build time. The old HTML files, workshop executable and installed mod are unnecessary.

DesktopNeon builds with the updated Dive connection can launch the package from a Neoni folder beside the host. F8 opens Town and Shift+F8 opens House. Linked sessions exchange the existing TR1 save packet with Dive and leave the standalone day alone.
