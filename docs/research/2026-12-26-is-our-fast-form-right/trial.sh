#!/usr/bin/env bash
# trial.sh FOLDER: a copy of the project in a new folder, with the main loop that runs cells of 8 bytes (cells.patch) and a test for functions with many registers. Nothing of it is in the core. Then, for example:
#   FOLDER/test/check.sh                                 all tests
#   ../../../bench/count.sh now= cells=@FOLDER           machine instructions
#   ../../../bench/speed.sh now=../../.. cells=FOLDER    time
# WINDOWS=1: instead of the patch only windows.py, which leaves the instructions as they are.
set -euo pipefail
here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"; project="$(cd "$here/../../.." && pwd)"
[ $# = 1 ] && [ ! -e "$1" ] || { sed -n '2,/^set/s/^# \?//p' "$0" | sed '$d'; exit 2; }
mkdir -p "$1/projects"; to="$(cd "$1" && pwd)/projects/csharp-wasm-core"
git -C "$project" archive --prefix=projects/csharp-wasm-core/ HEAD . | tar -x -C "$1"
if [ -n "${WINDOWS:-}" ]; then python3 "$here/windows.py" "$to/src/WasmCore"; else patch -s -p3 -d "$to" < "$here/cells.patch"; fi
python3 "$here/registers.py" > "$to/test/Spec/own/registers.wast"
# The report of the app for phones names its engine, and this copy has no commit.
what=cells; [ -z "${WINDOWS:-}" ] || what=windows
python3 - "$to/unity/Trial/make.sh" "the trial of $what on $(git -C "$project" log -1 --format=%h)" <<'P'
import sys
text = open(sys.argv[1]).read()
assert text.count("|| echo unknown)") == 1
open(sys.argv[1], "w").write(text.replace("|| echo unknown)", '|| echo "%s")' % sys.argv[2]))
P
echo "$to"
