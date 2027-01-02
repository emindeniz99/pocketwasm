#!/usr/bin/env bash
# six.sh COMMAND...: runs it. On a Linux without IPv6, such as a small container, version 4 stands for it, below .NET: six.c.
set -euo pipefail
if [ "$(uname)" = Linux ] && [ ! -f /proc/net/if_inet6 ]; then
  here="$(cd "$(dirname "$0")" && pwd)"; so="${TESTS:-$HOME/.cache/pocketwasm-tests}/six-$(sha256sum < "$here/six.c" | cut -c1-8).so"
  [ -f "$so" ] || { clang -shared -fPIC "$here/six.c" -o "$so.$$" -ldl; mv "$so.$$" "$so"; }
  echo "no IPv6 here: version 4 stands for it" >&2; export LD_PRELOAD="${LD_PRELOAD:+$LD_PRELOAD }$so"
fi
exec "$@"
