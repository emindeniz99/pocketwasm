#!/usr/bin/env bash
# build.sh NAME [DEFINES] [PROJECT]: a game with the package as Tiny, for ARM64 with -Os, at Minimal and High, kept in $BENCH/tiny/NAME for the other scripts of this folder. NAME none: the game without the engine, which the others need first.
# DEFINES: more symbols, such as "WASM_NO_PAUSE;WASM_NO_STACKS". FULL=1: Full in the place of Tiny, with "WASM_GUESTS;WASM_SIGNATURES" for plugins and scripts of the game. PROJECT: another checkout. A minute and a half each. Prints what it adds, zipped; read that to 3 KB, and take gauge.py for small steps.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; . "${3:-$here/../../../..}/bench/common.sh"; "$bench/unity.sh"; ARCH=arm64 "$bench/arm64.sh"
export OPT=-Os ARCH=arm64 KEEP=1; name="$1"; work="$BENCH/tiny/$name"; [ ! -e "$work" ] || { echo "$work is there: take another name" >&2; exit 2; }
mkdir -p "$work/engine"; "$project/unity/stage.sh" "$work/package" > /dev/null
for one in CoreModule SharedInternalsModule UnityWebRequestModule; do cp "$UNITY/PlaybackEngines/LinuxStandaloneSupport/Variations/il2cpp/Managed/UnityEngine.$one.dll" "$work/engine/"; done
if [ "$name" = none ]; then echo "-define:NONE" > "$work/a.rsp"; else
  ticks="WASM_SECOND_SWITCH"; [ -n "${FULL:-}" ] || ticks+=";$(PYTHONPATH="$project/tools" python3 -c 'import sizes; print(";".join(p["Symbol"] for p in sizes.parts() if p["Symbol"].startswith("WASM_NO_") and not p["InTiny"] and not p["IsExtra"]))')"
  ticks+="${2:+;$2}"
  ONLY=package TICKS="$ticks" KINDS=player "$project/unity/unity-csc.sh" "$UNITY" "$work/package" "$work/csc" > "$work/log" || { tail -20 "$work/log" >&2; exit 1; }
  cp "$work"/csc/player/PocketWasm*.dll "$work/engine/"; echo "-define:WASM;$ticks" > "$work/a.rsp"
  [[ "$ticks" != *WASM_GUESTS* ]] || echo "-analyzer:$work/package/Runtime/Analyzers/PocketWasm.Guests.Generator.dll" >> "$work/a.rsp"
fi
echo "$project/unity/Size/Program.cs" >> "$work/a.rsp"
for level in Minimal Experimental; do # Experimental is the linker's name of High
  out="$(DOTNET_TieredCompilation=0 il2cpp "tiny-$name" "$work/engine" "@$work/a.rsp" $level)"; read -r _ _ a b <<< "$(size_of "$out")"; echo "$out" > "$work/$level.txt"; echo $((a + b)) > "$work/$level.bytes"
  [ "$name" = none ] || echo "$name $level: $((a + b - $(cat "$BENCH/tiny/none/$level.bytes")))"
done
