#!/usr/bin/env bash
# make.sh PROJECT: writes a Unity project that builds the games of the demo page and the event demo, as one build for two pages: the package, its samples Script games, Windows and Event demo, the web page around the games, and the script that builds it. PROJECT is a new folder. Nothing of Unity is in it.
# UNITY_VERSION=6000.3.1f1: the version of Unity that will open it, in place of that of the last build. UGUI=1.0.0: for 2022.3, whose Unity UI has that version.
# Needs Node 18 or later. unity/MAC.md says what comes next.
set -euo pipefail
case "${1:-}" in ''|-*) sed -n '2,/^set/s/^# \?//p' "$0" | sed '$d'; exit 2 ;; esac
here="$(cd "$(dirname "$0")" && pwd)"; root="$here/../../.."
[ ! -e "$1" ] || { echo "$1 is there already" >&2; exit 1; }
mkdir -p "$1/Assets/Samples" "$1/Assets/WebGLTemplates" "$1/Assets/Editor" "$1/Packages" "$1/ProjectSettings"; to="$(cd "$1" && pwd)"; package="$to/Packages/com.emindeniz99.pocketwasm"
node "$root/unity/stage.mjs" "$package" > /dev/null
for one in ScriptGames Windows EventDemo; do cp -R "$package/Samples~/$one"{,.meta} "$to/Assets/Samples/"; done
mv "$to/Assets/Samples/ScriptGames/WebPage~" "$to/Assets/WebGLTemplates/ScriptGames"
cp "$here/DemoPage.cs" "$to/Assets/"; cp "$here/Editor/DemoBuild.cs" "$to/Assets/Editor/"
cat > "$to/Packages/manifest.json" <<M
{ "dependencies": { "com.unity.ugui": "${UGUI:-2.0.0}", "com.unity.modules.animation": "1.0.0", "com.unity.modules.assetbundle": "1.0.0", "com.unity.modules.audio": "1.0.0", "com.unity.modules.imgui": "1.0.0", "com.unity.modules.jsonserialize": "1.0.0", "com.unity.modules.physics": "1.0.0", "com.unity.modules.ui": "1.0.0", "com.unity.modules.unitywebrequest": "1.0.0" } }
M
# Without it Unity takes the project for one of long ago and adds its shop, its analytics and all modules: 13 MB in place of 7.
echo "m_EditorVersion: ${UNITY_VERSION:-6000.6.7f1}" > "$to/ProjectSettings/ProjectVersion.txt"
echo "$to: $(find "$to" -name '*.cs' | wc -l | tr -d ' ') sources, engine $(git -C "$root" log -1 --format='%h of %cs' 2> /dev/null || echo unknown)"
