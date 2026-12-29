#!/usr/bin/env bash
# guests.sh [CHECKOUT]: a converted component whose imports are the functions of a C# class with [Guest], without ConvertedComponent.cs. It takes the guests of test/Guests in Rust and C, makes components of them, converts those, and runs the checks of test/Guests with the modules that come out.
# CHECKOUT: a folder of this project that has test/Guests, else this one. Needs what test/Guests/run.sh needs, and node.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; core="$here/../.."; guests="${1:-$core}/test/Guests"
[ -d "$guests" ] || { echo "guests: there is no $guests"; exit 2; }
# A folder of its own: the newest one can be that of the same test beside this one, in the middle of its work.
cache="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}"; mkdir -p "$cache"; from="$(mktemp -d "$cache/guests.XXXX")/"; OUT="$from" "$guests/run.sh" > /dev/null; out="$(mktemp -d "$cache/guests-converted.XXXX")"; cp -r "$from". "$out"
"$core/plugins/components/join/build.sh" "$out/join.wasm"
for one in rust c; do
  # The guests give their functions as C does, and a component gives only what its world says. A name in WIT has no underscore.
  wasm-tools strip --delete component-type "$from$one.wasm" -o "$out/bare.wasm"; wasm-tools print "$out/bare.wasm" | sed 's/(export "wait_bad"/(export "wait-bad"/' > "$out/bare.wat"
  python3 - "$guests/expected/kinds.wit" "$out/bare.wat" > "$out/$one.wit" <<'P'
import re, sys
wit, wat = open(sys.argv[1]).read(), open(sys.argv[2]).read()
def given(name):
    type_ = re.search(r"\n  \(func \(;" + re.search(r'\(export "' + name + r'" \(func (\d+)\)\)', wat)[1] + r";\)[^\n]*", wat)[0]
    return f"    export {name}: func({'n: s32' if 'param' in type_ else ''}){' -> f64' if 'result f64' in type_ else ' -> s32' if 'result' in type_ else ''};\n"
end = wit.index("}", wit.index("world guest {"))
# The functions of the world that this guest has, and an interface that it offers.
names = [n for n in ("values", "members", "objects", "now", "wait", "wait-bad", "broken", "nothing", "forget", "reads", "leaks", "ask", "later", "numbers", "texts", "things") if f'(export "{n}" ' in wat]
echo = open(sys.argv[1].replace("kinds.wit", "echo.wit")).read() if "guest:echo/echo#" in wat else ""
print(wit[:end] + "".join(map(given, names)) + ("    export guest:echo/echo;\n" if echo else "") + wit[end:])
if echo:
    package, rest = echo[echo.index("package guest:echo"):].split(";", 1); print(package, "{", re.sub(r"\nworld .*?\n}", "", rest, flags=re.S), "}")
P
  wasm-tools component embed "$out/$one.wit" -w guest "$out/bare.wat" -o "$out/with.wasm"; wasm-tools component new "$out/with.wasm" -o "$out/$one.component"
  node "$core/plugins/components/join/join.mjs" --known "$out/join.wasm" "$out/$one.component" "$out/back.wasm"; wasm-tools print "$out/back.wasm" 2> /dev/null | sed 's/(export "wait-bad"/(export "wait_bad"/' > "$out/back.wat"
  wasm-tools parse "$out/back.wat" -o "$out/$one.wasm"; echo "$one: the plain module $(stat -c %s "$from$one.wasm") bytes, the component $(stat -c %s "$out/$one.component"), converted $(stat -c %s "$out/back.wasm")"
done
# The interfaces of the game go with a converted module, so that a class with [Guest] sees when its structs have changed: the plugins of shapes.sh, those that import something and say what.
converted=0
for one in "$out"/shapes/*.wasm; do
  case "$one" in *-offers* | *-unsaid*) continue ;; esac
  wasm-tools component new "$one" -o "$out/shape.component"; node "$core/plugins/components/join/join.mjs" --known "$out/join.wasm" "$out/shape.component" "$one"
  grep -q "component-type" "$one" || { echo "WRONG ${one##*/}: the converted module does not say which structs it was made with"; exit 1; }
  converted=$((converted + 1))
done
echo "$converted plugins with other structs, converted"
dotnet "$out/program/guests.dll" "$out"
