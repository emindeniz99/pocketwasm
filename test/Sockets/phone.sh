#!/usr/bin/env bash
# phone.sh COMMAND...: runs it on a Linux whose sockets do what those of phones do: phone.c. Before six.sh, which goes below it. On a Mac nothing is put below: the system does half of it itself.
set -euo pipefail
if [ "$(uname)" = Linux ]; then
  here="$(cd "$(dirname "$0")" && pwd)"; so="${TESTS:-$HOME/.cache/pocketwasm-tests}/phone-$(sha256sum < "$here/phone.c" | cut -c1-8).so"
  [ -f "$so" ] || { clang -shared -fPIC "$here/phone.c" -o "$so.$$" -ldl; mv "$so.$$" "$so"; }
  export LD_PRELOAD="$so"
fi
exec "$@"
