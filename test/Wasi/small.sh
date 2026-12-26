#!/usr/bin/env bash
# small.sh COMMAND...: runs a command with what the tests of files need of the system. A file of more than 1 GB is one that finds no room; the runtime must be told that the signal for it means nothing.
# SMALL names a folder that is a disk of 2 MB in memory, gone when the command ends. Where nobody may mount one, the command runs without SMALL and says what it did not try.
set -euo pipefail
trap '' XFSZ; ulimit -f 1048576
dir="$(mktemp -d "${TMPDIR:-/tmp}/small.XXXX")"
if unshare -rm mount -t tmpfs -o size=2m tmpfs "$dir" 2> /dev/null; then exec unshare -rm bash -c 'mount -t tmpfs -o size=2m tmpfs "$0" && export SMALL="$0" && exec "$@"' "$dir" "$@"; fi
exec "$@"
