#!/usr/bin/env bash
# size.sh FOLDER: what MoonSharp, xLua and this core with plugins/guests add to a game for ARM64 with -Os, machine code and metadata, zipped. FOLDER: as for run.sh. For xLua its Lua in C and its C# without the wrappers that it generates for a game's classes, which come on top.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; . "$here/../../../../../bench/common.sh"; "$bench/unity.sh"; "$bench/arm64.sh"; export OPT=-Os ARCH=arm64; from="$(cd "$1" && pwd)"; work="$(mktemp -d "$BENCH/luas-size.XXXX")"
more() { # NAME LEVEL [NAME of the game without it]
  paste -d' ' <(size_of "$(il2cpp "luas-size-$1" "$work/$1" "$(main "$1")" "$2")") <(size_of "$(il2cpp luas-size-none "$work/${3:-none}" "$work/none.cs" "$2")") | awk -v n="$1, $2" '{ printf "%s: %d KB, %d zipped\n", n, ($1 - $5 + $2 - $6) / 1024, ($3 - $7 + $4 - $8) / 1024 }'
}
main() { if [ -f "$work/$1.rsp" ]; then echo "@$work/$1.rsp"; else echo "$work/$1.cs"; fi; }
# moonsharp CHECKOUT: its sources, without the lines for Unity's own classes, which this program does not have: the fork reads scripts from Resources there.
moonsharp() {
  local to="$work/src-$(basename "$1")"; mkdir "$to"; cp -r "$1/src/MoonSharp.Interpreter/." "$to/"; [ ! -d "$to/_Projects" ] || mv "$to/_Projects" "$work/projects-$(basename "$1")"
  python3 -I -c 'import pathlib, sys
for f in pathlib.Path(sys.argv[1]).rglob("*.cs"): f.write_text("#undef UNITY_5_3_OR_NEWER\n" + f.read_text(encoding="utf-8-sig"), encoding="utf-8")' "$to"; sources "$to"
}
mkdir "$work/none" "$work/moonsharp" "$work/xlua" "$work/engine" "$work/ours"; echo 'static class A { static void Main() { System.Console.WriteLine("a"); } }' > "$work/none.cs"
for one in moonsharp moonsharp-fork; do
  mkdir -p "$work/$one"
  # shellcheck disable=SC2046 # one argument per file
  csc "$work/$one" -target:library "-out:$work/$one/MoonSharp.dll" $(moonsharp "$from/$one") > "$work/log" || { head -5 "$work/log"; exit 1; }
  register="UserData.RegisterType<B>()"; [ $one = moonsharp ] || register="MoonSharp.Generated.GeneratedUserData.RegisterAll()"
  cat > "$work/$one.cs" <<CS
using MoonSharp.Interpreter;
[MoonSharpUserData] sealed class B { public int add(int a, int b) { return a + b; } }
static class A { static void Main() { $register; var s = new Script(CoreModules.Preset_SoftSandbox); s.Globals["b"] = UserData.Create(new B()); System.Console.WriteLine(s.DoString("return b.add(1, 2)")); } }
CS
  [ $one = moonsharp ] || { dotnet build "$from/$one/src/MoonSharp.SourceGenerator" -c Release -v q -nologo -clp:NoSummary -o "$work/generator" > "$work/log"; printf -- '-analyzer:%s\n%s\n' "$work/generator/MoonSharp.SourceGenerator.dll" "$work/$one.cs" > "$work/$one.rsp"; }
  for level in Minimal Experimental; do more $one $level; done
done
# Lua as a module needs exceptions and nothing else of the parts.
library "$work/ours" "WASM_GUESTS;WASM_NO_GUEST_PLUGINS;WASM_NO_GC;WASM_NO_SIMD;WASM_NO_RELAXED_SIMD;WASM_NO_TAIL_CALLS;WASM_NO_MEMORIES;WASM_NO_SERVICES;WASM_NO_JOIN;WASM_NO_STACKS;WASM_NO_PAUSE;WASM_NO_LOADER;WASM_NO_SAVED_START;WASM_NO_WASI"
cat > "$work/ours.cs" <<'CS'
using PocketWasm;
[Guest("b")] public sealed partial class B { public int Add(int a, int b) { return a + b; } }
static class A { static void Main(string[] a) { var s = new ScriptHost().Give(new B()); var i = new Instance(new Module(System.IO.File.ReadAllBytes(a[0])), s.AddTo(new Imports())); i.Call("_initialize"); s.First(i); System.Console.WriteLine(s.Run("return b.add(1, 2)")); } }
CS
{ echo "-define:WASM_GUESTS;WASM_NO_GUEST_PLUGINS"; generator; echo "$work/ours.cs"; } > "$work/ours.rsp"
for level in Minimal Experimental; do more ours $level; done
cp "$UNITY"/PlaybackEngines/LinuxStandaloneSupport/Variations/il2cpp/Managed/UnityEngine.{CoreModule,SharedInternalsModule}.dll "$work/engine/"; cp "$work"/engine/*.dll "$work/xlua/"
# shellcheck disable=SC2046
csc "$work/xlua" -target:library -unsafe+ "-out:$work/xlua/XLua.dll" $(sources "$from/xLua/Assets/XLua/Src" | grep -v /Editor/) > "$work/log" || { grep -m 8 error "$work/log"; exit 1; }
cat > "$work/xlua.cs" <<'CS'
static class A { static void Main() { var l = new XLua.LuaEnv(); l.DoString("x = 1"); System.Console.WriteLine(l.Global.Get<int>("x")); } }
CS
for level in Minimal Experimental; do more xlua $level engine; done
lua="$from/xLua/build/lua-5.3.5/src"; sed -E 's/^#cmakedefine (LUA_IDSIZE).*/#define \1 120/; s/^#cmakedefine.*//' "$lua/luaconf.h.in" > "$work/luaconf.h"
# shellcheck disable=SC2046
clang --target=aarch64-linux-gnu --sysroot="$BENCH/arm64" -isystem "$BENCH/arm64/usr/aarch64-linux-gnu/include" -Os -fPIC -w -DLUA_USE_LINUX "-I$work" "-I$lua" "-I$from/xLua/build" -c $(find "$lua" -name '*.c' -not -name lua.c -not -name luac.c) "$from/xLua/build/xlua.c" "$from/xLua/build/i64lib.c" --output-dir="$work" 2> "$work/log" || (cd "$work" && clang --target=aarch64-linux-gnu -isystem "$BENCH/arm64/usr/aarch64-linux-gnu/include" -Os -fPIC -w -DLUA_USE_LINUX "-I$work" "-I$lua" "-I$from/xLua/build" -c $(find "$lua" -name '*.c' -not -name lua.c -not -name luac.c) "$from/xLua/build/xlua.c" "$from/xLua/build/i64lib.c")
llvm-size -t "$work"/*.o | awk 'END { printf "xLua, Lua 5.3.5 in C: %d KB, ", ($1 + $2) / 1024 }'; (cd "$work" && ld.lld -r *.o -o all.o && llvm-strip --strip-unneeded all.o -o small.o && llvm-objcopy -O binary --only-section='.text*' --only-section='.rodata*' --only-section='.data*' --set-section-flags .text=alloc small.o flat.bin 2>/dev/null; gzip -9c small.o | wc -c | awk '{ printf "%d zipped as an object file\n", $1 / 1024 }')
