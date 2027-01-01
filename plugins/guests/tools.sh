# tools.sh, for scripts that build guests: brings what they need into the folder of test/Languages, each file by its hash, and sets WASI (wasi-sdk), WASM_TOOLS, WIT_BINDGEN, BINARYEN, and QUICKJS and LUA (the sources).
tools="${TESTS:-$HOME/.cache/pocketwasm-tests}/languages"; mkdir -p "$tools/dl" "$tools/tools"
bring() { # NAME URL SHA256
  local file="$tools/dl/$1-$(basename "$2")" to="$tools/tools/$1"
  [ ! -d "$to/.done-$3" ] || return 0
  # One at a time: on a new computer tests that run side by side want the same tool.
  (
    flock 9; [ ! -d "$to/.done-$3" ] || exit 0
    [ -s "$file" ] || { curl -sSfL --retry 4 -o "$file.part" "$2"; mv "$file.part" "$file"; }
    echo "$3  $file" | sha256sum -c --quiet >&2; mkdir -p "$to"; tar -xf "$file" -C "$to"; mkdir "$to/.done-$3"
  ) 9> "$file.lock"
}
bring wasi-sdk https://github.com/WebAssembly/wasi-sdk/releases/download/wasi-sdk-35/wasi-sdk-35.0-x86_64-linux.tar.gz 92848e3c1e3ba924d88489232ab916af7e7ff143ae9dd5f0e437ee0ba4e88d72
bring wasm-tools https://github.com/bytecodealliance/wasm-tools/releases/download/v1.264.0/wasm-tools-1.264.0-x86_64-linux.tar.gz cd8f0476b2cf39b5ea938b1617cfd26b288323049ba623db111b49da718fd4a1
bring wit-bindgen https://github.com/bytecodealliance/wit-bindgen/releases/download/v0.64.1/wit-bindgen-0.64.1-x86_64-linux.tar.gz 89a947e25c2d5916e58c5d26a9e5c1e075844c5002644b1c37cf81be62a2558f
bring binaryen https://github.com/WebAssembly/binaryen/releases/download/version_134.a/binaryen-version_134.a-x86_64-linux.tar.gz 1d36402f83ccef82f7d53ed5cc4a1f55b73b4e9e141e469397cdcdc33d46f6dd
# The archive that GitHub makes of the tag. Another hash means that GitHub packs it in another way: compare the files, and write the new one down.
bring quickjs https://github.com/quickjs-ng/quickjs/archive/refs/tags/v0.19.0.tar.gz 99e20b45dc75293abad3a795957de1a5302e16bdbc707c93550aaf20c9891baf
bring lua https://www.lua.org/ftp/lua-5.5.1.tar.gz 1c4b4068d67061f2a2231ad2b5422e77acea1487ea9890f6320af614f4373dce
WASI="$tools/tools/wasi-sdk/wasi-sdk-35.0-x86_64-linux"; WASM_TOOLS="$tools/tools/wasm-tools/wasm-tools-1.264.0-x86_64-linux/wasm-tools"
WIT_BINDGEN="$tools/tools/wit-bindgen/wit-bindgen-0.64.1-x86_64-linux/wit-bindgen"; BINARYEN="$tools/tools/binaryen/binaryen-version_134.a/bin"; QUICKJS="$tools/tools/quickjs/quickjs-0.19.0"; LUA="$tools/tools/lua/lua-5.5.1/src"
# The library that wit-bindgen gives plugins in Go wants Go 1.27.1, and an older go stops there. So each go fetches this one, and checks it with Go's own list of sums.
export GOTOOLCHAIN=go1.27.5
