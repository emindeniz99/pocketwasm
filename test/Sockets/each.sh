#!/usr/bin/env bash
# each.sh FOLDER: runs what run.sh made with the program APP, on .NET, Mono or as one of il2cpp. ONLY=programs: without the functions one by one. SEED, COUNT: for those with any numbers, and how many orders programs/any.rs plays: ORDERS.
set -uo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; o="$1"; code=0; export CONVERTER="$here/../../plugins/components/made/join.wasm"
[ "${ONLY:-}" = programs ] || "$here/six.sh" $APP door "$o/door.wasm" "${SEED:-1}" "${COUNT:-20000}" || code=1
# What only phones do, and those found faults of ours: phone.c.
[ "${ONLY:-}" = programs ] || { echo "on the system of a phone:"; "$here/phone.sh" "$here/six.sh" $APP door "$o/door.wasm" 1 1; } || code=1
[ ! -f "$o/talks.wasm" ] || $APP run "$here/programs/talks.txt" "$o/talks.wasm" "$o/wasi2.wasm" "$o/wasi3.wasm" "$o/sockets3.wasm" || code=1
[ ! -f "$o/any.wasm" ] || $APP any "${SEED:-1}" "${ORDERS:-500}" "$o/any.wasm" "$o/wasi2.wasm" "$o/wasi3.wasm" "$o/sockets3.wasm" || code=1
exit $code
