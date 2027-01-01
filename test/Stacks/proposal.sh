#!/usr/bin/env bash
# proposal.sh [STEPS]: whether stacks-1 can carry the stack switching proposal. Takes its official tests, makes calls of stacks-1 of their instructions with proposal/, and runs them whole and in slices. FILL=1: only makes the modules and prints their folder.
# LOWER=1: tools/lower does all of it, for a core that has neither the instructions nor objects and exceptions. Modules that hand each other continuations are made one before, with wasm-merge.
# Not in it: what a validator has to refuse, because the converter reads modules that are valid. Needs git, cargo and wasm-tools.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; cache="${TESTS:-$HOME/.cache/pocketwasm-tests}"; mkdir -p "$cache"; out="$(mktemp -d "$cache/switching.XXXX")"
command -v wasm-tools > /dev/null || PATH="$PATH:$HOME/.cache/tools/cargo/bin"
commit=f0b43efd4952e6520592e4d601f2c271ea6cd659 # main on 2026-11-16
from="$cache/stack-switching-${commit:0:8}"
[ -d "$from/test" ] || { git init -q "$from"; git -C "$from" fetch -q --depth 1 https://github.com/WebAssembly/stack-switching.git $commit; git -C "$from" checkout -q FETCH_HEAD; }
CARGO_TARGET_DIR="$cache/proposal" cargo build -q --release --locked --manifest-path "$here/proposal/Cargo.toml"
"$cache/proposal/release/proposal" > "$out/glue.wasm"
merge=""; [ -z "${LOWER:-}" ] || { TICKS="TRANSLATED;WASM_NO_SIMD;WASM_NO_RELAXED_SIMD;WASM_NO_EXCEPTIONS;WASM_NO_TAIL_CALLS;WASM_NO_FUNCTION_REFERENCES;WASM_NO_GC;WASM_NO_MEMORIES"; merge="$(ls "$cache"/languages/tools/binaryen/*/bin/wasm-merge 2> /dev/null | tail -1)" || true; merge="${merge:-none}"; }
# The tests, the examples of the proposal that check something, and what they all leave out.
names=()
for f in "$from"/test/core/stack-switching/{cont,resume_throw}.wast "$from"/proposals/stack-switching/examples/*.wast "$here/switching.wast"; do
  name="$(basename "$f" .wast)"; wasm-tools json-from-wast "$f" --wasm-dir "$out" -o "$out/$name.json" 2> "$out/$name.why" && names+=("$name") || echo "wasm-tools does not read $name: $(head -1 "$out/$name.why")"
done
python3 -I - "$out" "$cache/proposal/release/proposal" "$merge" "${names[@]}" <<'END'
import json, subprocess, sys
out, tool, merge, *files = sys.argv[1:]
left = 0
names = []


# With tools/lower: one module of this one and those that it may import from.
def lowered(old, new, others):
    if others:
        if merge == "none":
            return False
        r = subprocess.run([merge, "-all", "--disable-custom-descriptors", old, "main", *(x for one in others.items() for x in one[::-1]), "--rename-export-conflicts", "-o", new + ".all"], capture_output=True, text=True)
        assert r.returncode == 0, r.stderr
        old = new + ".all"
    subprocess.run([tool, "-lower", old, new], check=True)
    return True


for name in files:
    lines = []
    others = {}
    last = None
    for c in json.load(open(f"{out}/{name}.json"))["commands"]:
        kind, line = c["type"], c["line"]
        if kind == "module":
            made = c["filename"].replace(".wasm", ".calls.wasm")
            last = f"{out}/{c['filename']}"
            if not merge:
                subprocess.run([tool, last, f"{out}/{made}"], check=True)
            elif not lowered(last, f"{out}/{made}", others):
                print(f"NOT TRIED: {name}:{line} on: wasm-merge is not there, test/Languages/run.sh ocaml brings it", file=sys.stderr)
                break
            lines.append(["module", line, c.get("name", ""), made])
        elif kind == "register":
            others[c["as"]] = last
            lines.append(["register", line, c.get("name", ""), c["as"]])
        elif kind == "assert_invalid":
            left += 1
            lines.append(["invalid", line, "", c["filename"]])
        else:
            a = c["action"]
            assert a["type"] == "invoke"
            value = lambda v: f"{v['type']}:{v.get('value', 0)}"
            what = {"assert_return": "return", "action": "return", "assert_trap": "trap", "assert_suspension": "trap", "assert_exception": "exception", "assert_exhaustion": "Limit"}[kind]
            lines.append([what, line, a.get("module", ""), a["field"], " ".join(map(value, a["args"])), " ".join(map(value, c.get("expected", [])))])
    open(f"{out}/{name}.txt", "w").write("".join("\t".join(map(str, l)) + "\n" for l in lines))
    names.append(name + ".txt")
open(f"{out}/list.txt", "w").write("\n".join(names) + "\n")
print(f"{left} tests of the validator left out", file=sys.stderr)
END
[ -z "${LOWER:-}" ] || { wasm-tools parse "$here/owned.wat" -o "$out/owned.wasm"; "$cache/proposal/release/proposal" -lower "$out/owned.wasm" "$out/owned.wasm"; }
[ -n "${LOWER:-}" ] || for f in left left-first left-second left-late; do wasm-tools parse "$here/$f.wat" -o "$out/$f.joined"; done
[ -z "${FILL:-}" ] || { echo "$out"; exit; }
dotnet build "$here" -c Release -v q -nologo -clp:NoSummary "-p:Ticks=\"${TICKS:-}\"" -o "$out/bin" > "$out/build.txt" || { grep -m 10 error "$out/build.txt" | sort -u; exit 1; }
dotnet "$out/bin/stacks.dll" official "$out" "$@"
