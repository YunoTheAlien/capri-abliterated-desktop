# -*- coding: utf-8 -*-
# A page mod's web folder as the web.zip the mods directory serves beside its mod file: every file under it, sorted,
# forward slashes, one fixed date, so the same folder always packs to the same bytes and the same hash.
#     python -I ci/pack-web.py ../_Modules/MapMaker/src/mapmaker-web <to>/mods/mapmaker/web.zip
import os
import shutil
import sys
import zipfile

folder, to = sys.argv[1], sys.argv[2]

# A page with js/shared carries the bits shared between pages (the block editor, the window helper, three.js), and one
# with js/blueprints the Blueprints core and editor: each copy is brought up to date from _Modules/_Shared/src first,
# so every page packs the same bytes.
for inside, kept in (('shared', 'bits'), ('blueprints', 'blueprints')):
    shared = os.path.join(folder, 'js', inside)
    source = os.path.normpath(os.path.join(os.path.abspath(folder), '..', '..', '..', '_Shared', 'src', kept))
    if os.path.isdir(shared) and os.path.isdir(source):
        for name in sorted(os.listdir(source)):
            mine, theirs = os.path.join(shared, name), os.path.join(source, name)
            if os.path.isfile(theirs) and (not os.path.isfile(mine) or open(mine, 'rb').read() != open(theirs, 'rb').read()):
                shutil.copyfile(theirs, mine)
                print('%s: refreshed from %s' % (mine, theirs))
names = []
for top, dirs, files in os.walk(folder):
    dirs.sort()
    for name in sorted(files):
        if name.startswith('.'):
            continue
        full = os.path.join(top, name)
        names.append((os.path.relpath(full, folder).replace(os.sep, '/'), full))
names.sort()
os.makedirs(os.path.dirname(os.path.abspath(to)), exist_ok=True)
with zipfile.ZipFile(to, 'w', zipfile.ZIP_DEFLATED) as zipped:
    for inside, full in names:
        entry = zipfile.ZipInfo(inside, date_time=(1980, 1, 1, 0, 0, 0))
        entry.compress_type = zipfile.ZIP_DEFLATED
        entry.external_attr = 0o644 << 16
        zipped.writestr(entry, open(full, 'rb').read())
print('%s: %d files, %d bytes' % (to, len(names), os.path.getsize(to)))
