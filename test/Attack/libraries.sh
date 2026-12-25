#!/usr/bin/env bash
# libraries.sh [NAME...]: programs that many people use, in V8 and in the core, each with three sets of flags: lua (the tests of Lua 5.4.7), sqlite (its own fuzz databases, and speedtest1), zlib, pcre2 (its regular expression tests), exceptions (programs/exceptions.wat).
set -euo pipefail
. "$(dirname "$0")/common.sh"; sdk
[ $# -gt 0 ] || set -- lua sqlite zlib pcre2 exceptions
out="$(mktemp -d "$work/libraries.XXXX")"; export out here work
unpack() { [ -d "$work/$2" ] || { mkdir -p "$work/$2.part"; case $1 in *.zip) python3 -I -m zipfile -e "$work/$1" "$work/$2.part" ;; *) tar -xzf "$work/$1" -C "$work/$2.part" ;; esac; mv "$work/$2.part" "$work/$2"; }; }
sets=("-O0" "-O2 -msimd128 -mtail-call" "-Os -mextended-const")
build() { # NAME FLAGS NUMBER
  local common="-w -D_WASI_EMULATED_SIGNAL -D_WASI_EMULATED_PROCESS_CLOCKS -D_WASI_EMULATED_GETPID -D_WASI_EMULATED_MMAN" libs="-lwasi-emulated-signal -lwasi-emulated-process-clocks -lwasi-emulated-getpid -lwasi-emulated-mman -lm -Wl,-z,stack-size=8388608" l
  case $1 in
    exceptions) [ "$3" != 0 ] || wasm-tools parse "$here/programs/exceptions.wat" -o "$out/exceptions-0.wasm" ;;
    lua) l="$work/lua/lua-5.4.7/src"; "$CC" $common $2 -mllvm -wasm-enable-sjlj -mllvm -wasm-use-legacy-eh=false -DLUA_USE_C89 -I"$l" "$here/programs/lua.c" $(ls "$l"/*.c | grep -v -e '/lua\.c' -e luac.c -e loslib.c -e liolib.c -e linit.c) $libs -lsetjmp -o "$out/lua-$3.wasm" ;;
    sqlite) l="$work/sqlite-amalgamation/sqlite-amalgamation-3550000"; local q="-DSQLITE_THREADSAFE=0 -DSQLITE_OMIT_LOAD_EXTENSION -DSQLITE_OMIT_WAL -DSQLITE_MAX_MMAP_SIZE=0 -DSQLITE_ENABLE_FTS5 -DSQLITE_ENABLE_RTREE -DSQLITE_ENABLE_MATH_FUNCTIONS -DSQLITE_OMIT_SHARED_CACHE"
      "$CC" $common $2 $q -c "$l/sqlite3.c" -o "$out/sqlite3-$3.o"
      "$CC" $common $2 $q -I"$l" "$here/programs/sqlite.c" "$out/sqlite3-$3.o" $libs -o "$out/sqlite-$3.wasm"
      "$CC" $common $2 $q -I"$l" "$work/sqlite-src/sqlite-src-3550000/test/speedtest1.c" "$out/sqlite3-$3.o" $libs -o "$out/speedtest1-$3.wasm" ;;
    zlib) l="$work/zlib/zlib-1.3.1"; "$CC" $common $2 -I"$l" "$here/programs/zlib.c" "$l"/{adler32,crc32,deflate,infback,inffast,inflate,inftrees,trees,zutil}.c -o "$out/zlib-$3.wasm" ;;
    pcre2) l="$work/pcre2/pcre2-10.44/src"; mkdir -p "$out/pcre$3"; cp "$l"/config.h.generic "$out/pcre$3/config.h"; cp "$l"/pcre2.h.generic "$out/pcre$3/pcre2.h"; cp "$l"/pcre2_chartables.c.dist "$out/pcre$3/pcre2_chartables.c"
      local o="$common $2 -DHAVE_CONFIG_H -DSUPPORT_UNICODE -DHAVE_MEMMOVE -DHAVE_STRERROR -DHAVE_ASSERT_H -DHAVE_UNISTD_H -DPCRE2_STATIC -DHEAP_LIMIT=20000000 -I$out/pcre$3 -I$l" f
      for f in "$l"/pcre2_*.c "$l/pcre2posix.c" "$out/pcre$3/pcre2_chartables.c"; do case $f in *_jit_* | *demo* | *ucptables* | *dftables* | *fuzz* | *printint* ) ;; *) "$CC" $o -DPCRE2_CODE_UNIT_WIDTH=8 -c "$f" -o "$out/pcre$3/$(basename "$f" .c).o" ;; esac; done
      "$CC" $o -DPCRE2_CODE_UNIT_WIDTH=8 -c "$l/pcre2_jit_compile.c" -o "$out/pcre$3/jit.o"
      "$CC" $o -DSUPPORT_PCRE2_8 -include "$here/programs/rlimit.h" "$l/pcre2test.c" "$out/pcre$3"/*.o $libs -o "$out/pcre2test-$3.wasm" ;;
  esac
}
export -f build; export CC
for name in "$@"; do
  case $name in
    lua) fetch https://www.lua.org/ftp/lua-5.4.7.tar.gz lua.tgz 9fbf5e28ef86c69858f6d3d34eccc32e911c1a28b4120ff3e84aaa70cfbf1e30; fetch https://www.lua.org/tests/lua-5.4.7-tests.tar.gz lua-tests.tgz 8a4898ffe4c7613c8009327a0722db7a41ef861d526c77c5b46114e59ebf811e; unpack lua.tgz lua; unpack lua-tests.tgz lua-tests ;;
    sqlite) fetch https://sqlite.org/2026/sqlite-amalgamation-3550000.zip sqlite-amalgamation.zip c3408626159420e3096ff78825648787eb92e3e1250ecbae1ea096cfeb1fd782; fetch https://sqlite.org/2026/sqlite-src-3550000.zip sqlite-src.zip 253298b330bb5c78035db3334610b7aad3f03f92f6079a667ab22d58e3c91a8f; unpack sqlite-amalgamation.zip sqlite-amalgamation; unpack sqlite-src.zip sqlite-src ;;
    zlib) fetch https://zlib.net/fossils/zlib-1.3.1.tar.gz zlib.tgz 9a93b2b7dfdac77ceba5a558a580e74667dd6fede4585b91eefb60f03b72df23; unpack zlib.tgz zlib ;;
    pcre2) fetch https://github.com/PCRE2Project/pcre2/releases/download/pcre2-10.44/pcre2-10.44.tar.gz pcre2.tgz 86b9cb0aa3bcb7994faa88018292bc704cdbb708e785f7c74352ff6ea7d3175b; unpack pcre2.tgz pcre2 ;;
  esac
done
for name in "$@"; do for k in 0 1 2; do printf '%s\0%s\0%s\0' "$name" "${sets[$k]}" $k; done; done | xargs -0 -P 4 -n 3 bash -c 'build "$@" || echo "$1 with $2 does not build" >&2' _ 2> "$out/errors.txt" || true
grep -m 12 -e error -e 'not build' -e undefined "$out/errors.txt" || true
# The programs: a module, its arguments, its input.
python3 -I - "$out" "$work" "${SMALL:-}" "$@" <<'PY'
import glob, json, os, sys
out, work, small, names = sys.argv[1], sys.argv[2], sys.argv[3], sys.argv[4:]
lines = []
def add(*x): lines.append("\t".join(x))
for k in "012":
    if "lua" in names:
        tests = f"{work}/lua-tests/lua-5.4.7-tests"
        quote = lambda f: '"' + "".join(chr(c) if 32 <= c < 127 and c not in (34, 92) else "\\%03d" % c for c in open(f"{tests}/{f}.lua", "rb").read()) + '"'
        for f in "api bitwise calls closure code constructs coroutine cstack db errors events gc gengc goto literals locals math nextvar pm sort strings tpack utf8 vararg".split():
            text = open(f"{tests}/{f}.lua", "rb").read()
            # On one line, so that the numbers of the lines stay.
            head = "".join(f"package.preload.{m} = load({quote(m)}, '={m}') " for m in ("bwcoercion", "tracegc"))
            open(f"{out}/{f}.lua", "wb").write(head.encode() + text)
            add(f"{out}/lua-{k}.wasm", f"<{out}/{f}.lua")
    if "sqlite" in names:
        for db in ([4] if small else [1, 2, 3, 4, 5, 6, 7, 8]):
            of = "12" if small else "3"
            add(f"{out}/sqlite-{k}.wasm", k, of, f"<{work}/sqlite-src/sqlite-src-3550000/test/fuzzdata{db}.db")
        for t in ["main", "cte", "fp", "orm", "rtree", "json", "star"]: add(f"{out}/speedtest1-{k}.wasm", "--memdb", "--verify", "--size", "1", "--testset", t)
    if "exceptions" in names: add(f"{out}/exceptions-{k}.wasm")
    if "zlib" in names: add(f"{out}/zlib-{k}.wasm")
    if "pcre2" in names:
        for n in [1, 2, 4, 5, 6, 7, 10, 18, 20, 21, 22, 23, 26]: add(f"{out}/pcre2test-{k}.wasm", "-q", f"<{work}/pcre2/pcre2-10.44/testdata/testinput{n}")
        for n in [1, 4, 5]: add(f"{out}/pcre2test-{k}.wasm", "-q", "-dfa", f"<{work}/pcre2/pcre2-10.44/testdata/testinput{n}")
open(f"{out}/list", "w").write("".join(l + "\n" for l in lines if os.path.exists(l.split("\t")[0])))
PY
"$here/compare.sh" "$out/list"
