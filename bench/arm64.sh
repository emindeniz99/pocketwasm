#!/usr/bin/env bash
# arm64.sh: brings the ARM64 compiler's libraries of Ubuntu 24.04 and qemu into $BENCH/arm64, once, 20 MB, each checked against its hash. Nothing is installed.
# Phones are ARM64. qemu shows that a program computes the right thing there; it says nothing about speed.
set -euo pipefail
. "$(dirname "$0")/common.sh"
[ -f "$BENCH/arm64/complete" ] && exit 0
part="$(mktemp -d "$BENCH/arm64.part.XXXX")"; cd "$part"
while read -r hash path; do
  file=${path##*/}
  curl -fsSo "$file" "http://archive.ubuntu.com/ubuntu/pool/$path" || curl -fsSLo "$file" "https://launchpad.net/ubuntu/+archive/primary/+files/$file" # Launchpad keeps old versions
  echo "$hash  $file" | sha256sum -c --quiet; dpkg -x "$file" .
done <<'LIST'
76547cb8a4d7f057e23dcade45a17fc0f3d5c2fa0d3ff125bca56f7c4ecd7a07 main/c/cross-toolchain-base/libc6-arm64-cross_2.39-0ubuntu8cross1_all.deb
04c6956de42669a53e620ad04a32475ea0bd4325808c227bf5ba52498f0d3f90 main/c/cross-toolchain-base/libc6-dev-arm64-cross_2.39-0ubuntu8cross1_all.deb
6a5a00b8ba8de66862e05493def87a5cbbb23b949601e45a5e3cbde56505cb6b main/c/cross-toolchain-base/linux-libc-dev-arm64-cross_6.8.0-25.25cross1_all.deb
e580b964106811c952a0fe39401b36518ca4e651a0306b8d8a9e48cfeb5abc2c main/g/gcc-13-cross/libgcc-13-dev-arm64-cross_13.3.0-6ubuntu2~24.04.2cross1_all.deb
757f5d2bbbef6f07872d03158597a37b61f9ddefe2933aea49fa0180225e3982 main/g/gcc-13-cross/libstdc++-13-dev-arm64-cross_13.3.0-6ubuntu2~24.04.2cross1_all.deb
72943f10fb2fa2e03f1b6af8a0ddd5982b73e3aae6bb576ca41ca408a4db3ff1 main/g/gcc-14-cross/libstdc++6-arm64-cross_14.2.0-4ubuntu2~24.04.2cross1_all.deb
4ea5a1370818a754b0a1a8af4b80be0e90bf30c7d5e3e569bd91c6da2aa0df6e main/g/gcc-14-cross/libgcc-s1-arm64-cross_14.2.0-4ubuntu2~24.04.2cross1_all.deb
f55e603fcebde493eab0b54acd1103df038e99399761e5ae1d9fa8f03c0db9ff universe/q/qemu/qemu-user_8.2.2+ds-0ubuntu1.20_amd64.deb
LIST
touch complete; mv "$part" "$BENCH/arm64"; echo "$BENCH/arm64: $(du -sh "$BENCH/arm64" | cut -f1)"
