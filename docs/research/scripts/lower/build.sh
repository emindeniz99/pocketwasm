set -euo pipefail
P="$(cd "$(dirname "$0")/../../../.." && pwd)"; . $P/bench/common.sh; export OPT="${OPT:--O3}"
lang="$P/plugins/languages"
for kind in plain lowered; do
  dll="$(mktemp -d "$BENCH/build/dll.XXXX")"; library "$dll" "WASM_LOWERED"
  files="$(find "$lang" -name '*.cs' $([ $kind = plain ] || echo -not -name Bridge.cs))"; [ $kind = plain ] || files="$files $HOME/.cache/lower/race/Bridge.cs"
  csc "$dll" -target:library "-out:$dll/Languages.dll" $files
  main=$HOME/.cache/lower/race/Race-$kind.cs; { [ $kind = plain ] || echo '#define LOWERED_BRIDGE'; echo '#define WASM_LOWERED'; cat $HOME/.cache/lower/race/Race.cs; } > $main
  ln -sfn "$(il2cpp race-$kind "$dll" $main Minimal)" $HOME/.cache/lower/race/app-$kind
done
