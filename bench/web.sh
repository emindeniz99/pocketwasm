#!/usr/bin/env bash
# web.sh: brings Unity's emscripten, and libil2cpp with baselib for WebGL, of Unity 6000.0.85f1 for Linux into $BENCH/6000.0, once. Then WEB=js or WEB=wasm makes the scripts of bench and test build programs for a browser: common.sh.
# They come from the image unityci/editor on Docker Hub as in unity.sh, and the same holds: **never commit, publish or upload them, nor a program that was built with them.** 5 GB are read, 2 GB kept. Needs about 3 minutes.
set -euo pipefail
. "$(dirname "$0")/common.sh"
to="$BENCH/6000.0"; [ ! -f "$to/complete" ] || exit 0
# The layer that holds opt/unity in unityci/editor:ubuntu-6000.0.85f1-webgl-3.2.2 (linux/amd64).
layer=sha256:33dc2e0c4297e15f916769c1c8673ec7a89c3378668c889c04fd0235aa7c0dd9
part="$(mktemp -d "$BENCH/web.part.XXXX")"; data=opt/unity/Editor/Data
token=$(curl -fsS --max-time 30 "https://auth.docker.io/token?service=registry.docker.io&scope=repository:unityci/editor:pull" | python3 -I -c "import json, sys; print(json.load(sys.stdin)['token'])")
curl -fsSL -H "Authorization: Bearer $token" "https://registry-1.docker.io/v2/unityci/editor/blobs/$layer" | tee >(sha256sum | cut -d' ' -f1 > "$BENCH/web.sum") |
  tar -xz -C "$part" --strip-components 4 $data/il2cpp $data/PlaybackEngines/WebGLSupport
for _ in $(seq 50); do [ -s "$BENCH/web.sum" ] && break; sleep 0.1; done
[ "sha256:$(cat "$BENCH/web.sum")" = $layer ] || { echo "the layer does not have its hash"; exit 1; }
touch "$part/complete"; mv "$part" "$to"
