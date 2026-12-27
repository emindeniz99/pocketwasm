#!/usr/bin/env bash
# memory.sh FOLDER COMMAND...: runs a command while FOLDER is a disk in memory, gone when the command ends, so that a test which flushes a thousand times does not wait for a real disk. Where nobody may mount one, FOLDER stays what it is. DISK=1: the real disk for all.
set -euo pipefail
dir="$1"; shift
if [ -z "${DISK:-}" ] && unshare -rm mount -t tmpfs tmpfs "$dir" 2> /dev/null; then exec unshare -rm bash -c 'mount -t tmpfs tmpfs "$0" && exec "$@"' "$dir" "$@"; fi
exec "$@"
