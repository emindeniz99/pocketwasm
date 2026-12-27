#!/usr/bin/env bash
# run.sh address|thread PART...: the tests of ../il2cpp.sh, as C++ that Unity's il2cpp writes, with clang's sanitizers in it. Ends with 1 when a test fails or a sanitizer says something.
#   address  AddressSanitizer and UndefinedBehaviorSanitizer. Each object of C# is a block of malloc (heap.c), so a read or a write outside of an array shows, also where il2cpp checks nothing: Cell.At, and all of it with CHECKS=off.
#   thread   ThreadSanitizer, for what runs on several threads.
# What il2cpp itself does is in ignore.txt and ignore-threads.txt, by name. COLLECTOR=on: with the collector of Unity in the place of heap.c, for UndefinedBehaviorSanitizer alone.
# The programs hold Unity's code: they stay in the folder of bench/README.md.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; kind="${1:?address or thread}"; shift
[ "${SAY:-}" ] || SAY="$(mktemp -d "${TESTS:-$HOME/.cache/csharp-wasm-core-tests}/sanitizers.XXXX")"
case $kind in
  # Not function and vptr: il2cpp calls through pointers of one general type, and has no RTTI.
  address) checks="address,undefined,float-cast-overflow"; [ "${COLLECTOR:-}" != on ] || checks="undefined,float-cast-overflow"; more="-fno-sanitize=function,vptr -fsanitize-ignorelist=$here/ignore.txt -DIGNORED=$(cksum < "$here/ignore.txt" | cut -d' ' -f1)" ;;
  thread) checks=thread; more="-include $here/fences.h -fsanitize-ignorelist=$here/ignore.txt -DIGNORED=$(cksum < "$here/ignore.txt" | cut -d' ' -f1)" ;;
  *) sed -n '2,/^set/s/^# \?//p' "$0" | sed '$d'; exit 2 ;;
esac
[ -f "$(clang -print-runtime-dir)/libclang_rt.tsan-x86_64.a" ] || { echo "clang has no sanitizers (Ubuntu: apt-get install libclang-rt-18-dev)" >&2; exit 2; }
export FLAGS="-fsanitize=$checks $more -fno-omit-frame-pointer -g1" LINK="-fsanitize=$checks" OPT="${OPT:--O1}"
[ "${COLLECTOR:-}" = on ] || export HEAP="$here/heap.c"
export ASAN_OPTIONS="detect_leaks=0:allocator_may_return_null=1:detect_stack_use_after_return=0:log_path=$SAY/address" UBSAN_OPTIONS="print_stacktrace=1:log_path=$SAY/undefined" TSAN_OPTIONS="log_path=$SAY/thread:suppressions=$here/ignore-threads.txt:exitcode=0"
# The tests of safety look at the time too, and this code is some ten times as slow.
export SLOWER="${SLOWER:-10}"
code=0; "$here/../il2cpp.sh" "$@" || code=1
python3 -I "$here/findings.py" "$SAY" || code=1
exit $code
