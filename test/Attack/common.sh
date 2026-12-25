# common.sh, for the other scripts of this folder: where things are, and what is downloaded. Everything goes to ~/.cache, nothing of it into the repository.
here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"; cache="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}"; work="$cache/attack"; mkdir -p "$work"
fetch() { [ -s "$work/$2" ] || { curl -sSfL -o "$work/$2.part" "$1"; mv "$work/$2.part" "$work/$2"; }; echo "$3  $work/$2" | sha256sum -c --quiet >&2; }
sdk() { # the C compiler with its library for WASI
  [ -d "$work/wasi-sdk-35.0-x86_64-linux/bin" ] || { fetch https://github.com/WebAssembly/wasi-sdk/releases/download/wasi-sdk-35/wasi-sdk-35.0-x86_64-linux.tar.gz wasi-sdk.tgz 92848e3c1e3ba924d88489232ab916af7e7ff143ae9dd5f0e437ee0ba4e88d72; tar -xzf "$work/wasi-sdk.tgz" -C "$work"; }
  export CC="$work/wasi-sdk-35.0-x86_64-linux/bin/clang"
}
