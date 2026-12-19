# Known issues and fixes: DesktopNeon.exe

Built by `ci/build-starter.cmd`. A release ships the published starter unchanged; a rebuild is a new file and is
checked before it ships.

## Known issues

1. Any version text block (StringFileInfo) in `starter.rc` fails, whatever its names or values.
2. The full-size icon fails. The icon cut to 16, 24, 32 and 48 px (`assets/chip-small.ico`) passes.
3. Whole-program optimisation (`/GL`, `/LTCG`) fails on toolsets 14.44 to 14.52. The same code without it passes.
4. Removing the string table or `/guard:cf` makes it worse. Keep both.
5. `/O2` in place of `/O1` makes it worse. The shared C runtime (`/MD`) is no better and needs the Visual C++ runtime
   on the target PC.
6. Line ending changes in the source change the bytes. Keep the files as committed.

## How to make files going forward

1. Keep `starter.rc` to the small icon, the manifest and the string table. No version block.
2. Build with `ci/build-starter.cmd` as it stands: `/O1 /MT /Brepro /guard:cf`, no `/GL`, no `/LTCG`, no `/CETCOMPAT`.
3. Rebuild only when the starter's source changes. An unchanged starter keeps its known hash.
4. After a compiler update, rebuild and check before shipping. If it fails, compare the compiler build in its Rich
   header with the last clean starter's.
5. It ships bare, or in the setup zip beside the core. Not alone in any other archive.
