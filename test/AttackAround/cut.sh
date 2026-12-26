#!/usr/bin/env bash
# [PARTS="files torn host"] cut.sh FOLDER [SEED]: ends real programs at every single call that changes the disk, half a write included, and once more after they went on. FOLDER is what build.sh prints. Then the same with a device that has no room from that call on.
# files: the files of a program, 47 things done with them. torn: 300 files and an index whose first block ends like a whole file, because the program chose the times of one; each write of an index ends there. host: EventHost on UnityGame, one reward. Four at a time, about two minutes. Prints what was wrong and how often; the parts "files" and "host" of run.sh have the small tests of it.
set -uo pipefail; parts="${PARTS:-files torn host}"
here="$(cd "$(dirname "$0")" && pwd)"; export bin="$1" seed="${2:-1}"; export top="$(mktemp -d "$bin/cut.XXXX")" DOTNET_TieredPGO=0 DOTNET_EnableDiagnostics=0; clang -shared -fPIC -O1 -w "$here/cut.c" -o "$top/cut.so" -ldl
around="$bin/around/bin/around.dll"; export around
files() { # AT, SECOND or 0, FULL or nothing
  d="$top/files-$1-$2-${3:-}"; mkdir -p "$d/files"; export CUT_FOLDER="$d/files/"
  if [ -n "${3:-}" ]; then LD_PRELOAD="$top/cut.so" CUT_FULL=1 CUT_AT="$1" dotnet "$around" filework "$bin/modules" "$d/files" "$seed" > "$d/out" 2>&1 || echo "with no room from $1 on: $(grep -m1 . "$d/out")"
  else
    LD_PRELOAD="$top/cut.so" CUT_AT="$1" dotnet "$around" filework "$bin/modules" "$d/files" "$seed" > /dev/null 2>&1
    if [ "$2" != 0 ]; then echo cut >> "$d/said"; LD_PRELOAD="$top/cut.so" CUT_AT="$2" dotnet "$around" filework "$bin/modules" "$d/files" "$seed" > /dev/null 2>&1; fi
  fi
  said="$(dotnet "$around" filecheck "$bin/modules" "$d/files" "$seed" 2>&1)" || echo "$1 $2 ${3:-}: $said"
}
torn() { # AT: the disk has the first block of the write, or nothing of another call
  d="$top/torn-$1"; mkdir "$d"; cp -r "$top/first/files" "$d/files"; CUT_FOLDER="$d/files/" CUT_BLOCKS=1 CUT_AT="$1" LD_PRELOAD="$top/cut.so" dotnet "$around" tornwork "$bin/modules" "$d/files" > /dev/null 2>&1
  said="$(dotnet "$around" torncheck "$bin/modules" "$d/files" 2>&1)" || echo "torn at $1: $said"
}
host() { # the call of the second reward, that of the third, 1: a write that is cut writes nothing
  d="$top/host-$1-$2-${3:-}"; [ -z "${3:-}" ] || export CUT_NONE=1; mkdir "$d"; want=1; [ "$1" = 0 ] || want=3; export CUT_FOLDER="$d/events/"; run() { dotnet "$bin/host/bin/host.dll" reward "$bin/host" "$d" "$@" > /dev/null 2>&1; }
  if [ "$1" = 0 ]; then CUT_AT=$2 LD_PRELOAD="$top/cut.so" run chest; run chest; run chest; else run chest; CUT_AT=$1 LD_PRELOAD="$top/cut.so" run bag; CUT_AT=$2 LD_PRELOAD="$top/cut.so" run cup; run chest bag cup; fi
  # Each reward has its own giving, so one that came twice is a line more, and one that is lost a line less.
  got=$(sort -u "$d/bag" | grep -c .); [ "$got" = "$want" ] && [ "$(grep -c . "$d/bag")" = "$want" ] || echo "ended at $1 and $2${3:+, before the first byte}: $want rewards, and the player has $(tr '\n' ' ' < "$d/bag")"
}
export -f files torn host
if [[ "$parts" == *files* && -f "$bin/modules/files.wasm" ]]; then
  mkdir -p "$top/all/files"; LD_PRELOAD="$top/cut.so" CUT_FOLDER="$top/all/files/" CUT_LOG="$top/all/log" dotnet "$around" filework "$bin/modules" "$top/all/files" "$seed"; calls=$(grep -c . "$top/all/log")
  echo "== files: $calls calls"; { for ((n = 1; n <= calls; n++)); do echo "files $n 0"; echo "files $n 0 full"; [ $((n % 3)) != 0 ] || echo "files $n $((n * 7 % 40 + 1))"; done; } | xargs -P 4 -I{} bash -c "{} 2> /dev/null" > "$top/files.txt"
  sort -V "$top/files.txt" | head -30 | cut -c1-600; echo "files: $(grep -c . "$top/files.txt") of $((calls * 2 + calls / 3)) wrong"
fi
if [[ "$parts" == *torn* && -f "$bin/modules/files.wasm" ]]; then
  # The first run makes the files, the second is measured, each other one is cut.
  mkdir -p "$top/first/files" "$top/second"; dotnet "$around" tornwork "$bin/modules" "$top/first/files"; cp -r "$top/first/files" "$top/second/files"; LD_PRELOAD="$top/cut.so" CUT_FOLDER="$top/second/files/" CUT_LOG="$top/second/log" dotnet "$around" tornwork "$bin/modules" "$top/second/files"; calls=$(grep -c . "$top/second/log")
  seq "$calls" | xargs -P 4 -I{} bash -c "torn {} 2> /dev/null" > "$top/torn.txt"; sort -V "$top/torn.txt" | head -10; echo "torn: $(grep -c . "$top/torn.txt") of $calls wrong"
fi
if [[ "$parts" == *host* && -d "$bin/host/bin" ]]; then
  # The first reward changes the disk 24 times, each other one 20 times, and one that has to finish the one before 30 times.
  { for ((n = 1; n <= 24; n++)); do echo "host 0 $n"; echo "host 0 $n 1"; done; for ((n = 1; n <= 20; n++)); do echo "host 20 $n 1"; for ((m = n % 4 + 1; m <= 30; m += 4)); do echo "host $n $m"; done; done; } > "$top/hosts"; xargs -P 4 -I{} bash -c "{} 2> /dev/null" < "$top/hosts" > "$top/host.txt"
  sort -V "$top/host.txt" | head -20; echo "host: $(grep -c . "$top/host.txt") of $(grep -c . "$top/hosts") wrong"
fi
