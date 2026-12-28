#!/usr/bin/env bash
# play.sh android|ios OUT: the kit of docs/live-game.md on a device, with server.py on this computer: a new version, versions that break in five ways, the way back, everything off, and no server at all. KIT: the project. DEVICE names the device. Each step says what the player should see (the price) and what the app wrote.
set -uo pipefail
kind=$1; out=$2; here="$(cd "$(dirname "$0")" && pwd)"; app=org.wasmtest.live; server=$out/server; live=$server/1; mkdir -p "$live"; port=${PORT:-8765}; wrong=0
serve() { python3 "$here/server.py" "$server" $port & pid=$!; sleep 1; }
publish() { node "$KIT/samples/live-game/publish.mjs" "$live" "$@" > "$out/publish.txt" 2>&1 || { cat "$out/publish.txt"; wrong=$((wrong + 1)); }; }
if [ $kind = android ]; then
  files=/sdcard/Android/data/$app/files; phone() { adb -s "$DEVICE" "$@"; }
  open_() { phone shell am start -n $app/com.unity3d.player.UnityPlayerGameActivity > /dev/null 2>&1; }
  start() { phone shell am force-stop $app; sleep 1; open_; }
  back() { phone shell input keyevent KEYCODE_HOME; sleep 3; open_; }
  said() { phone shell cat $files/log/live.txt 2> /dev/null | tr -d '\r'; }
else
  ctl() { xcrun devicectl device "$@"; }
  start() { ctl process launch --terminate-existing --device "$DEVICE" $app > /dev/null 2>&1; }
  back() { ctl process launch --device "$DEVICE" "$OTHER" > /dev/null 2>&1; sleep 3; ctl process launch --device "$DEVICE" $app > /dev/null 2>&1; }
  said() { ctl copy from --device "$DEVICE" --domain-type appDataContainer --domain-identifier $app --source Documents/log/live.txt --destination "$out/live-now.txt" > /dev/null 2>&1; cat "$out/live-now.txt" 2> /dev/null; }
fi
had=0
sees() { # WHAT PRICE [SECONDS]: the last price that the app wrote since the last look
  local all price; sleep "${3:-7}"; all="$(said)"; price="$(grep -oE 'price [0-9]+' <<< "$all" | tail -1 | cut -c7-)"
  [ "$price" = "$2" ] && echo "ok     $1: $2" || { echo "WRONG  $1: $price in place of $2"; wrong=$((wrong + 1)); }
  tail -n +$((had + 1)) <<< "$all" | cut -c1-330 | sed 's/^/         /'; had=$(wc -l <<< "$all")
}
plugins=$out/../plugins; key=(--percent 100 --key "$out/../key.pem")
trap 'kill $pid 2> /dev/null' EXIT; serve
publish shop 1 $plugins/good.wasm "${key[@]}"; start; sees "the first start: version 1" 100 12
publish shop 2 $plugins/better.wasm "${key[@]}"; back; sees "version 2 is on the server, the game plays on" 100
start; sees "the next start has version 2" 200
publish shop 3 $plugins/traps.wasm "${key[@]}"; back; sleep 3; start; sees "version 3 breaks at its start, version 2 takes its place" 200
start; sees "it breaks a second time" 200
start; sees "the third start leaves it alone" 200
publish shop --back; back; sees "version 3 is taken back" 200
publish shop 4 $plugins/later.wasm "${key[@]}"; back; sleep 3; start; sees "version 4 breaks in a frame" 200
publish shop --back; back; sees "taken back while it plays" 200
publish shop 5 $plugins/forever.wasm "${key[@]}"; back; sleep 3; start; sees "version 5 never ends" 200 12
publish shop --back; publish shop 6 $plugins/memory.wasm "${key[@]}"; back; sleep 3; start; sees "version 6 takes all memory" 200 12
publish shop --back; publish shop 7 $plugins/best.wasm "${key[@]}"; cp "$live/shop.7.wasm" "$out/shop.7.wasm"
python3 -c 'import sys; p=sys.argv[1]; b=bytearray(open(p,"rb").read()); b[-3]^=1; open(p,"wb").write(b)' "$live/shop.7.wasm"; back; sleep 3; start; sees "version 7 has a changed byte" 200
cp "$out/shop.7.wasm" "$live/shop.7.wasm"; start; sees "the right file of version 7" 300
publish shop --off; back; sees "off, while it plays: the price without the plugin" 10
publish shop --on; start; sees "on again: this start only hears of it" 10; start; sees "and the next one has it" 300
kill $pid; sleep 1; start; sees "no server" 300 12
serve; echo '{"off":true}' > "$live/live.json"; back; sees "the one line that somebody writes at night" 10
echo "reports:"; node "$KIT/tools/scripts/reports.mjs" "$server/failed.txt" 2>&1 | cut -c1-300; echo "$wrong wrong"
