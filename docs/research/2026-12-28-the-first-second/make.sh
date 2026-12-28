#!/usr/bin/env bash
# make.sh PROJECT: writes the Unity project of First.cs into a new folder: that of the night on a phone, with another app in it. Then, with Unity 6000.0 or later:
#   Unity -batchmode -quit -projectPath PROJECT -buildTarget Android -executeMethod FirstEditor.Prepare
#   NIGHT_ID=org.wasmtest.first NIGHT_OUT=first.apk Unity -batchmode -quit -projectPath PROJECT -buildTarget Android -executeMethod NightEditor.Android
# Install the app and start first.sh on the phone.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; night="${NIGHT:-$here/../2026-12-28-a-night-on-a-phone}"
bash "$night/make.sh" "${1:?make.sh PROJECT}" > /dev/null; g="$(cd "$1" && pwd)"
rm "$g"/Assets/{Night,Bare,Parts}.cs; cp "$here/First.cs" "$g/Assets/"; cp "$here/FirstEditor.cs" "$g/Assets/Editor/"
python3 "$here/marks.py" "$g/Assets/Game"
# NIGHT_DEVELOPMENT=1 makes a development build, which has the markers of Unity's profiler.
sed -i.old 's/BuildOptions.None/Environment.GetEnvironmentVariable("NIGHT_DEVELOPMENT") == "1" ? BuildOptions.Development : BuildOptions.None/' "$g/Assets/Editor/NightEditor.cs"; rm "$g/Assets/Editor/NightEditor.cs.old"
cp "$g/Assets/Resources/events/chest.png" "$g/Assets/Resources/chest-file.bytes"
sed -i.old 's/"com.unity.modules.animation"/"com.unity.ugui": "2.0.0", "com.unity.modules.animation"/' "$g/Packages/manifest.json"; rm "$g/Packages/manifest.json.old"
python3 - "$g/Assets/Resources/events/ping.wav" <<'P'
import math, struct, sys, wave
with wave.open(sys.argv[1], "wb") as w:
    w.setparams((1, 2, 22050, 0, "NONE", ""))
    w.writeframes(b"".join(struct.pack("<h", int(9000 * math.sin(i / 8) * (1 - i / 4410))) for i in range(4410)))
P
echo "$g"
