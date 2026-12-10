# A personality's own SFW lines for one action, checked and laid into her library file (assets/lines/<name>.sfw.md).
#   python ci/own-lines.py check|apply <folder> [name ...]

# <folder> holds <personality>.<action>.txt files (genki.high-five.txt), one line per line, # lines left out. Names
# pick files by their start ("genki", "genki.tickle"); none means all. Actions are ACTIONS below, personalities PEOPLE.

# check, with the lines her file has: count (500 wanted), repeats, five words in a row shared, a match with the shared
# pool or the other side (its number only), a setting-like line, a question, over 110 characters.

# apply: checks first and writes nothing while a pool has a problem; then each pool goes under its heading (made before
# Pet names when missing), a new file starting "# <title>", CRLF.
import os, re, sys, glob

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
ACTIONS = {
    'pat': 'When you pet her',
    'kiss': 'When you kiss her',
    'high-five': 'When you high five her',
    'tickle': 'When you tickle her',
    'shoulders': 'When you touch her shoulders',
    'middle': 'When you touch her middle',
    'legs': 'When you touch her legs',
    'feet': 'When you touch her feet',
}
# The shared pool each action falls back to: the pool text file holding its stock text, and its section there.
SHARED = {
    'pat': ('ActLines.txt', 'When you pat her'),
    'kiss': ('ActLines.txt', 'When you kiss her'),
    'high-five': ('ActLines.txt', 'When you high five her'),
    'tickle': ('Touch.txt', 'When you tickle her'),
    'shoulders': ('Touch.txt', 'When you touch her shoulders'),
    'middle': ('Touch.txt', 'When you touch her middle'),
    'legs': ('Touch.txt', 'When you touch her legs'),
    'feet': ('Touch.txt', 'When you touch her feet'),
}
USAGE = 'python ci/own-lines.py check|apply <folder> [name ...]   (see the top of this file)'
PEOPLE = {
    'caregiver': 'Caregiver', 'welcome-home': 'Welcome Home', 'devoted': 'Devoted', 'genki': 'Genki', 'mentor': 'Mentor',
    'bratty': 'Bratty', 'sassy': 'Sassy', 'kuudere': 'Kuudere', 'dandere': 'Dandere', 'bookworm': 'Bookworm', 'emo': 'Emo',
    'free-spirit': 'Free spirit', 'feral': 'Feral',
}
WANT = 500


def words(line):
    # A leading tone cue ("[warmly] ") is not part of the line: two lines with only their cue apart are one line.
    line = re.sub(r'^\s*[\[(][^\])]{1,40}[\])]\s+', '', line)
    return re.findall(r"[a-z0-9%']+", line.lower().replace('\u2019', "'"))


def key(line):
    return ' '.join(words(line))


def section(path, heading):
    if not os.path.exists(path): return []
    rows, inside = [], False
    for line in open(path, encoding='utf-8').read().replace('\r\n', '\n').split('\n'):
        if line.startswith('## '): inside = line[3:].strip() == heading; continue
        if inside and line.strip() and not line.startswith('>'): rows.append(line.strip())
    return rows


def shared_pool(action):
    # Its stock text, carried as pool text (app/pools, PoolText's "=== <name>" pools).
    name, heading = SHARED[action]
    rows, inside = [], False
    for line in open(os.path.join(ROOT, 'app', 'pools', name), encoding='utf-8').read().replace('\r\n', '\n').split('\n'):
        if line.startswith('=== '): inside = False; continue
        if line.startswith('## '): inside = line[3:].strip() == heading; continue
        if inside and line.strip() and not line.startswith('>'): rows.append(line.strip())
    return rows


def other_side():
    keys = set()
    for f in glob.glob(os.path.join(ROOT, 'app', '*.local.cs')):
        text = open(f, encoding='utf-8', errors='replace').read()
        for m in re.finditer(r'@"((?:[^"]|"")*)"|"((?:[^"\\\n]|\\.)*)"', text):
            body = m.group(1) if m.group(1) is not None else m.group(2)
            for piece in re.split(r'\\n|\r?\n', body):
                k = key(piece)
                if k: keys.add(k)
    # And the local pool text carried as a resource (PoolText.cs), line by line.
    for f in glob.glob(os.path.join(ROOT, 'app', 'pools', '*.local.txt')):
        for piece in open(f, encoding='utf-8', errors='replace').read().split('\n'):
            k = key(piece)
            if k: keys.add(k)
    return keys


def library(person):
    return os.path.join(ROOT, 'assets', 'lines', person + '.sfw.md')


def pools(folder, picked):
    found = []
    for path in sorted(glob.glob(os.path.join(folder, '*.txt'))):
        name = os.path.basename(path)[:-4]
        if picked and not any(name == p or name.startswith(p + '.') for p in picked): continue
        person, _, action = name.partition('.')
        if person not in PEOPLE or action not in ACTIONS:
            print('%s: not <personality>.<action>.txt with a known personality and action' % name); sys.exit(2)
        rows = [l.strip() for l in open(path, encoding='utf-8') if l.strip() and not l.lstrip().startswith('#')]
        found.append((person, action, rows))
    return found


def check(person, action, rows, others):
    heading = ACTIONS[action]
    old = section(library(person), heading)
    shared = set(key(l) for l in shared_pool(action))
    problems = []
    seen, grams = {}, {}
    for i, l in enumerate(old + rows):
        new = i >= len(old)
        where = 'new %d' % (i - len(old) + 1) if new else 'kept %d' % (i + 1)
        k = key(l)
        if k in seen: problems.append('repeat: %s (with %s)' % (where, seen[k]))
        seen.setdefault(k, where)
        w = k.split()
        for j in range(len(w) - 4):
            g = ' '.join(w[j:j + 5])
            if g in grams and grams[g] != where: problems.append('five in a row: %s (with %s): %s' % (where, grams[g], g))
            grams.setdefault(g, where)
        if not new: continue
        if k in others: problems.append('matches an other-side line: %s' % where)
        if k in shared: problems.append('matches the shared pool: %s: %s' % (where, l))
        if re.match(r"^[A-Za-z][A-Za-z ']{0,24}:\s", l): problems.append('reads as a setting: %s: %s' % (where, l))
        if l.rstrip().endswith('?'): problems.append('a question: %s: %s' % (where, l))
        if len(l) > 110: problems.append('over 110 characters: %s' % where)
    total = len(old) + len(rows)
    if total < WANT: problems.append('%d lines with hers, under %d' % (total, WANT))
    return len(old), total, problems


def lay(person, action, rows):
    path, heading = library(person), ACTIONS[action]
    text = open(path, encoding='utf-8').read().replace('\r\n', '\n') if os.path.exists(path) else '# ' + PEOPLE[person] + '\n\n'
    lines = text.split('\n')
    head = '## ' + heading
    if head in lines:
        at = lines.index(head) + 1
        while at < len(lines) and not lines[at].startswith('## ') and lines[at].strip(): at += 1
        lines[at:at] = rows
    else:
        block = [head] + rows + ['']
        if '## Pet names' in lines:
            at = lines.index('## Pet names')
            lines[at:at] = block
        else:
            while lines and lines[-1] == '': lines.pop()
            lines += [''] + block
    text = '\n'.join(lines)
    if not text.endswith('\n'): text += '\n'
    open(path, 'w', encoding='utf-8', newline='').write(text.replace('\n', '\r\n'))
    return os.path.exists(path)


def main():
    if len(sys.argv) < 3 or sys.argv[1] not in ('check', 'apply'):
        print(USAGE); sys.exit(2)
    mode, folder, picked = sys.argv[1], sys.argv[2], sys.argv[3:]
    found = pools(folder, picked)
    if not found: print('no pools in', folder); sys.exit(2)
    others = other_side()
    bad = 0
    for person, action, rows in found:
        kept, total, problems = check(person, action, rows, others)
        print('%s %s: %d kept + %d new = %d, %d problems' % (PEOPLE[person], action, kept, len(rows), total, len(problems)))
        for p in problems[:40]: print('   ' + p)
        bad += len(problems)
    if mode == 'check': sys.exit(1 if bad else 0)
    if bad: print('nothing applied: fix the problems first'); sys.exit(1)
    for person, action, rows in found:
        lay(person, action, rows)
        print('laid %s %s: %d in %s' % (PEOPLE[person], action, len(section(library(person), ACTIONS[action])), os.path.basename(library(person))))


main()
