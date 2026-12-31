#!/usr/bin/env bash
# jumps.sh NAME=FOLDER...: what the main loop (Store.Run) runs on ARM64: instructions, and how often the next one is not the one behind it, which is a jump that is taken, or a call. As ../2026-12-26-is-our-fast-form-right/count.sh, with that second number. FOLDER: a checkout of this project. In brackets: against the first one. OPT: -O3 or -Os. ONLY: a pattern of the programs to count.
set -euo pipefail
here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"; . "$here/../../../bench/common.sh"; "$bench/unity.sh"; "$bench/arm64.sh"; modules="$("$here/../2026-12-26-is-our-fast-form-right/modules.sh")"
export ARCH=arm64 OPT="${OPT:--O3}"; [ $# -gt 0 ] || set -- "now=$project"
qemu=(setarch -R "$BENCH/arm64/usr/bin/qemu-aarch64" -L "$BENCH/arm64/usr/aarch64-linux-gnu"); counts="$(mktemp -d "$BENCH/counts.XXXX")"
cat > "$counts/Main.cs" <<'C'
using System;
using System.IO;
using PocketWasm;
static class Program
{
    static int Main(string[] a)
    {
        Work.File_ = name => File.ReadAllBytes(Path.Combine(a[0], name));
        if (a[1] == "C") { Console.WriteLine(new Instance(Work.Read("plain"), new Imports { MissingFunctionsTrap = true }).Call(a[2], int.Parse(a[3]))); return 0; }
        foreach (Step s in Work.All()) if (s.Group == a[1] && s.Name.Replace(' ', '-') == a[2]) Console.WriteLine(s.Ready()());
        return 0;
    }
}
C
traced() { # APP TO ARGUMENTS...
  local app="$1" to="$2" at size base ranges starts n=0 jumps=0; shift 2
  read -r at size <<< "$(llvm-nm -S "$app/app" | awk '/ Store_Run_/ { print $1, $2; exit }')"
  # qemu puts the program at one of several places. The right one is where the first instruction that is traced is the first one of the function.
  for _ in $(seq 20); do
    (cd "$app" && "${qemu[@]}" -d page -D "$to.log" ./app "$modules" C fib 2 > /dev/null) || true
    base="$(awk '/^[0-9a-f]+-.*r--/ { print; exit }' "$to.log" | cut -d- -f1)"
    ranges="$(for d in -0x8200000 0 0x8200000; do printf '0x%x+0x%x,' $((0x$base + d + 0x$at)) $((0x$size)); done)"
    starts="$(for d in -0x8200000 0 0x8200000; do printf '%x ' $((0x$base + d + 0x$at)); done)"
    mkfifo "$to.pipe"; STARTS="$starts" perl -ne 'if (m{^Trace [^/]*/([0-9a-f]+)/}) { my $p = hex $1; if (!$n) { $right = grep { hex($_) == $p } split / /, $ENV{STARTS} } $n++; $j++ if $p != $q + 4; $q = $p } END { print $right ? $n : 0, " ", $j + 0, "\n" }' < "$to.pipe" > "$to.count" & local counter=$!
    (cd "$app" && "${qemu[@]}" -one-insn-per-tb -d exec,nochain -dfilter "${ranges%,}" -D "$to.pipe" ./app "$modules" "$@" > "$to.said"); wait $counter || true
    rm "$to.pipe"; read -r n jumps < "$to.count"; [ "$n" = 0 ] || break
  done
  [ "$n" != 0 ] || echo "NOT COUNTED: $*" >&2; echo "$n" > "$to"; echo "$jumps" > "$to.jumps"
}
names=(); apps=()
for one in "$@"; do
  dll="$(mktemp -d "$BENCH/build/dll.XXXX")"; (project="$(cd "${one#*=}" && pwd)"; library "$dll" "${TICKS:-}")
  printf '%s\n' "$counts/Main.cs" "$bench/programs/Work.cs" "$project"/tools/scripts/csharp/{Script,JzScript,Utf8}.cs > "$dll/files.rsp"
  names+=("${one%%=*}"); apps+=("$(KEEP=1 il2cpp "work-${one%%=*}" "$dll" "@$dll/files.rsp" Minimal)")
done
programs=("C loop 6000" "C fib 14" "C sort 150" "C planets 50" "QuickJS small-script" "Lua small-script" "Event offer" "Event hunt")
[ -z "${ONLY:-}" ] || { mapfile -t programs < <(printf '%s\n' "${programs[@]}" | grep -E "$ONLY"); }
for i in "${!apps[@]}"; do for k in "${!programs[@]}"; do
  while [ "$(jobs -r | wc -l)" -ge "$(nproc)" ]; do sleep 0.1; done
  # shellcheck disable=SC2086 # the words of a program
  traced "${apps[$i]}" "$counts/$i-$k" ${programs[$k]} &
done; done; wait
for what in "" .jumps; do
  echo "| $([ -z "$what" ] && echo "ARM64 instructions" || echo "jumps that are taken") | $(printf '%s | ' "${names[@]}")"; echo "|---|$(printf -- '---:|%.0s' "${names[@]}")"
  for k in "${!programs[@]}"; do
    line="| ${programs[$k]} |"; first="$(cat "$counts/0-$k$what")"
    for i in "${!apps[@]}"; do n="$(cat "$counts/$i-$k$what")"; line+=" $n ($(awk "BEGIN { printf \"%.2f\", $n / $first }")) |"; cmp -s "$counts/0-$k.said" "$counts/$i-$k.said" || line+=" ANOTHER RESULT"; done
    echo "$line"
  done; echo
done
