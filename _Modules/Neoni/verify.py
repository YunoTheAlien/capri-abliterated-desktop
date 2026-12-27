"""Check Neoni House with its five runtime files and the Windows desktop runtime."""
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
import uuid

package = Path(sys.argv[1]).resolve()
# Keep this run's test profile and files beside the package, outside the install set.
isolated = tempfile.mkdtemp(prefix="house-check-", dir=package.parent)
folder = Path(isolated)
for file in ("Neoni.Scene.dll", "NeoniHouse.exe", "NeoniHouse.dll",
             "NeoniHouse.deps.json", "NeoniHouse.runtimeconfig.json"):
    shutil.copyfile(package / file, folder / file)
env = dict(os.environ, DESKTOPNEON_STORE_CHECK=uuid.uuid4().hex, TEMP=isolated, TMP=isolated)
for linked in (False, True):
    args = [str(folder / "NeoniHouse.exe"), "--verify-neoni"]
    if linked:
        args.append("--dive-link")
    result = subprocess.run(args, cwd=folder, env=env, creationflags=subprocess.CREATE_NO_WINDOW,
                            capture_output=True, timeout=240,
                            input=b"TR1|53|30|0|0|0|0|0|0|\nsaved\n" if linked else b"")
    print(result.stderr.decode(errors="replace").strip(), flush=True)
    result.check_returncode()
    if b"PASS" not in result.stderr or linked and not result.stdout.startswith(b"TR1|54|30|0|0|0|0|0|"):
        raise RuntimeError("Neoni House did not return a valid result")
