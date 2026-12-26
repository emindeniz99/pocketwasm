#!/usr/bin/env bash
# run.sh: the example of README.md as a reader makes it: its commands, its Program.cs, and what it prints. Only the clone is this checkout.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; project="$(cd "$here/../.." && pwd)"; cache="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}"; mkdir -p "$cache"; out="$(mktemp -d "$cache/readme.XXXX")"
python3 -I - "$project/README.md" "$out" <<'P'
import re, sys
text, out = open(sys.argv[1], encoding="utf-8").read(), sys.argv[2]
part = text[text.index("## Try it"):text.index("**In Unity**")]
blocks = dict(re.findall(r"```(\w+)\n(.*?)```", part, re.S))
commands = [line for line in blocks["sh"].splitlines() if not line.startswith("git clone")]
assert len(commands) == 2 and re.search(r"`(dotnet run[^`]*)`", part)
open(out + "/commands.sh", "w").write("set -e\n" + "\n".join(commands) + "\ncp Program.cs hello/Program.cs\n" + re.search(r"`(dotnet run[^`]*)`", part)[1] + " > said.txt\n")
open(out + "/Program.cs", "w", encoding="utf-8").write(blocks["csharp"])
open(out + "/want.txt", "w", encoding="utf-8").write(blocks["text"])
P
# With the names in the README, and nothing written into this checkout but its build.
mkdir "$out/$(basename "$(sed -n 's/^git clone //p' "$project/README.md")")"; cp -r "$project/src" "$out"/*/
cd "$out"; bash commands.sh > log.txt 2>&1 || { tail -15 log.txt; exit 1; }
diff want.txt said.txt && echo "the example of README.md runs and prints what it says"
