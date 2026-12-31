#!/usr/bin/env bash
# states.sh OLD: does a saved state go from another core to this one and back, when the module has globals that never change? OLD: a checkout of this project. The module has constants of its own in 32 and 64 bits and as float and vector, one that the game gives, one that is made from that, and variables.
# The game that saves gives 5, the one that restores gives 5 or 7, before or after its functions ran. What is right: the state's numbers count, as in each core before.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; project="$(cd "$here/../../.." && pwd)"; old="$(cd "$1" && pwd)"; work="$(mktemp -d)"
cat > "$work/m.wat" <<'W'
(module
  (import "e" "speed" (global $speed i32))
  (global $own i32 (i32.const 11)) (global $wide i64 (i64.const 0x1234567890abcdef)) (global $f f64 (f64.const 2.5)) (global $v v128 (v128.const i32x4 1 2 3 4))
  (global $made i32 (global.get $speed)) (global $count (mut i32) (i32.const 0))
  (func (export "count") (global.set $count (i32.add (global.get $count) (global.get $speed))))
  ;; In a loop, in a comparison, as a number of an addition and as the operand of a mask.
  (func (export "look") (result i64) (local $i i32) (local $r i64)
    (loop $l
      (local.set $r (i64.add (i64.mul (local.get $r) (i64.const 31)) (i64.and (global.get $wide) (i64.extend_i32_u (i32.add (local.get $i) (global.get $speed))))))
      (if (i32.lt_s (local.get $i) (global.get $made)) (then (local.set $r (i64.add (local.get $r) (i64.extend_i32_u (i32x4.extract_lane 2 (global.get $v)))))))
      (br_if $l (i32.lt_u (local.tee $i (i32.add (local.get $i) (i32.const 1))) (global.get $own))))
    (i64.add (i64.add (local.get $r) (i64.trunc_f64_s (f64.mul (global.get $f) (f64.const 2)))) (i64.extend_i32_u (global.get $count)))))
W
wasm-tools parse "$work/m.wat" -o "$work/m.wasm"
cat > "$work/P.cs" <<'C'
using System; using System.IO; using PocketWasm;
static class P
{
    static Instance Open(string f, int speed) { var s = new Store(); return new Instance(new Module(File.ReadAllBytes(f)), new Imports().Add("e", "speed", new Global(s, 'i', speed)), s); }
    static void Main(string[] a)
    {
        if (a[0] == "save") { var i = Open(a[1], 5); i.Call("count"); i.Call("count"); File.WriteAllBytes(a[2], i.Save()); Console.WriteLine("saved " + i.Call("look")); return; }
        foreach (int speed in new[] { 5, 7 }) foreach (bool ran in new[] { false, true })
        {
            Instance i = Open(a[1], speed);
            if (ran) { i.Call("count"); i.Call("look"); }
            try { i.Restore(File.ReadAllBytes(a[2])); string r = i.Call("look") + ""; i.Call("count"); Console.WriteLine("game gives " + speed + (ran ? ", ran before" : "") + ": " + r + ", then " + i.Call("look")); }
            catch (WasmTrap e) { Console.WriteLine("game gives " + speed + ": refused, " + e.Message); }
        }
    }
}
C
for one in "old=$old" "new=$project"; do n="${one%%=*}"; mkdir "$work/$n"; cp "${one#*=}"/src/PocketWasm/*.cs "$work/P.cs" "$work/$n/"
  echo '<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><LangVersion>9.0</LangVersion><InvariantGlobalization>true</InvariantGlobalization></PropertyGroup></Project>' > "$work/$n/p.csproj"
  dotnet build "$work/$n" -c Release -v q -nologo -clp:NoSummary -o "$work/$n-out" > "$work/log" || { grep -m 5 error "$work/log"; exit 1; }; dotnet "$work/$n-out/p.dll" save "$work/m.wasm" "$work/$n.state"; done
for way in "old old" "old new" "new old" "new new"; do read -r from to <<< "$way"; echo "== $from to $to"; dotnet "$work/$to-out/p.dll" restore "$work/m.wasm" "$work/$from.state"; done
