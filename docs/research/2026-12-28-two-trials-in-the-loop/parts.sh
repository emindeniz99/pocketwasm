#!/usr/bin/env bash
# parts.sh APP LEAST MOST ARGUMENTS...: the ARM64 instructions of Store.Run that run between LEAST and MOST times for each call, with that number. APP: a folder build/work-NAME-... that ../2026-12-27-a-second-switch-from-csharp/jumps.sh made. ARGUMENTS: a program, such as: Lua small-script
set -euo pipefail
here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"; . "$here/../../../bench/common.sh"; app="$1"; least="$2"; most="$3"; shift 3
out="$(mktemp -d "$BENCH/parts.XXXX")"; qemu=(setarch -R "$BENCH/arm64/usr/bin/qemu-aarch64" -L "$BENCH/arm64/usr/aarch64-linux-gnu")
read -r at size <<< "$(llvm-nm -S "$app/app" | awk '/ Store_Run_/ { print $1, $2; exit }')"
llvm-objdump -d --no-show-raw-insn --start-address="0x$at" --stop-address="$((0x$at + 0x$size))" "$app/app" > "$out/code"
(cd "$app" && "${qemu[@]}" -d page -D "$out/pages" ./app "$BENCH/modules" C fib 2 > /dev/null); base="$(awk '/^[0-9a-f]+-.*r--/ { print; exit }' "$out/pages" | cut -d- -f1)"
# qemu puts the program at one of several places: the right one is where the first instruction of the function runs.
for d in 0 -0x8200000 0x8200000; do
  start=$((0x$base + d + 0x$at)); mkfifo "$out/pipe"
  perl -ne 'if (m{^Trace [^/]*/([0-9a-f]+)/}) { $h{$1}++ } END { print "$_ $h{$_}\n" for keys %h }' < "$out/pipe" > "$out/hits" &
  (cd "$app" && "${qemu[@]}" -one-insn-per-tb -d exec,nochain -dfilter "$(printf '0x%x+0x%x' "$start" $((0x$size)))" -D "$out/pipe" ./app "$BENCH/modules" "$@" > /dev/null); wait; rm "$out/pipe"
  ! grep -q "^$(printf '%016x' "$start") " "$out/hits" || break
done
python3 -I - "$out" "$start" "$least" "$most" <<'P'
import re, sys
out, start, least, most = sys.argv[1], int(sys.argv[2]), float(sys.argv[3]), float(sys.argv[4])
code = [(int(m[1], 16), re.sub("<.*", "", m[2])) for l in open(out + "/code") if (m := re.match(r"\s*([0-9a-f]+):\s+(.*)", l))]
hits = {int(a, 16): int(n) for a, n in (l.split() for l in open(out + "/hits"))}
code = [(a, t, hits.get(a - code[0][0] + start, 0)) for a, t in code]
# A call compares with Store.unclean, and nothing else reads it.
calls = max(n for a, t, n in code if "[x19, #0x188]" in t)
print(f"{sum(n for a, t, n in code) / calls:.0f} instructions and {sum(n for a, t, n in code if t.startswith('br')) / calls:.0f} cells for each of {calls} calls")
for a, t, n in code:
    if least <= n / calls <= most:
        print(f"{n / calls:5.2f}  {a:x}  " + t.replace("\t", " "))
P
