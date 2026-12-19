# Known issues and fixes: the native setup

`ci/build-setup.cmd` still builds DesktopNeon-Setup.exe from this folder, but no release ships it.

## Known issues

1. A program that downloads files and runs them fails on its first read whatever is changed: names, hashes, version
   text, details, optimisation or language (native and .NET both). Upstream's own setup with only the pinned hash
   changed failed the same way.
2. Its replacement passes: DesktopNeon-Setup-<version>.zip holds the starter as DesktopNeon-Setup.exe and
   DesktopNeonCore.dll. Run from the zip, the starter's own install window lays both down.

## How to make files going forward

1. Do not ship this program or any other downloader. New installs take the setup zip.
2. A change here does not reach a release. Any plan to ship it again needs a fresh check first.
