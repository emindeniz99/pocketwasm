# shellcheck shell=bash
# pool.sh, for check.sh, il2cpp.sh and mono.sh: runs many tests, as many at a time as there are cores. SLOTS: another number. More of them together make each slower, and tests with a clock wrong.
# start NAME COMMAND...: puts it into the list. AFTER=NAME: not before that one is over, because it takes what that one makes. AFTER=all: when nothing else runs, because it looks at the clock.
# go: runs the list. What took longest the last time comes first, so nothing long is left at the end. code is 1 then when one failed. Each has a folder of its own for what .NET builds: Directory.Build.props.
# out: the folder for what they say. whole=1: prints all of it, and not only the last line.
cache="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}"; mkdir -p "$cache/seconds"; code=0
declare -A jobs=() after=() pids=(); all=()
start() { local name="$1"; shift; jobs[$name]="$(printf '%q ' "$@")"; after[$name]="${AFTER:-}"; all+=("$name"); }
ends() { # NAME CODE
  local name="$1" took; unset "pids[$name]"; over+=" $name "; took="$(awk '{ printf "%d s, %d of work", $1, $2 + $3 }' "$cache/seconds/$name")"; [ "$2" = 0 ] || code=1
  if [ -n "${whole:-}" ]; then echo "== $name, $took$([ "$2" = 0 ] || echo ": FAILED")"; cat "$out/$name"
  elif [ "$2" = 0 ]; then echo "ok     $name, $took: $(grep -v "^/" "$out/$name" | tail -1 || true)"; else echo "FAILED $name:"; grep -m 5 "WRONG" "$out/$name" || true; tail -5 "$out/$name"; fi; }
go() {
  local name pid ended slots="${SLOTS:-$(getconf _NPROCESSORS_ONLN)}" waiting over="" TIMEFORMAT='%0R %0U %0S'
  waiting="$(for name in "${all[@]}"; do [ "${after[$name]}" = all ] && echo "-1 $name" || echo "$(head -1 "$cache/seconds/$name" 2> /dev/null || echo 60) $name"; done | sort -srn | awk '{ print $NF }')"
  while [ -n "$waiting" ] || [ ${#pids[@]} -gt 0 ]; do
    for name in $waiting; do
      [ ${#pids[@]} -lt "$slots" ] || break
      if [ "${after[$name]}" = all ]; then [ ${#pids[@]} = 0 ] && [ "${waiting%%$'\n'*}" = "$name" ] || continue
      elif [ -n "${after[$name]}" ] && [ -n "${jobs[${after[$name]}]:-}" ] && [[ "$over" != *" ${after[$name]} "* ]]; then continue; fi
      waiting="$(grep -vx "$name" <<< "$waiting")" || true
      # Not with || behind it: a function would go on after a command that failed.
      { time { (export WASM_OBJ="$cache/obj/$name"; eval "${jobs[$name]}") > "$out/$name" 2>&1; }; exit $?; } 2> "$cache/seconds/$name" & pids[$name]=$!
    done
    ended=0; wait -n -p pid "${pids[@]}" || ended=$?
    for name in "${!pids[@]}"; do [ "${pids[$name]}" != "$pid" ] || ends "$name" "$ended"; done
  done; }
