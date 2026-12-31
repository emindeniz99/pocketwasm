#!/usr/bin/env bash
# guest-size.sh: what [Guest] adds to a Unity game that runs a module already, zipped: the class of GuestSize.cs with a struct, an object and a task, for compiled guests alone, for scripts alone and for both, and each class more. OFFERS: the plugin offers functions to the game too, and each class more comes with one of four such functions. The code of the game stays whole, as in Unity below the stripping level High. ARCH: arm64 (without it) or x64. LEVELS: "High Minimal". OPT: -Os. The first time some minutes.
set -euo pipefail
. "$(dirname "$0")/common.sh"
export ARCH="${ARCH:-arm64}" OPT="${OPT:--Os}"; "$bench/unity.sh"; [ "$ARCH" = x64 ] || "$bench/arm64.sh"
out="$(mktemp -d "$BENCH/build/guest-size.XXXX")"
none="WASM_NO_SIMD;WASM_NO_RELAXED_SIMD;WASM_NO_EXCEPTIONS;WASM_NO_TAIL_CALLS;WASM_NO_FUNCTION_REFERENCES;WASM_NO_GC;WASM_NO_WASI;WASM_NO_LOADER;WASM_NO_JOIN;WASM_NO_SERVICES;WASM_NO_PIECES;WASM_NO_MEMORIES;WASM_NO_TRACES"
# Classes with eight members each: two texts, two numbers, four methods. $1: how many.
more() {
  python3 -I - "$1" <<'P'
import sys
n = int(sys.argv[1])
for i in range(n):
    print('[Guest("shop%d")] public sealed partial class Shop%d { public int A%d { get; set; } public string B%d { get; set; } public double C%d; public int D%d(int x, string y) { return x + y.Length + A%d; } public string E%d(double x) { return B%d + x; } public Offer F%d(Offer x) { x.Price += %d; return x; } public void G%d(bool x) { if (x) C%d++; } }' % ((i,) * 13))
each = lambda f: "".join(f % ((i,) * f.count("%d")) for i in range(n))
print("static class More {")
print(each("static Shop%d s%d = new Shop%d(); "))
print("public static void Use() { " + each("s%d.G%d(s%d.D%d(1, s%d.E%d(2)) > s%d.F%d(new Offer()).Price); ") + " }")
print("#if PLUGIN\npublic static void AddTo(PocketWasm.Imports i) { " + each("s%d.AddTo(i); ") + " }\n#endif")
print("#if SCRIPTS\npublic static void Give(PocketWasm.ScriptHost s) { " + each("s.Add(s%d); ") + " }\n#endif")
print("#if OFFERS\npublic static void Call(PocketWasm.Instance i) { " + each("var p%d = new Plug%d(i); p%d.D(p%d.A(1, p%d.B(2)) > p%d.C(new Offer()).Price); ") + " }\n#endif\n}")
print("#if OFFERS\n" + each('[GuestExports("plug%d")] public sealed partial class Plug%d { public partial int A(int x, string y); public partial string B(double x); public partial Offer C(Offer x); public partial void D(bool x); }\n') + "#endif")
P
}
one() { # LEVEL DEFINES COUNT
  local dll; dll="$(mktemp -d "$BENCH/build/dll.XXXX")"; library "$dll" "$none$([ "$2" = NONE ] || echo ";WASM_GUESTS;$2")"
  { echo "using PocketWasm;"; more "$3"; } > "$dll/more.cs"; { echo "-define:$2$([ "$2" = NONE ] || echo ";WASM_GUESTS")"; [ "$2" = NONE ] || generator; echo "$bench/programs/GuestSize.cs"; echo "$dll/more.cs"; } > "$dll/main.rsp"
  read -r _ _ zipped metadata <<< "$(size_of "$(il2cpp guest-size "$dll" "@$dll/main.rsp" "$1")")"; echo $((zipped + metadata))
}
generator > /dev/null
jobs=(); for level in ${LEVELS:-High Minimal}; do for what in NONE "PLUGIN;WASM_NO_GUEST_SCRIPTS" "PLUGIN;OFFERS;WASM_NO_GUEST_SCRIPTS" "SCRIPTS;WASM_NO_GUEST_PLUGINS" "PLUGIN;SCRIPTS"; do for count in 0 20; do jobs+=("$level $what $count"); done; done; done
# Two at a time: each compiles C++ with several processes of its own.
for job in "${jobs[@]}"; do while [ "$(jobs -rp | wc -l)" -ge 2 ]; do wait -n; done; read -r level what count <<< "$job"; one "$([ "$level" = High ] && echo Experimental || echo "$level")" "$what" "$count" > "$out/$level.$what.$count" & done; wait
echo "| $ARCH, $OPT, bytes zipped | $(sed 's/ / | each class more | /g' <<< "${LEVELS:-High Minimal}") | each class more |"; echo "|---|---:|---:|---:|---:|"
for what in "PLUGIN;WASM_NO_GUEST_SCRIPTS" "PLUGIN;OFFERS;WASM_NO_GUEST_SCRIPTS" "SCRIPTS;WASM_NO_GUEST_PLUGINS" "PLUGIN;SCRIPTS"; do
  row="| $what |"; for level in ${LEVELS:-High Minimal}; do a=$(($(cat "$out/$level.$what.0") - $(cat "$out/$level.NONE.0"))); b=$(($(cat "$out/$level.$what.20") - $(cat "$out/$level.NONE.20"))); row="$row $a | $(((b - a) / 20)) |"; done; echo "$row"
done
