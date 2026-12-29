#!/usr/bin/env bash
# unity.sh: brings the compiler, linker, il2cpp, libil2cpp and the DLLs of UnityEngine of Unity 6000.0.85f1 for Linux into $BENCH/unity, once: 5.3 GB are read, 1 GB is kept.
# They come from the image unityci/editor on Docker Hub, one layer by its hash, without Docker and without a licence of Unity.
# **They are Unity's: never commit, publish or upload them, nor a program that was built with them.** Needs about 3 minutes.
set -euo pipefail
. "$(dirname "$0")/common.sh"
[ -f "$UNITY/complete" ] && [ -d "$UNITY/PlaybackEngines/LinuxStandaloneSupport/Variations/il2cpp" ] && exit 0
# The layer that holds opt/unity in unityci/editor:ubuntu-6000.0.85f1-linux-il2cpp-3.2.2 (linux/amd64: sha256:4afbdfb34fcd1a489141d581b3097a008da626fd7f09d8c1c0c5f020f217a366).
layer=sha256:c5fcc22aa9340cf89c4001537ef3383329d53a7565f51891af925942a73b2915
part="$(mktemp -d "$BENCH/unity.part.XXXX")"
token=$(curl -fsS --max-time 30 "https://auth.docker.io/token?service=registry.docker.io&scope=repository:unityci/editor:pull" | python3 -I -c "import json, sys; print(json.load(sys.stdin)['token'])")
data=opt/unity/Editor/Data
echo "Unity's files: 5.3 GB to read, about 3 minutes"
curl -fsSL -H "Authorization: Bearer $token" "https://registry-1.docker.io/v2/unityci/editor/blobs/$layer" |
  tee >(sha256sum | cut -d' ' -f1 > "$BENCH/unity.sum") |
  tar -xz -C "$part" --strip-components 4 $data/NetStandard $data/Managed/UnityEngine $data/DotNetSdkRoslyn $data/il2cpp $data/MonoBleedingEdge/lib/mono/unityaot-linux \
    $data/PlaybackEngines/LinuxStandaloneSupport/modules.asset $data/Resources/PackageManager/BuiltInPackages/com.unity.ugui/Runtime $data/PlaybackEngines/LinuxStandaloneSupport/Variations/il2cpp/Managed $data/PlaybackEngines/LinuxStandaloneSupport/Variations/linux64_player_nondevelopment_il2cpp/baselib.a
for _ in $(seq 50); do [ -s "$BENCH/unity.sum" ] && break; sleep 0.1; done
[ "sha256:$(cat "$BENCH/unity.sum")" = $layer ] || { echo "the layer does not have its hash"; exit 1; }

# il2cpp looks for baselib in its own folder; the player's folder has it, as LLVM bitcode.
library="$part/il2cpp/build/baselib/release_linux64/baselib.a"
if [ ! -f "$library" ]; then
  objects="$part/objects"; mkdir -p "$objects" "$(dirname "$library")"
  (cd "$objects" && ar x "$part/PlaybackEngines/LinuxStandaloneSupport/Variations/linux64_player_nondevelopment_il2cpp/baselib.a"
    for f in *.o; do
      if [ "$(head -c 2 "$f")" = BC ]; then clang -Wno-override-module -x ir -c -O2 -fPIC "$f" -o "$f.bin"; else cp "$f" "$f.bin"; fi
    done; ar rcs "$library" ./*.bin)
fi
touch "$part/complete"; mv "$part" "$UNITY"; echo "$UNITY: $(du -sh "$UNITY" | cut -f1)"
