#!/usr/bin/env bash
# build.sh SOURCE WASI_SDK BINARYEN OUT.wasm: CPython as a module for a game. SOURCE: a checkout of v3.15.3, where this builds it, ten minutes the first time and 600 MB.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; cd "$1"; export WASI_SDK_PATH="$2"; cross=cross-build/wasm32-wasip1; native="$PWD/cross-build/$(gcc -dumpmachine | sed 's/linux/unknown-linux/; s/unknown-unknown/unknown/')/python"
[ -x "$native" ] || { python3 Platforms/WASI configure-build-python -- --quiet; python3 Platforms/WASI make-build-python; }
if [ ! -f $cross/libpython3.15.a ]; then
  python3 Platforms/WASI configure-host -- --without-doc-strings --disable-test-modules
  # What a game has no use for: other systems, sockets, databases, and the letters of old East Asian files, 1.5 MB.
  { echo '*disabled*'; tr ' ' '\n' <<< "_codecs_cn _codecs_hk _codecs_iso2022 _codecs_jp _codecs_kr _codecs_tw _multibytecodec _ctypes _curses _curses_panel _dbm _elementtree _gdbm _interpchannels _interpqueues _interpreters _lsprof _multiprocessing _posixshmem _posixsubprocess _remote_debugging _socket _sqlite3 _ssl _tkinter _uuid _zstd fcntl grp mmap pwd pyexpat readline resource select syslog termios"; } > $cross/Modules/Setup.local
  python3 Platforms/WASI make-host
fi
modules="__future__ _collections_abc _opcode_metadata _py_warnings _pydecimal _weakrefset abc annotationlib ast base64 bisect codecs codeop collections contextlib contextvars copy copyreg dataclasses datetime decimal dis encodings encodings.aliases encodings.ascii encodings.latin_1 encodings.utf_8 enum fnmatch fractions functools genericpath glob hashlib heapq importlib importlib._abc importlib.machinery importlib.util inspect io json json.decoder json.encoder json.scanner keyword linecache numbers opcode operator os pathlib pathlib._os posixpath random re re._casefix re._compiler re._constants re._parser reprlib stat statistics string struct textwrap token tokenize traceback types typing warnings weakref"
work="$(mktemp -d)"
# shellcheck disable=SC2086
"$native" "$here/library.py" "$work/library.c" $modules
# Everything but the main of python.wasm.
"$2/bin/clang" --target=wasm32-wasip1 -mexec-model=reactor -O2 -IInclude -IInclude/internal -I$cross "$here/entry.c" "$work/library.c" $cross/libpython3.15.a $cross/Modules/_hacl/*.a -ldl -lwasi-emulated-signal -lwasi-emulated-getpid -lwasi-emulated-process-clocks -lpthread -lm -Wl,--gc-sections -Wl,-z,stack-size=1048576 -Wl,--stack-first -o "$work/one.wasm"
"$3/bin/wasm-opt" -all --disable-compact-imports -O3 --strip-debug --strip-producers "$work/one.wasm" -o "$4"
