#!/usr/bin/env bash
# size.sh: what unity/Samples/JavaScript/Sql.cs adds to a game that has scripts, and to one that has compiled plugins too: bytes of the program and its metadata, each zipped, ARM64, -Os. Needs what bench/guest-size.sh needs. Ten minutes.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; . "$here/../../../bench/common.sh"; export OPT=-Os ARCH=arm64; "$bench/unity.sh" >&2; "$bench/arm64.sh" >&2
ticks="$(python3 "$project/unity/parts.py" tiny)"; ticks="${ticks%;};WASM_GUESTS"; w="$(mktemp -d "$BENCH/build/sql.XXXX")"
cat > "$w/with.cs" <<'C'
using System; using WasmCore; using WasmCore.Samples;
static class More
{
    sealed class G : ISqlite
    {
        public int Execute(string s, object[] v) { return s.Length; }
        public void Rows(string s, object[] v, Func<string[], object[], bool> r) { r(new[] { s }, v); }
    }
    public static void Use() { }
#if PLUGIN
    public static void AddTo(Imports i) { new Sql(new G()).AddTo(i); }
#endif
    public static void Give(ScriptHost s) { s.Give(new Sql(new G())); }
}
C
cat > "$w/without.cs" <<'C'
using WasmCore;
static class More { public static void Use() { } public static void AddTo(Imports i) { } public static void Give(ScriptHost s) { } }
C
for half in "SCRIPTS;WASM_NO_GUEST_PLUGINS" "PLUGIN;SCRIPTS"; do for level in Experimental Minimal; do
  for k in without with; do
    dll="$(mktemp -d "$BENCH/build/dll.XXXX")"; library "$dll" "$ticks;$half"
    { echo "-define:$half;WASM_GUESTS"; generator; echo "$bench/programs/GuestSize.cs"; echo "$w/$k.cs"; [ $k = without ] || echo "$project/unity/Samples/JavaScript/Sql.cs"; } > "$dll/main.rsp"
    read -r _ _ zipped metadata <<< "$(size_of "$(il2cpp sql-size "$dll" "@$dll/main.rsp" $level)")"; [ $k = with ] || was=$((zipped + metadata))
  done
  echo "$half, stripping ${level/Experimental/High}: $((zipped + metadata - was)) bytes"
done; done
