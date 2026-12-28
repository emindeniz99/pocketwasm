#!/usr/bin/env bash
# lists.sh CACHE [SECONDS [JOBS] | again | FILE]: see run.sh, target lists. SOURCE: another files.c, to plant a fault.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; cache="$1"; what="${2:-3600}"; out="$(mktemp -d "$cache/lists.XXXX")"; corpus="$out/kept"; unpack lists "$corpus"
echo 'int main(void) { return sizeof(void *) == 4 ? 0 : 1; }' > "$out/try.c"
clang -m32 "$out/try.c" -o "$out/try" 2> /dev/null && "$out/try" || { echo "NOT TRIED lists: no C for 32 bits (Ubuntu: apt-get install gcc-multilib)"; exit 0; }
# Its allocator gives pieces of 16 bytes and twice as many each, and never gives one back: an array that is too short by some bytes would not show.
python3 -I - "${SOURCE:-$here/../../plugins/files/files.c}" "$out/files.here.c" <<'P'
import sys
text = open(sys.argv[1]).read()
start, end = text.index("extern u8 __heap_base;"), text.index("// ---- what there is")
text = text[:start] + "#define take own_take\n#define drop own_drop\n#define more own_more\n" + text[end:]
all_go = "end = 0; __builtin_memset(freed, 0, sizeof freed);"
assert text.count(all_go) == 1
text = text.replace(all_go, "own_clear();")
import_ = '__attribute__((import_module("app"), import_name("door"))) '
assert text.count(import_) == 1 and text.count("__attribute__((export_name(name)))") == 1
open(sys.argv[2], "w").write(text.replace(import_, "").replace("__attribute__((export_name(name)))", ""))
P
# Not shift: a time whose upper half has its first bit set is moved up as a number with a sign. clang does what is meant.
build() { clang -m32 -g -O1 -w -I"$out" -fsanitize="$1" -fno-sanitize=alignment,shift "${@:3}" "$here/lists.c" -o "$out/$2"; }
build fuzzer,address,undefined lists
if [ "$what" = again ]; then "$out/lists" -close_fd_mask=1 "$corpus"/* > "$out/log" 2>&1 || { grep -E 'WRONG|ERROR|runtime error' "$out/log"; exit 1; }; echo "lists: $(find "$corpus" -type f | wc -l) files, 0 wrong"; exit; fi
if [ -e "$what" ]; then "$out/lists" "$what"; exit; fi
learned="$cache/learned/lists"; found="$cache/found/lists"; mkdir -p "$learned" "$found" "$here/corpus"
[ -e "$learned/seeded" ] || { build address,undefined make -DMAKES; "$out/make" "$learned"; touch "$learned/seeded"; }
"$out/lists" "$learned" "$corpus" -max_total_time="$what" -timeout=20 -report_slow_units=30 -rss_limit_mb=3000 -max_len=8000 -artifact_prefix="$found/" -fork="${3:-1}" -ignore_crashes=1 -ignore_timeouts=1 -ignore_ooms=1 > "$out/log" 2>&1 || true
grep -E '^#[0-9]+: ' "$out/log" | tail -1; ls "$found" | wc -l | sed 's/$/ files that end wrong/'
if [ -n "${SMALL:-}" ]; then mkdir "$out/small"; "$out/lists" -set_cover_merge=1 -max_len=1000 "$out/small" "$corpus" "$learned" > "$out/merge" 2>&1 || true; pack "$out/small" lists; fi
[ "$(ls "$found" | wc -l)" = 0 ]
