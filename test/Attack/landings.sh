#!/usr/bin/env bash
# landings.sh [COUNT] [SEED] [FILE...]: landings.py over COUNT modules of wasm-smith of each of four kinds, two made by hand, and the files, with all parts of the core and with those of Tiny. Then with each of its planted faults, which it has to find. Needs cargo and python3. A module of a real program is worth more than a thousand of the random ones, for the compiler joins what clang writes.
set -euo pipefail
. "$(dirname "$0")/common.sh"; count="${1:-3000}"; seed="${2:-1}"; shift 2 2>/dev/null || shift $#; out="$(mktemp -d "$work/landings.XXXX")"
export CARGO_TARGET_DIR="$work/smith-target"; cargo build -q --release --manifest-path "$here/smith/Cargo.toml"
python3 - "$out" <<'P'
import sys
def u(n):
    return bytes([n]) if n < 128 else bytes([n & 127 | 128]) + u(n >> 7)
def module(name, body):
    body = b"\0" + body + b"\x0b"
    code = b"\x01" + u(len(body)) + body
    open(sys.argv[1] + "/" + name, "wb").write(b"\0asm\1\0\0\0" + b"\x01\x06\x01\x60\x02\x7f\x7f\x00" + b"\x03\x02\x01\x00" + b"\x0a" + u(len(code)) + code)
# loop { if (a) b += 1; continue }: a jump lands between the sum and the jump back.
module("sum.wasm", b"\x03\x40\x20\0\x04\x40\x20\1\x41\1\x6a\x21\1\x0b\x0c\0\x0b")
# A loop of 40,000 instructions: the jump back is longer than 16 bits.
module("long.wasm", b"\x03\x40" + b"\x20\1\x20\0\x73\x21\1" * 40000 + b"\x20\0\x41\5\x48\x0d\0\x0b")
P
kinds=(plain every objects memories); : > "$out/modules.txt"
for i in 0 1 2 3; do k=${kinds[$i]}; [ "$k" != every ] || k=""; "$CARGO_TARGET_DIR/release/smith" $((seed * 10 + i)) "$count" $k | cut -f1 >> "$out/modules.txt"; done
files=("$out/sum.wasm" "$out/long.wasm" "$out/modules.txt" "$@"); code=0
python3 "$here/landings.py" landings "${files[@]}" || code=1
python3 "$here/landings.py" --tiny landings "${files[@]}" || code=1
for p in $(python3 "$here/landings.py" --names); do
  if python3 "$here/landings.py" --plant "$p" landings "${files[@]}" > "$out/$p.log" 2>&1; then echo "NOT FOUND: the planted fault $p"; code=1
  elif ! grep -m1 "^LANDINGS" "$out/$p.log" | sed "s/^/$p: /"; then cat "$out/$p.log"; code=1; fi
done
echo "$out"; exit $code
