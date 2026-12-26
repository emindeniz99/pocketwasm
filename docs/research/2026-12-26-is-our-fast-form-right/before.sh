#!/usr/bin/env bash
# before.sh FOLDER: a copy of this project in a new folder whose core is the one from before the cells (f3b99c23). All else is as it is here, so the two apps of unity/Trial/make.sh differ in the core only.
set -euo pipefail
here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"; project="$(cd "$here/../../.." && pwd)"
[ $# = 1 ] && [ ! -e "$1" ] || { sed -n '2p' "$0" | sed 's/^# //'; exit 2; }
mkdir -p "$1/projects/csharp-wasm-core"; to="$(cd "$1" && pwd)/projects/csharp-wasm-core"
git -C "$project" archive HEAD . | tar -x -C "$to"
find "$to/src/WasmCore" -name '*.cs' -delete; git -C "$project" archive f3b99c235 src/WasmCore | tar -x -C "$to"
python3 - "$to" "$(git -C "$project" log -1 --format=%h)" <<'P'
import re
import sys
to, now = sys.argv[1:]
def change(name, old, new):
    text = open(to + name).read()
    assert len(re.findall(old, text, re.S)) == 1, (name, old)
    open(to + name, "w").write(re.sub(old, lambda _: new, text, flags=re.S))
# What the file with ready code keeps only of cells.
change("/bench/programs/ReadyCode.cs", r"#define CELLS\n", "")
# The report of the app names its engine, and this copy has no commit.
change("/unity/Trial/make.sh", r"\|\| echo unknown\)", '|| echo "the core before the cells, beside %s")' % now)
P
echo "$to"
