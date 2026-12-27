#!/usr/bin/env python3
"""research.py [-check]: writes docs/research/README.md, a list of all pages there by day, with their titles. -check changes nothing and ends with 1 when the list is an old one."""
import json
from pathlib import Path
import re
import sys

core = Path(__file__).resolve().parent.parent
folder = core / "docs/research"
# Pages that stay in the private repository are in no list that goes with the project.
exports = core.parent.parent / "scripts/split-repo/split.config.json"
stays = next((e["exclude"] for e in json.loads(exports.read_text(encoding="utf-8"))["exports"] if e["name"] == core.name), []) if exports.exists() else []
days = {}
for page in sorted(folder.glob("20*.md")):
    if "docs/research/" + page.name in stays:
        continue
    title = re.search(r"^# (.+)$", page.read_text(encoding="utf-8"), re.M)
    days.setdefault(page.name[:10], []).append("- [%s](%s)" % (title[1] if title else page.stem[11:], page.name))
text = "# What was measured, tried and found\n\nEach page is true for its day and is not changed when the code goes on. What holds today stands in [the decisions](../decisions.md), with links to these pages. `tools/research.py` writes this list.\n"
for day in sorted(days, reverse=True):
    text += "\n## %s\n\n%s\n" % (day, "\n".join(days[day]))
index = folder / "README.md"
if "-check" in sys.argv:
    if not index.exists() or index.read_text(encoding="utf-8") != text:
        sys.exit("docs/research/README.md is an old one: run tools/research.py")
else:
    index.write_text(text, encoding="utf-8")
print("%d pages of research" % sum(map(len, days.values())))
