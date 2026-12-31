# -*- coding: utf-8 -*-
# Neoni's food pictures: the block placer sheets her grocery, meal and want maps name, whole, and a list of each one's
# cell, named by one hash; then neoni-art.zip, her pictures plus these, as the mods directory serves it.
#     python -I ci/pack-neoni-items.py <BlockPlacer folder> <mods/neoni-art folder> <neoni.neon-code> <out folder>
import hashlib
import json
import os
import re
import sys
import zipfile

placer, art, code, out = sys.argv[1], sys.argv[2], sys.argv[3], sys.argv[4]
# The pack is the Neoni version it ships with: she reads the highest pack, whatever its files' times.
version = re.search(r'^// version: ([0-9.]+)$', open(code, encoding='utf-8').read(), re.M).group(1)
items = os.path.join(placer, 'src', 'block-placer-web', 'textures', 'items')
index = open(os.path.join(placer, 'src', 'block-placer-web', 'js', 'item-atlas-index.js'), encoding='utf-8').read()
atlas = json.loads(re.search(r'export const ATLAS = (\{.*?\});', index, re.S).group(1))
provisioning = json.load(open(os.path.join(placer, 'item-packs', 'neoni-provisioning.json'), encoding='utf-8'))
groceries = dict(provisioning['groceryMap'])
# Her kept meals and food wants by their named close matches, as "meal: <title>" and "want: <name>", so they never meet
# a grocery's name.
for kind, named in (('meal', provisioning.get('mealMap', {})), ('want', provisioning.get('wantMap', {}))):
    for name, item in named.items():
        # A name is one field of a "name | sheet | x | y | size" row, so it can't hold a bar or a line break.
        if '|' in name or '\n' in name or '\r' in name:
            sys.exit('%sMap name %r holds a | or a line break' % (kind, name))
        groceries[kind + ': ' + name] = item


# The sheet holding an item, found as the block placer finds it (item-atlas.js atlasSheetOf): first in the index.
def sheet_of(item):
    for name, (size, cells) in atlas.items():
        if name.startswith(('food/', 'resources/', 'tools/')) and item in cells:
            return name, size, cells.index(item)
    return None


rows, sheets = [], set()
for grocery in sorted(groceries):
    found = sheet_of(groceries[grocery])
    if found is None:
        sys.exit('pack-neoni-items: ' + grocery + ' maps to ' + groceries[grocery] + ', which no sheet has')
    name, size, at = found
    sheets.add(name)
    # Cells run three a row, as item-atlas.js cuts them.
    rows.append((grocery, name.replace('/', '-'), at % 3 * size, at // 3 * size, size))

# The public source build needs the same sheets as the starter, including those the game does not draw.
if out == '--list-inputs':
    for name in sorted(sheets):
        if not re.fullmatch(r'(food|resources|tools)/[a-zA-Z0-9_-]+', name):
            sys.exit('Unexpected house sheet name')
        print('BlockPlacer/src/block-placer-web/textures/items/' + name + '.png')
    sys.exit(0)

digest = hashlib.sha256()
for name in sorted(sheets):
    digest.update(name.encode('utf-8'))
    digest.update(open(os.path.join(items, name + '.png'), 'rb').read())
digest.update(json.dumps(rows).encode('utf-8'))
tag = 'items-' + digest.hexdigest()[:8]

made = os.path.join(out, 'items')
os.makedirs(made, exist_ok=True)
lines = ['pack: ' + version, '# Each grocery\'s, kept meal\'s and food want\'s block placer picture: name | sheet file | x | y | cell size.']
lines += ['%s | %s-%s.png | %d | %d | %d' % (g, tag, f, x, y, s) for g, f, x, y, s in rows]
with open(os.path.join(made, tag + '.txt'), 'w', encoding='utf-8', newline='\n') as f:
    f.write('\n'.join(lines) + '\n')
for name in sorted(sheets):
    with open(os.path.join(items, name + '.png'), 'rb') as f, open(os.path.join(made, tag + '-' + name.replace('/', '-') + '.png'), 'wb') as to:
        to.write(f.read())

# Share an explicit list with the host. Old builds can leave extra assets in the output.
generated = [tag + '.txt'] + [tag + '-' + name.replace('/', '-') + '.png' for name in sorted(sheets)]
with open(os.path.join(out, 'house-items.txt'), 'w', encoding='utf-8', newline='\n') as manifest:
    manifest.write('\n'.join(generated) + '\n')

# The zip: every file flat, sorted, one fixed date, so the same files always pack to the same bytes.
files = [(n, os.path.join(art, n)) for n in os.listdir(art) if os.path.isfile(os.path.join(art, n))]
files += [(n, os.path.join(made, n)) for n in generated]
with zipfile.ZipFile(os.path.join(out, 'neoni-art.zip'), 'w', zipfile.ZIP_DEFLATED) as z:
    for n, path in sorted(files):
        if 'REJECTED' in n.upper() or n.upper().startswith(('FIXTAIL_', 'DIVE-', 'UI-CRAFT-DIVE.')):
            continue
        info = zipfile.ZipInfo(n, (1980, 1, 1, 0, 0, 0))
        info.compress_type = zipfile.ZIP_DEFLATED
        z.writestr(info, open(path, 'rb').read())
print(tag, len(rows), 'pictures', len(sheets), 'sheets')
