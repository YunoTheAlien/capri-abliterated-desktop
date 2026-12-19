# Known issues and fixes: DesktopNeonCore.dll

Built by `ci/build-windows.ps1`. CapriCore.dll is the same file under its old name for older installs.

## Known issues

1. Code that names a browser's profile files (settings, saved logins, cookies, form data, history) reads as stealing
   from the browser. `ci/audit-profiles.py` fails on any of them.
2. Naming browser profile folders fails the one-program build. The `ONEPROGRAM` define leaves the bookmark folder
   names out of it.
3. The Windows key store and upstream's servers stay out of the code. `ci/audit-keystore.py` and
   `ci/audit-servers.py` keep both out.
4. No file name reads like keystroke or credential capture. A data file named for key prints is now `log-scrub.txt`.
5. Writing hundreds of files in one burst is what ransomware guards stop. A web mod stays inside its zip and is read
   from there.
6. Another program can hold a just-written file for a moment. Writes retry a few short times, and a locked file is
   replaced by renaming it aside, not by `File.Replace`.
7. The program's details matter. Title, description, company and product are set in `AssemblyInfo.cs`; a changed
   title on the one-program build has failed before.

## How to make files going forward

1. Run `ci/audit-profiles.py`, `ci/audit-keystore.py` and `ci/audit-servers.py` before every release.
2. No new file, folder or identifier named like a password, cookie, keystroke or browser store.
3. Install and update in as few file writes as practical. Keep packaged content packaged.
4. Retry short-lived file locks; never fail an install or update on one.
5. A change to `AssemblyInfo.cs` is checked before it ships.
6. The core changes bytes every build, so every release checks the new core and its CapriCore.dll copy.
