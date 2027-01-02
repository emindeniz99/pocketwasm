#!/usr/bin/env bash
# run.sh android|ios|simulator PROJECT OUT: builds the app of make.sh when PROJECT has no build yet, installs it, starts it, starts it again whenever it has ended, and copies its report and pictures into the folder OUT. Ends with 1 when a part is wrong.
# The last lines are what the report says of the faults in known.txt: a fault of others that is gone, or a new one, is news. ./phones.py does all of it for each Unity and each device that is there.
# UNITY: the program of the editor, such as /Applications/Unity/Hub/Editor/6000.3.27f2/Unity.app/Contents/MacOS/Unity. MINUTES: how long it waits, 60 without it. ONLY_BUILD=1: ends behind the build of Unity.
# android: SERIAL names the phone, as "adb devices" shows it. Do not run Unity beside it, whose adb cuts the connection.
# ios: DEVICE and TEAM name the iPad or iPhone and the team that signs, and Xcode has to be signed in. APP is another id for the app than com.example.wasmtrial, here and at the build.
# simulator: DEVICE names the simulator, which has to be on. It needs no team, and Unity 2022.3 or later on a Mac with a chip of Apple.
set -euo pipefail
case "${1:-}" in android|ios|simulator) ;; *) sed -n '2,/^set/s/^# \?//p' "$0" | sed '$d'; exit 2 ;; esac
[ $# = 3 ] || { echo "run.sh $1 PROJECT OUT" >&2; exit 2; }
kind=$1; project="$(cd "$2" && pwd)"; mkdir -p "$3"; out="$(cd "$3" && pwd)"; app=com.example.wasmtrial; [ $kind != ios ] || app="${APP:-$app}"; pause="${PAUSE:-10}"; most=$((${MINUTES:-60} * 6)); starts=0
case $kind in android) built="$project/trial.apk"; method=Android; target=Android ;; ios) built="$project/trial-ios"; method=Ios; target=iOS ;; simulator) built="$project/trial-simulator"; method=Simulator; target=iOS ;; esac
if [ ! -e "$built" ]; then
  # Without this file Unity takes the project for a new one and adds its usual packages, 47 in place of 9.
  version="$(grep -oE '[0-9]+\.[0-9]+\.[0-9]+[abfp][0-9]+' <<< "${UNITY:?names the program of the editor}" | tail -1)" || version="$("$UNITY" -version | tail -1)"
  [ -e "$project/ProjectSettings/ProjectVersion.txt" ] || { mkdir -p "$project/ProjectSettings"; echo "m_EditorVersion: $version" > "$project/ProjectSettings/ProjectVersion.txt"; }
  "${UNITY:?names the program of the editor}" -batchmode -quit -projectPath "$project" -buildTarget $target -executeMethod TrialBuild.$method -logFile "$out/build.log" || { grep -m 20 -E "error CS|TRIAL BUILD|Error" "$out/build.log"; exit 1; }
  grep "TRIAL BUILD" "$out/build.log"
fi
[ -z "${ONLY_BUILD:-}" ] || exit 0
if [ $kind = android ]; then
  : "${SERIAL:?names the phone}"; phone() { adb -s "$SERIAL" "$@"; }; files="/sdcard/Android/data/$app/files/trial"
  phone install -r "$built" > /dev/null; phone shell pm clear $app > /dev/null || true; phone logcat -c
  start() { phone shell am start -n "$(phone shell cmd package resolve-activity --brief $app | tail -1 | tr -d '\r')" > /dev/null; }
  ended() { [ -z "$(phone shell pidof $app | tr -d '\r')" ]; }
  state() { phone shell cat "$files/state.txt" 2> /dev/null | tr -d '\r' || true; }
  # Without "work", what the tests wrote: thousands of files, for which adb takes minutes.
  fetch() { mkdir -p "$out/trial"; for one in $(phone shell ls "$files" | tr -d '\r' | grep -vx work); do phone pull "$files/$one" "$out/trial/" > /dev/null 2>&1 || true; done; cp "$out"/trial/*.png "$out/" 2> /dev/null || true; cp "$out/trial/report.txt" "$out/" || phone logcat -d -v raw -s Unity | sed -n 's/^TRIAL //p' > "$out/report.txt"; phone logcat -d -s Unity AndroidRuntime DEBUG > "$out/log.txt"; }
else
  : "${DEVICE:?names the device}"; sdk=iphoneos; signs=(CODE_SIGN_STYLE=Automatic "DEVELOPMENT_TEAM=${TEAM:-}" -allowProvisioningUpdates)
  if [ $kind = simulator ]; then sdk=iphonesimulator; signs=(ARCHS=arm64); else : "${TEAM:?names the team}"; fi
  # The fault no-scene of known.txt: such an app ends at its start, and an hour goes by until somebody knows it. A project of Unity 7 has the file elsewhere and its scene in Swift.
  if [ "$(xcrun --sdk $sdk --show-sdk-version | cut -d. -f1)" -ge 27 ] && [ -e "$built/Info.plist" ] && ! grep -q UIApplicationSceneManifest "$built/Info.plist"; then
    echo "NO SCENE in $built: with the SDK of iOS 27 its app ends at its start. unity/README.md says how to add one; then start this again" >&2; exit 3
  fi
  # With id=, because the generic destination can sign with a profile that lacks the device.
  # Unity-iPhone.xcodeproj, and from Unity 7 on it has the name of the product, as the scheme has.
  for xcode in "$built"/*.xcodeproj; do :; done
  xcodebuild -project "$xcode" -scheme "$(basename "$xcode" .xcodeproj)" -configuration Release -sdk $sdk -destination "id=$DEVICE" -derivedDataPath "$built-build" "${signs[@]}" build > "$out/xcode.log" || { tail -30 "$out/xcode.log"; exit 1; }
  if [ $kind = simulator ]; then
    xcrun simctl uninstall "$DEVICE" $app > /dev/null 2>&1 || true
    xcrun simctl install "$DEVICE" "$built-build"/Build/Products/Release-iphonesimulator/*.app
    copy() { cp "$(xcrun simctl get_app_container "$DEVICE" $app data)/Documents/trial/$1" "$2" 2> /dev/null; }
    launch() { xcrun simctl launch --terminate-running-process "$DEVICE" $app > /dev/null 2>&1; }
  else
    xcrun devicectl device uninstall app --device "$DEVICE" $app > /dev/null 2>&1 || true
    xcrun devicectl device install app --device "$DEVICE" "$built-build"/Build/Products/Release-iphoneos/*.app > /dev/null
    copy() { xcrun devicectl device copy from --device "$DEVICE" --domain-type appDataContainer --domain-identifier $app --source "Documents/trial/$1" --destination "$2" > /dev/null 2>&1; }
    launch() { xcrun devicectl device process launch --terminate-existing --device "$DEVICE" $app > /dev/null 2>&1; }
  fi
  # The first start after another one can fail while the old app still ends.
  start() { for _ in 1 2 3; do launch && return; sleep 3; done; echo "the app does not start" >&2; exit 1; }
  # It counts in a file as long as it lives.
  before=""; same=0
  ended() { local now; copy alive.txt "$out/alive.txt" || true; now="$(cat "$out/alive.txt" 2> /dev/null || true)"; [ "$now" = "$before" ] && same=$((same + 1)) || same=0; before="$now"; [ $same -ge 3 ]; }
  state() { copy state.txt "$out/state.txt" || true; cat "$out/state.txt" 2> /dev/null || true; }
  fetch() { copy report.txt "$out/report.txt"; for name in offer-0 offer-1 daily-1 daily-2 daily-3 daily-7 wheel-1 wheel-2 questions-1 questions-2 questions-3 questions-5 hunt-1 hunt-2 hunt-3 hunt-8; do copy $name.png "$out/$name.png" || true; done; }
fi
# The report, and below it what is news in the faults of others.
says() { cat "$out/report.txt"; echo "== the faults of known.txt"; grep -E "^WRONG fault|^by hand:|^known faults:" "$out/report.txt" || echo "the part known-faults did not run"; }
start; echo "started"
for ((i = 0; i < most; i++)); do
  sleep "$pause"; now="$(state)"
  [ "$(tail -1 <<< "$now")" != end ] || { fetch; says; tail -1 "$out/report.txt" | grep -q ', 0 wrong'; exit; }
  if ended; then
    starts=$((starts + 1)); echo "it ended in: $(tail -1 <<< "$now"). Start $((starts + 1))"
    [ $starts -lt 15 ] || { fetch; echo "it ends too often" >&2; exit 1; }
    start; same=0; sleep "$pause"
  fi
done
fetch; echo "no end after ${MINUTES:-60} minutes: $out/report.txt" >&2; exit 1
