# shellcheck shell=bash
# common.sh, for the other scripts of this folder: where things are, and what is downloaded. Everything goes to ~/.cache, nothing of it into the repository.
here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"; cache="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}"; work="${ATTACK:-$cache/attack}"; mkdir -p "$work"
command -v wasm-tools > /dev/null || PATH="$PATH:$HOME/.cache/tools/cargo/bin"
fetch() { [ -s "$work/$2" ] || { curl -sSfL -o "$work/$2.part" "$1"; mv "$work/$2.part" "$work/$2"; }; echo "$3  $work/$2" | sha256sum -c --quiet >&2; }
sdk() { # the C compiler with its library for WASI
  [ -d "$work/wasi-sdk-35.0-x86_64-linux/bin" ] || { fetch https://github.com/WebAssembly/wasi-sdk/releases/download/wasi-sdk-35/wasi-sdk-35.0-x86_64-linux.tar.gz wasi-sdk.tgz 92848e3c1e3ba924d88489232ab916af7e7ff143ae9dd5f0e437ee0ba4e88d72; tar -xzf "$work/wasi-sdk.tgz" -C "$work"; }
  export CC="$work/wasi-sdk-35.0-x86_64-linux/bin/clang"
}
newnode() { # a newer Node, whose V8 reads the final format of garbage collection; that of Node 22 does not
  local v=26.15.1; [ -x "$work/node-v$v-linux-x64/bin/node" ] || { fetch https://nodejs.org/dist/v$v/node-v$v-linux-x64.tar.xz node.tar.xz 382e7f8a496c242fcfa2063d23d7904cb5b0629a6cb059e26548f047511e41ae; tar -xJf "$work/node.tar.xz" -C "$work"; }
  export NODE="$work/node-v$v-linux-x64/bin/node"
}
