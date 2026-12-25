#!/usr/bin/env bash
# check.sh: all tests on .NET, side by side. Ends with 1 when one fails. Not here: test/il2cpp.sh and test/Faults/plant.py, which take longer.
set -uo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; out="$(mktemp -d "${TMPDIR:-/tmp}/check.XXXX")"
declare -A pids; all=()
start() { local name="$1"; shift; "$@" > "$out/$name" 2>&1 & pids[$name]=$!; all+=("$name"); }
# The builds share folders, so each kind of test builds once before the next starts.
wait_for() { local name="$1"; if wait "${pids[$name]}"; then echo "ok     $name: $(grep -v "^/" "$out/$name" | tail -1)"; else echo "FAILED $name:"; tail -5 "$out/$name"; code=1; fi; }
code=0
export TICKS="WASM_SIMD WASM_EXCEPTIONS WASM_TAIL_CALLS"
for part in "spec-2.0:$here/Spec/run.sh 2.0" "spec-own:$here/Spec/run.sh own" "use:env -u TICKS $here/Use/run.sh" "spec-core-only:env TICKS= $here/Spec/run.sh 2.0"; do start "${part%%:*}" ${part#*:}; wait_for "${part%%:*}"; done
start spec-3.0 "$here/Spec/run.sh" 3.0; start random "$here/Random/run.sh" 1000; wait_for spec-3.0; wait_for random
export TICKS="$TICKS WASM_RELAXED_SIMD WASM_FUNCTION_REFERENCES WASM_GC"
start spec-own-objects "$here/Spec/run.sh" own; wait_for spec-own-objects; start spec-3.0-objects "$here/Spec/run.sh" 3.0; wait_for spec-3.0-objects
unset TICKS
start safety "$here/Safety/run.sh" 5000; wait_for safety
exit $code
