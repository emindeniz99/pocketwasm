"""links.py: do the documents name files that exist, and does nothing name what stays at home? Exit 1 with a list if not.

1. Links of all .md files: the file, and the heading behind a #.
2. What does not go into the public repository, by the list "exclude" in scripts/split-repo/split.config.json of the repository around this project: no file that goes may name one of those. Only where that file is.
3. A guide that gives a program files says which tick of Unity it needs: Tiny has none, and nobody finds that out before the first file is opened.
4. Links and names that lead out of the project, such as ../../AGENTS.md, and words about the sessions of the agents that made it, which nobody outside can follow. Only PLAN.md may, which stays.
5. A moving picture as AVIF has 8 bits. With 4:4:4 and 10 Safari showed a black box, on iPhones and an iPad, and no browser on a computer says so.
"""
import json
import os
import re
import subprocess
import sys

root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
os.chdir(root)
files = [f for f in sorted(set(subprocess.run(["git", "ls-files", "-co", "--exclude-standard", "."], capture_output=True, text=True, check=True).stdout.splitlines())) if os.path.isfile(f)]
if not files:
    sys.exit("git names no files")
LIST = "../../scripts/split-repo/split.config.json"
stays = []
if os.path.exists(LIST):
    with open(LIST, encoding="utf-8") as f:
        stays = next((e["exclude"] for e in json.load(f)["exports"] if e["repo"] == "pocketwasm"), [])
# A report is named by its file alone too.
NAMED = re.compile(r"(?<![\w-])(%s)" % "|".join(re.escape(s.replace("docs/research/", "").rstrip("/")) for s in stays)) if stays else None
OUT = re.compile(r"csharp-js-engine/docs|\bplayground\b|\bmonorepo\b|(?:feat|fix|test|review|docs|research|perf|chore)/csharp-wasm|\.claude/|scripts/split-repo|\b[Ss]essions? (?:that|of the)\b|\b(?:core|components|attack|scripts|languages)(?:'s)? session\b|\b[Tt]he (?:owner|lead) (?:asked|decided|saw|said|wants|wondered)\b")
bad, links = [], 0


def slugs(path):
    """The names that GitHub gives the headings of a file."""
    seen, fence = {}, False
    with open(path, encoding="utf-8") as f:
        for line in f:
            if line.startswith("```"):
                fence = not fence
            m = None if fence else re.match(r"#+\s+(.*)", line)
            if m:
                text = re.sub(r"\[([^\]]*)\]\([^)]*\)", r"\1", m[1].strip()).lower()
                slug = re.sub(r"[^\w\- ]", "", text).replace(" ", "-")
                n = seen.get(slug, -1) + 1
                seen[slug] = n
                yield slug if n == 0 else "%s-%d" % (slug, n)


# Files = new Module(..), ReadFile, WriteFile, or the module by its name.
FILES, TICK = re.compile(r"Files = new Module\(|\bWriteFile\(|files\.wasm"), "Files for programs"

for f in files:
    home = any(f == s or s.endswith("/") and f.startswith(s) for s in stays)
    if f in ("tools/links.py", "tools/research.py") or not re.search(r"\.(md|sh|py|mjs|js|ts|cs|csproj|c|h|txt|yml|json|editorconfig|wat|wit)$", f):
        continue
    with open(f, encoding="utf-8", errors="replace") as g:
        lines = g.read().split("\n")
    uses = next((i for i, line in enumerate(lines, 1) if FILES.search(line)), 0)
    if uses and TICK not in "\n".join(lines) and re.search(r"\.md$|^unity/Samples/.*\.cs$", f) and not re.search(r"docs/research/|CHANGELOG|THIRD-PARTY|^test/|^docs/(decisions|versions)\.md", f):
        bad.append("%s:%d: a program gets files here, and nothing says that Unity needs the tick *%s*" % (f, uses, TICK))
    for number, line in enumerate(lines, 1):
        at = "%s:%d: " % (f, number)
        for what in (NAMED, OUT) if not home else ():
            m = what and what.search(line)
            if m:
                bad.append(at + "a name of something that stays behind: " + m[0])
        if not f.endswith(".md"):
            continue
        for target in re.findall(r"\]\(([^)\s]+)\)", re.sub(r"`[^`]*`", "", line)):
            if re.match(r"[a-z]+:", target):
                continue
            links += 1
            path, _, anchor = target.partition("#")
            to = os.path.normpath(os.path.join(os.path.dirname(f), path)) if path else f
            if to.startswith("..") and not home:
                bad.append(at + "a link out of the project: " + target)
            elif not os.path.exists(to):
                bad.append(at + "a link to nothing: " + target)
            elif anchor and to.endswith(".md") and anchor not in slugs(to):
                bad.append(at + "no such heading: " + target)
for f in subprocess.run(["git", "ls-files", "--cached", "--others", "--exclude-standard", "*.avif"], capture_output=True, text=True, check=True).stdout.split("\n"):
    head = open(f, "rb").read(4096) if f and os.path.exists(f) else b""
    # Behind "av1C" stand the version, the level and a byte of marks, whose second one means more than 8 bits.
    if b"avis" in head[:48] and head[head.index(b"av1C") + 6] & 0x40:
        bad.append(f + ": a moving AVIF with more than 8 bits, which Safari can show as a black box: -pix_fmt yuv444p")
for b in bad:
    print(b)
print("%d links in %d files, %d wrong" % (links, len(files), len(bad)))
sys.exit(1 if bad else 0)
