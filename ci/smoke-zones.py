"""The smoke sections a change touches, as a list for --only.

A section is picked when what it runs reaches a member the change edited: its own code, the Smoke methods it calls,
and what those call, two steps deep. Steps are left out (add --steps when a change is in one). Small runs per fix,
the full run once the work is done.

    python ci/smoke-zones.py              changes on this branch since main, plus uncommitted ones
    python ci/smoke-zones.py <base>       changes since <base>
    python ci/smoke-zones.py --why        each section with the member that picked it
"""
import os
import re
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
TREE = os.path.dirname(HERE)
APP = os.path.join(TREE, "app")

# A member's first line: modifiers, a type, its name, then ( { => or = ; good enough to say where each one starts.
DECLARED = re.compile(r"^\s*(?:\[[^\]]*\]\s*)*(?:(?:internal|private|public|protected|static|override|virtual|sealed|"
                      r"readonly|unsafe|partial|abstract|extern|new|const|async)\s+)+[\w<>\[\],.? ]*?\b(\w+)\s*(?:\(|\{|=>|=|;|$)")
SECTION = re.compile(r'Section\(checks,\s*"([\w-]+)"')
WORD = re.compile(r"\b[A-Za-z_]\w*\b")
# Names too common to say anything about a section on their own.
COMMON = {"Show", "Hide", "Close", "Dispose", "Start", "Stop", "Add", "Remove", "Clear", "Contains", "ToString", "Equals",
          "Run", "Get", "Set", "Text", "Name", "Value", "Count", "Length", "Width", "Height", "Left", "Top", "Size",
          "Location", "Visible", "Handle", "Invalidate", "Refresh", "Update", "Load", "Save", "Read", "Write", "Open"}


def git(*args):
    return subprocess.run(["git", "-C", TREE] + list(args), capture_output=True, text=True, encoding="utf-8",
                          errors="replace").stdout


def members(lines):
    """Each member's name and line span in one file."""
    starts = []
    for number, line in enumerate(lines):
        found = DECLARED.match(line)
        if found and found.group(1) not in ("if", "while", "for", "foreach", "switch", "return", "using", "new"):
            starts.append((number, found.group(1)))
    spans = []
    for index, (start, name) in enumerate(starts):
        end = starts[index + 1][0] if index + 1 < len(starts) else len(lines)
        spans.append((name, start, end))
    return spans


def changed_members(base):
    """Names of the members whose lines the change touched, from the new side of the diff and uncommitted edits."""
    touched = {}
    for diff in (git("diff", "-U0", base + "...HEAD", "--", "app"), git("diff", "-U0", "HEAD", "--", "app")):
        path = None
        for line in diff.splitlines():
            if line.startswith("+++ "):
                path = line[6:] if line.startswith("+++ b/") else None
            elif line.startswith("@@") and path:
                hunk = re.match(r"@@ -\d+(?:,\d+)? \+(\d+)(?:,(\d+))? @@", line)
                start, count = int(hunk.group(1)), int(hunk.group(2) or "1")
                touched.setdefault(path, set()).update(range(start - 1, start - 1 + max(count, 1)))
    names = set()
    for path, rows in touched.items():
        full = os.path.join(TREE, path.replace("_Modules/_Mainframe/", "", 1).replace("CapriSourceFiles/", "", 1)) if not os.path.isabs(path) else path
        if not os.path.exists(full):
            top = os.path.dirname(TREE)
            full = os.path.join(os.path.dirname(top) if os.path.basename(top) == "_Modules" else top, path)
        if not full.endswith(".cs") or not os.path.exists(full):
            continue
        with open(full, encoding="utf-8-sig", errors="replace") as handle:
            lines = handle.read().splitlines()
        for name, start, end in members(lines):
            if any(start <= row < end for row in rows):
                names.add(name)
    return names - COMMON


def main():
    args = [a for a in sys.argv[1:] if not a.startswith("--")]
    why = "--why" in sys.argv
    base = args[0] if args else "main"
    changed = changed_members(base)
    if not changed:
        print("No source change since " + base + ".")
        return
    bodies, sections = {}, []
    for file in sorted(os.listdir(APP)):
        if not file.endswith(".cs"):
            continue
        with open(os.path.join(APP, file), encoding="utf-8-sig", errors="replace") as handle:
            lines = handle.read().splitlines()
        for name, start, end in members(lines):
            bodies.setdefault(name, []).append("\n".join(lines[start:end]))
        for line in lines:
            for found in SECTION.finditer(line):
                sections.append((found.group(1), line[found.end():]))

    def reaches(text, depth, seen):
        hits = set(WORD.findall(text)) & changed
        if hits or depth == 0:
            return hits
        for word in set(WORD.findall(text)) - seen - COMMON:
            if word in bodies and len(bodies[word]) <= 3:
                seen.add(word)
                for body in bodies[word]:
                    hits |= reaches(body, depth - 1, seen)
        return hits

    # A name declared in more than one place (a field, an overload, another class's member) says nothing on its own.
    declared = {}
    for name, found in bodies.items():
        declared[name] = len(found)
    changed = set(name for name in changed if declared.get(name, 0) == 1)
    picked = []
    for name, call in sections:
        hits = reaches(call, 2, set())
        if hits and name not in [p for p, _ in picked]:
            picked.append((name, sorted(hits)))
    print("Changed: " + ", ".join(sorted(changed)))
    if not picked:
        print("No section reaches these; a smoke run would not test this change.")
        return
    if why:
        for name, hits in picked:
            print("  " + name + ": " + ", ".join(hits))
    print("--only " + ",".join(name for name, _ in picked) + " --no-steps")


if __name__ == "__main__":
    main()
