#!/usr/bin/env bash
# build.sh OUT.wasm: CPython 3.15.3 from python.org with python.c and the part of its library that scripts of a game use, already started. BARE=FILE: also the module before its start.
# Needs python3, make and a C compiler, node, and cargo with the target wasm32-unknown-unknown (tools/started). The first time ten minutes and 650 MB; CPYTHON=FOLDER names another place for that.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; out="$(realpath -m "$1")"; bare="${BARE:+$(realpath -m "$BARE")}"; . "$here/../tools.sh"; export WASI_SDK_PATH="$WASI" # Platforms/WASI reads it
work="$(mktemp -d "${TMPDIR:-/tmp}/guests-python.XXXX")"; trap 'rm -r "$work"' EXIT; cpython="${CPYTHON:-$tools/cpython-3.15.3}"; mkdir -p "$cpython"
if [ ! -f "$cpython/done" ]; then
  file="$tools/dl/Python-3.15.3.tar.xz"; [ -s "$file" ] || { curl -sSfL --retry 4 -o "$file.part" https://www.python.org/ftp/python/3.15.3/Python-3.15.3.tar.xz; mv "$file.part" "$file"; }
  echo "56662f9aa410e0477977b21dcda5f81884e5e0083c915e7259d2f4ccde4fb1a8  $file" | sha256sum -c --quiet >&2; tar -xf "$file" -C "$cpython" --strip-components=1; cd "$cpython"
  # CPython looks how far the stack has gone. In WebAssembly a small function can take nothing of it, and lists in lists would end the calls of the core first. With this each function that looks takes 64 bytes.
  sed -i 's/^    return (uintptr_t)__builtin_frame_address(0);/    volatile char here[64]; here[0] = 0; return (uintptr_t)here;/' Include/internal/pycore_pystate.h; grep -q 'here\[64\]' Include/internal/pycore_pystate.h
  { python3 Platforms/WASI configure-build-python -- --quiet && python3 Platforms/WASI make-build-python && python3 Platforms/WASI configure-host --host-runner true -- --without-doc-strings --disable-test-modules; } > "$work/build.txt" 2>&1 || { tail -30 "$work/build.txt" >&2; exit 1; }
  # What a game has no use for: other systems, sockets, databases, and the letters of old East Asian files, 1.5 MB.
  { echo '*disabled*'; tr ' ' '\n' <<< "_codecs_cn _codecs_hk _codecs_iso2022 _codecs_jp _codecs_kr _codecs_tw _multibytecodec _ctypes _curses _curses_panel _dbm _elementtree _gdbm _interpchannels _interpqueues _interpreters _lsprof _multiprocessing _posixshmem _posixsubprocess _remote_debugging _socket _sqlite3 _ssl _tkinter _uuid _zstd fcntl grp mmap pwd pyexpat readline resource select syslog termios"; } > cross-build/wasm32-wasip1/Modules/Setup.local
  python3 Platforms/WASI make-host > "$work/build.txt" 2>&1 || { tail -30 "$work/build.txt" >&2; exit 1; }
  touch done
fi
cd "$cpython"; cross=cross-build/wasm32-wasip1; native=(cross-build/*-linux-gnu/python)
modules="__future__ _collections_abc _opcode_metadata _py_warnings _pydecimal _weakrefset abc annotationlib ast base64 bisect codecs codeop collections contextlib contextvars copy copyreg dataclasses datetime decimal dis encodings encodings.aliases encodings.ascii encodings.latin_1 encodings.utf_8 enum fnmatch fractions functools genericpath glob hashlib heapq importlib importlib._abc importlib.machinery importlib.util inspect io json json.decoder json.encoder json.scanner keyword linecache numbers opcode operator os pathlib pathlib._os posixpath random re re._casefix re._compiler re._constants re._parser reprlib stat statistics string struct textwrap token tokenize traceback types typing warnings weakref"
# shellcheck disable=SC2086
"${native[0]}" "$here/library.py" "$work/library.c" $modules
# The core counts calls and allows 8,192 inside of each other. 256 KB end before that, so a script gets Python's RecursionError and nothing traps.
"$WASI/bin/clang" --target=wasm32-wasip1 -mexec-model=reactor -O2 -Wall -Wno-unused-function -fvisibility=hidden -IInclude -IInclude/internal -I$cross "$here/python.c" "$work/library.c" $cross/libpython3.15.a $cross/Modules/_hacl/*.a -ldl -lwasi-emulated-signal -lwasi-emulated-getpid -lwasi-emulated-process-clocks -lpthread -lm -Wl,--gc-sections,--stack-first,-z,stack-size=262144 -o "$work/one.wasm"
"$BINARYEN/wasm-opt" -all --disable-compact-imports -O3 --strip-debug --strip-producers "$work/one.wasm" -o "$work/bare.wasm"
[ -z "$bare" ] || cp "$work/bare.wasm" "$bare"
"$here/../../../tools/started/build.sh" "$work/started"; node "$work/started/start.mjs" "$work/bare.wasm" -o "$out" --with "$here/begin.mjs"
