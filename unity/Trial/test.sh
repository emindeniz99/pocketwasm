#!/usr/bin/env bash
# test.sh [il2cpp]: the part known-faults of the trial on .NET, with StandIn.cs in the place of Unity. First with known.txt as it is, where all has to be right. Then with lines that are wrong in each of the ways, and each has to be found: a fault that is gone, one that is new, a check without a line, a line without a check, and the versions. A minute, and nothing of Unity. KEEP=1: the folder with the reports stays.
# il2cpp: only the part itself, as a program of Unity's il2cpp for Linux, whose class library is the one of phones. It prints the report. It needs what bench/README.md says, and two minutes.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; out="$(mktemp -d)"; trap '[ -n "${KEEP:-}" ] || rm -rf "$out"' EXIT; code=0
if [ "${1:-}" = il2cpp ]; then
  . "$here/../../bench/common.sh"; "$bench/unity.sh" >&2; ticks="$(python3 "$project/unity/parts.py" tiny)"; dll="$(mktemp -d "$BENCH/build/dll.XXXX")"; library "$dll" "$ticks"
  { echo "-define:$ticks;WASM_TRIAL;TRIAL"; echo "-main:StandIn"; printf '%s\n' "$here"/{StandIn,Trial,Later,Faults}.cs "$project"/unity/Check/UnityStub.cs "$project"/unity/Components/*.cs "$project"/test/Later/*.cs "$project"/tools/scripts/csharp/{Script,JzScript,Utf8}.cs | grep -v -e /Tooltip.cs; } > "$dll/app.rsp"
  app=("$(il2cpp faults "$dll" "@$dll/app.rsp" Experimental | tail -1)/app"); rm -rf "$dll"
else
  dotnet build "$here/StandIn.csproj" -c Release -v q -nologo -clp:NoSummary -o "$out/app" > "$out/build.txt" || { grep -m 10 error "$out/build.txt"; exit 1; }
  app=(dotnet "$out/app/StandIn.dll")
fi
mkdir "$out/work"; "$here/certificate.sh" "$out/work"
# The first one runs alone, for it looks at times. The others say only what becomes of a line, so they run beside each other, each in a folder of its own.
run() { # CASE KNOWN [NAME=VALUE...]
  local at="$out/$1"; mkdir -p "$at/project/Assets/StreamingAssets"
  KNOWN="$2" python3 "$here/files.py" faults "$out/work" test "$at/project"
  (cd "$at" && env "${@:3}" timeout 120 "${app[@]}" "$at/project" > log.txt 2>&1) &
}
# has CASE WHAT PATTERN: whether its report has such a line.
has() { local r="$out/$1/persistent/trial/report.txt"; if grep -qE -- "$3" "$r" 2> /dev/null; then echo "right: $2"; else echo "WRONG: $2"; grep -hE "fault|END|rror" "$r" "$out/$1/log.txt" | head -40; code=1; fi; }
known="$here/known.txt"
# with CASE SED...: known.txt with a change.
with() { sed "${@:2}" "$known" > "$out/$1.txt"; }

run same "$known"; wait
if [ "${1:-}" = il2cpp ]; then cat "$out/same/persistent/trial/report.txt" || cat "$out/same/log.txt"; has same "known.txt holds with il2cpp" '^END: 1 parts right, 0 wrong'; exit $code; fi
place=.NET; [ "$(uname)" != Darwin ] || place=macOS
with gone "s/^zeros | .*/zeros | $place/"; run gone "$out/gone.txt"
with new 's/^header-empty | .*/header-empty | Android/'; run new "$out/new.txt"
with lines '/^round | /d'; echo "nobody-looks | Android" >> "$out/lines.txt"; run lines "$out/lines.txt"
with words "s/^round | .*/round | $place form 6000.3/"; run words "$out/words.txt"
# On a phone that is none: header-empty is there, so the places and versions alone decide.
phones=()
phone() { local n="phone${#phones[@]}"; phones+=("$n|$1|$3"); with $n "s/^header-empty | .*/header-empty | $2/"; run $n "$out/$n.txt" STANDIN_UNITY="$4" STANDIN_SYSTEM="$5"; } # WHAT PLACES WORD UNITY SYSTEM
phone "the whole line of a version" "iOS to 6000.4" "as known" 6000.4.9f1 "iPadOS 27.2.1"
phone "behind its end" "iOS to 6000.4" NEWS 6000.5.0f1 "iPadOS 27.2.1"
phone "before its beginning" "iOS from 6000.3" NEWS 6000.0.85f2 "iPadOS 27.2.1"
phone "from a beta on" "iOS from 7000.0.0b2" "as known" 7000.0.0f1 "iOS 27.2.1"
phone "not in the beta before" "iOS from 7000.0.0b2" NEWS 7000.0.0b1 "iOS 27.2.1"
phone "one of several" "Android, iOS from 2021.3 to 2021.3, iOS from 6000.7.1f1" "as known" 6000.7.2f1 "iOS 27.2.1"
phone "another system" "Android" NEWS 6000.7.2f1 "iOS 27.2.1"
phone "until a version of the system" "iOS to 27" "as known" 6000.7.2f1 "iPadOS 27.2.1"
phone "behind it" "iOS to 27" NEWS 6000.7.2f1 "iOS 28.0"
phone "Android's words" "Android from 14 to 14" "as known" 6000.7.2f1 "Android OS 14 \/ API-34"
wait

has same "known.txt holds on .NET" '^END: 1 parts right, 0 wrong'
lines=$(grep -E '^[a-z0-9-]+ \| ' "$known" | grep -vc '| by hand')
has same "each of its $lines lines was looked for" "^known faults: ([0-9]+) there, ([0-9]+) gone, 0 news"
[ "$(grep -cE '^fault .*: (there|gone), as known' "$out/same/persistent/trial/report.txt")" = "$lines" ] || { echo "WRONG: one said nothing"; code=1; }
has gone "a fault that is gone is news" '^WRONG fault zeros: gone, NEWS: known.txt expects it here'; has gone "and the part is wrong" '^END: 0 parts right, 1 wrong'
has new "a fault that came is news" '^WRONG fault header-empty: there, NEWS: known.txt expects it elsewhere alone'; has new "and the part is wrong" '^END: 0 parts right, 1 wrong'
has lines "a check without a line" '^WRONG fault round: known.txt has no line'; has lines "a line without a check" '^WRONG fault nobody-looks: Faults.cs has no check'
has words "a word that is none" 'neither from nor to'
for one in "${phones[@]}"; do IFS='|' read -r n what word <<< "$one"; has "$n" "$what" "header-empty: there, $word"; done
exit $code
