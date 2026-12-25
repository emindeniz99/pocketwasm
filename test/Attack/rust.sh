#!/usr/bin/env bash
# rust.sh [CRATE...]: the tests of Rust libraries, compiled for WASI with three sets of flags, in V8 and in the core. A name and its version for each. Needs cargo with the target wasm32-wasip1.
set -euo pipefail
. "$(dirname "$0")/common.sh"; [ $# -gt 0 ] || set -- regex-syntax-0.8.5 regex-1.11.1 hashbrown-0.15.2 num-bigint-0.4.6 ryu-1.0.18 miniz_oxide-0.8.2 sha2-0.10.8 indexmap-2.7.0 itoa-1.0.14 smallvec-1.13.2
out="$(mktemp -d "$work/rust.XXXX")"; mkdir -p "$work/crates"; export out work here
one() { # CRATE NUMBER FLAGS
  local dir="$out/$1-$2" target="$work/rust-target-$2"
  mkdir -p "$dir"; cp -r "$work/crates/$1/." "$dir"; printf '\n[workspace]\n' >> "$dir/Cargo.toml"
  # shellcheck disable=SC2086 # several flags
  (cd "$dir" && CARGO_TARGET_DIR="$target" RUSTFLAGS="$3" cargo test --target wasm32-wasip1 --profile "$( [ "$2" = 0 ] && echo dev || echo release)" --no-run --message-format=json 2> "$dir.log") |
    python3 -I -c 'import json, shutil, sys
for i, x in enumerate(json.loads(l) for l in sys.stdin if l.startswith("{")):
    if x.get("executable") and x.get("profile", {}).get("test"): shutil.copy(x["executable"], sys.argv[1] + "-" + x["target"]["name"] + ".wasm")' "$dir" || true
}
export -f one
for c in "$@"; do
  [ -d "$work/crates/$c" ] || curl -sSfL "https://static.crates.io/crates/${c%-*}/$c.crate" | tar -xz -C "$work/crates"
done
# One process for each set of flags: cargo builds side by side by itself.
flags=("" "-Ctarget-feature=+simd128,+tail-call" "-Copt-level=s -Ctarget-feature=+extended-const")
for k in ${SETS:-0 1 2}; do for c in "$@"; do one "$c" "$k" "${flags[$k]}"; done & done; wait
find "$out" -maxdepth 1 -name '*.wasm' | LC_ALL=C sort | sed 's/$/\t--test-threads=1/' > "$out/list"
grep -h -m 3 '^error' "$out"/*.log | sort | uniq -c | head || true
"$here/compare.sh" "$out/list"
