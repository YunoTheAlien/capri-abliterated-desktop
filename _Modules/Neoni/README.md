# Neoni House for Windows

On a previous paired build, the build script moves the four old Town launcher files and copies their matching scene library into a unique folder under `appBuildOutput/NeoniNative/_retired`. It checks the test installation only when you specify `-InstallTest`. Saved days stay in place.

Run **NeoniHouse.exe** to start inside the furnished entrance. Keep its .dll, .deps.json and .runtimeconfig.json alongside Neoni.Scene.dll. House needs the .NET 10 Windows Desktop runtime and runs independently of DesktopNeon and BlockPlacer.

WASD walks, Q and E rotate, C changes the cutaway and F5 saves. House keeps the day in `Neoni/TimberRoad01/days.json` under the DesktopNeon data folder or, for a standalone copy, beside the program. On first use House copies a previous TimberRoad01 day if one exists. The original stays in place. An unreadable day disables saving for that session.

## Kitchen practice

In House, start on the ground floor between the entrance and kitchen. Press L to practise one lunch. Press L again or walk to take control. Press L to resume. One practice batch serves two meals and uses no Town funds. Press F5 to save progress and learned approaches. Pause with P.

## Build

From the source root with the .NET 10 SDK, run `powershell -NoProfile -ExecutionPolicy Bypass -File _Modules/Neoni/build.ps1 -Verify`. Add `-InstallTest` for appTest/Neoni. The ordinary build produces appBuildOutput/NeoniNative/Neoni. Shared world and rendering sources are linked at build time. The old HTML files, workshop executable and installed mod are unnecessary.

Verification checks House with an isolated save and a simulated TR1 exchange. Both start in the house. The linked session leaves the standalone day alone.

The [retired Town launcher](../../_retired/Neoni/Town/) remains available as source history. Its original shared scene is in revision `62438e63419`. House still uses the shared world and resident assets. New world development continues in [neoniWorld](../neoniWorld/README.md).
