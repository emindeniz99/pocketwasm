#!/usr/bin/env bash
# run.sh FOLDER: the same Lua in the engines that a Unity game can take, as IL2CPP code on one core: MoonSharp in C#, the original and the fork, and the Lua in C that xLua brings. FOLDER: checkouts of moonsharp, of its fork as moonsharp-fork, and of xLua in folders of these names, and lua-5.5.1 from lua.org; or some of them.
# ONLY: a part of the names. TIMES: 3. WEB=wasm with ONLY=moonsharp: in Chromium, as a game for WebGL, after bench/web.sh. NET=1: MoonSharp on .NET, which counts its garbage. The Lua of plugins/guests: ../run.sh.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; . "$here/../../../../../bench/common.sh"; "$bench/unity.sh"; export OPT="${OPT:--O3}"; from="$(cd "$1" && pwd)"; work="$(mktemp -d "$BENCH/luas.XXXX")"
want() { [[ "$1" == *"${ONLY:-}"* ]]; }
times() { for _ in $(seq "${TIMES:-3}"); do taskset -c "$(($(nproc) - 1))" "$@"; done; }
native() { # NAME FOLDER OF THE SOURCE, more for clang
  want "$1" || return 0; local name="$1" lua="$2"; shift 2; mkdir "$work/$name"
  # The build of xLua makes this file from a pattern.
  [ ! -f "$lua/luaconf.h.in" ] || sed -E 's/^#cmakedefine (LUA_IDSIZE).*/#define \1 120/; s/^#cmakedefine.*//' "$lua/luaconf.h.in" > "$work/$name/luaconf.h"
  clang -O2 -fPIC -shared -w -fvisibility=hidden -DLUA_USE_LINUX "-I$lua" "-I$work/$name" "$here/shim.c" "$@" -lm -ldl -o "$work/$name/liblua.so"
  LD_LIBRARY_PATH="$work/$name" times "$app/app" "$name" "$here/../games.lua"
}
files() { find "$1" -name '*.c' -not -name lua.c -not -name luac.c -not -name onelua.c -not -name ltests.c; }
# moonsharp CHECKOUT: its sources, without the lines for Unity's own classes, which this program does not have: the fork reads scripts from Resources there.
moonsharp() {
  local to="$work/src-$(basename "$1")"; mkdir "$to"; cp -r "$1/src/MoonSharp.Interpreter/." "$to/"; [ ! -d "$to/_Projects" ] || mv "$to/_Projects" "$work/projects-$(basename "$1")"
  python3 -I -c 'import pathlib, sys
for f in pathlib.Path(sys.argv[1]).rglob("*.cs"): f.write_text("#undef UNITY_5_3_OR_NEWER\n" + f.read_text(encoding="utf-8-sig"), encoding="utf-8")' "$to"; sources "$to"
}
mkdir "$work/none"
if want native; then
  app="$(il2cpp luas "$work/none" "$here/Luas.cs" Minimal)"
  # shellcheck disable=SC2046 # one argument per file
  for version in 5.3.5 5.4.1; do [ ! -d "$from/xLua" ] || native "native-xlua-$version" "$from/xLua/build/lua-$version/src" $(files "$from/xLua/build/lua-$version/src"); done
  # shellcheck disable=SC2046
  [ ! -d "$from/lua-5.5.1" ] || native native-5.5.1 "$from/lua-5.5.1/src" $(files "$from/lua-5.5.1/src")
  jit="$from/xLua/build/luajit-2.1.0b3/src"
  if [ -d "$jit" ]; then
    [ -f "$jit/libluajit.a" ] || make -s -C "$jit" CFLAGS=-fPIC BUILDMODE=static > "$work/jit.txt" 2>&1
    native native-luajit "$jit" -Wl,--whole-archive "$jit/libluajit.a" -Wl,--no-whole-archive; native native-luajit-nojit "$jit" -Wl,--whole-archive "$jit/libluajit.a" -Wl,--no-whole-archive
  fi
fi
for one in "$from"/moonsharp*; do
  name="$(basename "$one")"; want "$name" || continue; dlls="$work/dll-$name"; mkdir "$dlls"
  # shellcheck disable=SC2046
  csc "$dlls" -target:library "-out:$dlls/MoonSharp.dll" $(moonsharp "$one") > "$work/$name.txt" || { head -5 "$work/$name.txt"; exit 1; }
  # github.com/emindeniz99/moonsharp writes the code for a class with a generator.
  define=MOONSHARP more=""; if [ "$name" = moonsharp-fork ]; then define="MOONSHARP;FORK"; dotnet build "$one/src/MoonSharp.SourceGenerator" -c Release -v q -nologo -clp:NoSummary -o "$work/generator" > "$work/$name.txt" || { grep -m 5 error "$work/$name.txt"; exit 1; }; more="$work/generator/MoonSharp.SourceGenerator.dll"; fi
  if [ -n "${NET:-}" ]; then
    mkdir "$work/net-$name"; cp "$here/Luas.cs" "$work/net-$name/"; printf '<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><DefineConstants>%s</DefineConstants></PropertyGroup><ItemGroup><Reference Include="%s" />%s</ItemGroup></Project>' "${define/;/%3B}" "$dlls/MoonSharp.dll" "${more:+<Analyzer Include=\"$more\" />}" > "$work/net-$name/luas.csproj"
    dotnet build "$work/net-$name" -c Release -v q -nologo -clp:NoSummary -o "$work/net-$name/out" > "$work/$name.txt" || { grep -m 5 error "$work/$name.txt"; exit 1; }; TIMES=1 times dotnet "$work/net-$name/out/luas.dll" "$name" "$here/../games.lua"; continue
  fi
  printf -- '-define:%s\n%s\n' "$define" "$here/Luas.cs" > "$work/$name.rsp"; [ -z "$more" ] || echo "-analyzer:$more" >> "$work/$name.rsp"; app="$(il2cpp "luas-$name" "$dlls" "@$work/$name.rsp" Minimal)"; if [ -n "${WEB:-}" ]; then for _ in $(seq "${TIMES:-3}"); do node "$bench/web.mjs" "$app" --files "$(cd "$here/.." && pwd)" -- "$name" "$(cd "$here/.." && pwd)/games.lua"; done; else times "$app/app" "$name" "$here/../games.lua"; fi
done
