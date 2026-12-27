#!/usr/bin/env python3
"""findings.py FOLDER: what the sanitizers wrote there, each finding once: how often, what, and the first functions of C#. Ends with 1 when there is one."""
from collections import Counter
from pathlib import Path
import re
import sys

found, first = Counter(), {}
for f in sorted(Path(sys.argv[1]).glob("*")):
    text = f.read_text(errors="replace")
    for part in re.split(r"(?=^\S*: runtime error: |^==\d+==ERROR: |^WARNING: ThreadSanitizer: )", text, flags=re.M):
        head = re.match(r"(.*?runtime error: .*|==\d+==ERROR: .*|WARNING: ThreadSanitizer: .*)", part)
        if not head:
            continue
        # il2cpp marks in each method that its texts and classes are there, with a plain write, and a fence stands before it.
        if re.search(r"Location is global '[^']*::s_Il2CppMethodInitialized'", part):
            continue
        frames = re.findall(r"^\s+#\d+ (?:0x[0-9a-f]+ in )?(\S+)", part, re.M)
        what = re.sub(r"0x[0-9a-f]+|==\d+==|\(pid=\d+\)|-?\d[\d.e+]*", "N", re.sub(r".*/", "", head[1]))
        key = (what, tuple(frames[:4]))
        found[key] += 1
        first.setdefault(key, (f, part))
for (what, frames), count in found.most_common():
    print("SAYS %dx %s\n     %s" % (count, what[:200], " < ".join(frames)))
print("%d findings, %s" % (len(found), sys.argv[1]))
sys.exit(1 if found else 0)
