#!/usr/bin/env bash
# test262.sh [FOLDER of test262]: the official tests of JavaScript over the QuickJS of plugins/guests, the original and the one with our patch, by QuickJS's own runner on this computer. Both must end with the same line. The commit is the one that this version of QuickJS names. 90 seconds with 4 cores, and 264 MB the first time.
# SAFE=1: the patched one with AddressSanitizer, an hour. GC=1: it collects garbage at each allocation too. ONLY: a part of the folder test/, such as language/expressions/object.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; guests="$here/../../../../plugins/guests"; . "$guests/tools.sh"; commit=e4fbf57745c6aae3d1f12f181ecef78b1665d812
tests="$(realpath -m "${1:-$tools/test262}")"; [ -d "$tests/harness" ] || { git init -q "$tests"; git -C "$tests" fetch -q --depth 1 https://github.com/tc39/test262 $commit; git -C "$tests" checkout -q FETCH_HEAD; }
work="$(mktemp -d "${TMPDIR:-/tmp}/test262.XXXX")"
one() { # NAME, options for gcc
  gcc "${@:2}" -w -D_GNU_SOURCE -o "$work/$1/run262" "$work/$1"/{run-test262,quickjs,dtoa,libregexp,libunicode,quickjs-libc}.c -lm -lpthread -ldl
  # The runner ends with 1 when a test fails that is not in its list.
  (cd "$work/$1"; ./run262 -c test262.conf -t "$(nproc)" $([ -z "${ONLY:-}" ] && echo -a || echo "-d test262/test/$ONLY")) > "$work/$1.txt" 2>&1 || code=1
  grep -E "unexpected error|Sanitizer|runtime error" "$work/$1.txt" | cut -c1-300 || true; echo "$1: $(grep -o "Result:.*" "$work/$1.txt")"
}
code=0
for name in original patched; do mkdir "$work/$name"; cp "$QUICKJS"/*.[ch] "$QUICKJS"/test262{.conf,_errors.txt} "$work/$name/"; ln -s "$tests" "$work/$name/test262"; done
patch -s -p1 -F0 -d "$work/patched" < "$guests/quickjs.patch"
if [ -n "${SAFE:-}${GC:-}" ]; then one patched -O1 -g -fsanitize=address,undefined -fno-sanitize-recover=undefined ${GC:+-DFORCE_GC_AT_MALLOC}; else one original -O2; one patched -O2; fi
exit $code
