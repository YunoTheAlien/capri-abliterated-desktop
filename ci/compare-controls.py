# Two spacing surveys' controls.tsv compared: controls a picture no longer shows, and each picture's count.
# A picture now showing another window is listed apart. Exit 1 when a control went missing from the same window.
#
#     python -I ci/compare-controls.py <before controls.tsv> <after controls.tsv>
import collections, io, re, sys

try:
    sys.stdout.reconfigure(encoding="utf-8", errors="replace")
except Exception:
    pass


# Rows that list the PC rather than her code: Focus / Quiet's app sections follow the apps it finds there.
FROM_THE_PC = (("focus-quiet-settings", "FoldHead"),)


# Numbers (a count, a reading, a time) are set aside, and a text box is known by its kind alone.
def same(kind, text, picture=""):
    if kind in ("TextBox", "RichTextBox"):
        return ""
    if any(place in picture and kind == what for place, what in FROM_THE_PC):
        return "(the PC's)"
    return re.sub(r"[0-9]+", "#", text)


def read(path):
    held = collections.defaultdict(collections.Counter)
    for row in io.open(path, encoding="utf-8"):
        parts = row.rstrip("\r\n").split("\t", 2)
        if len(parts) == 3:
            held[re.sub(r"[0-9]+", "#", parts[0])][parts[1] + " \"" + same(parts[1], parts[2], parts[0]) + "\""] += 1
    return held


before, after = read(sys.argv[1]), read(sys.argv[2])
gone, other, lines = 0, [], []
for picture in sorted(before):
    if picture not in after:
        lines.append("picture not taken after: " + picture + " (" + str(sum(before[picture].values())) + " controls)")
        gone += sum(before[picture].values())
        continue
    lost = before[picture] - after[picture]
    count_before, count_after = sum(before[picture].values()), sum(after[picture].values())
    kept = count_before - sum(lost.values())
    if lost and count_before and kept * 2 < count_before:
        other.append(picture + ": " + str(count_before) + " -> " + str(count_after) + " (another window shown)")
        continue
    if lost or count_before != count_after:
        lines.append(picture + ": " + str(count_before) + " -> " + str(count_after))
        for control, times in sorted(lost.items()):
            lines.append("    missing: " + control + (" x" + str(times) if times > 1 else ""))
            gone += times
for line in lines:
    print(line)
if other:
    print("pictures showing another window than before (not counted):")
    for line in other:
        print("    " + line)
new = sorted(set(after) - set(before))
if new:
    print("new pictures: " + str(len(new)))
print("controls missing: " + str(gone))
sys.exit(1 if gone else 0)
