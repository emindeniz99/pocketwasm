#!/usr/bin/env bash
# make.sh small|large PROJECT: writes a Unity project that runs the tests of test/OpenDoor in a player, with the real UnityEngine. All is in Assembly-CSharp, as when a game copies the sample into Assets. Then, with Unity 6000.0 or later, and DOOR_TICKS="$(make.sh ticks small|large)":
#   Unity -batchmode -quit -projectPath PROJECT -buildTarget Android|iOS -executeMethod DoorEditor.Prepare
#   DOOR_LEVEL=Minimal|High DOOR_OUT=door.apk Unity -batchmode -quit -projectPath PROJECT -buildTarget Android|iOS -executeMethod DoorEditor.Build
# DOOR_MODE=stripped with the small one: High without the line that keeps the game. The results go into door.txt in the folder of the app.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; core="${PROJECT:-$(cd "$here/../../.." && pwd)}"; samples="$core/unity/Samples"
ticks() { echo "$(python3 "$core/unity/parts.py" tiny);WASM_GUESTS$([ "$1" = small ] || echo ';DOOR_LARGE')"; }
[ "${1:?small, large or ticks}" != ticks ] || { ticks "$2"; exit; }
[ ! -e "$2" ] || { echo "$2 is there already" >&2; exit 1; }
files="$(FILL=1 "$core/test/OpenDoor/run.sh" | tail -1)"; mkdir -p "$2/Assets/Editor" "$2/Assets/Resources/door" "$2/Packages"; g="$(cd "$2" && pwd)"
node "$core/unity/stage.mjs" "$g/Packages/com.emindeniz99.pocketwasm" > /dev/null
echo '{ "dependencies": { "com.unity.modules.imgui": "1.0.0", "com.unity.modules.jsonserialize": "1.0.0", "com.unity.modules.unitywebrequest": "1.0.0", "com.unity.ugui": "2.0.0" } }' > "$g/Packages/manifest.json"
cp "$samples/OpenDoor/OpenDoor.cs" "$core/test/OpenDoor/Game.cs" "$core/test/AttackAround/Tests.cs" "$here/Door.cs" "$g/Assets/"; cp "$here/DoorEditor.cs" "$g/Assets/Editor/"
[ "$1" = small ] || cp "$samples/OpenDoorLarge/OpenDoorMore.cs" "$samples/OpenDoorLarge/link.xml" "$g/Assets/"
for one in quickjs.wasm lua.wasm later.wasm known.txt {door,later,more}.{js,lua}.txt large.js.txt; do cp "$files/$one" "$g/Assets/Resources/door/$one.bytes"; done
python3 - "$core/test/OpenDoor" "$g/Assets" << 'P'
# The tests as they are, but for what only the stand-in for Unity has. Each piece has to be there, once or as often as said.
import sys
def edit(name, *pairs):
    s = open(sys.argv[1] + "/" + name).read()
    for old, new, times in pairs:
        assert s.count(old) == times, (name, old, s.count(old)); s = s.replace(old, new)
    open(sys.argv[2] + "/" + name, "w").write("#if WASM_GUESTS\n" + s + "\n#endif\n")
edit("Program.cs",
    ("        SceneManager.Roots.Clear();\n", "        Clear();\n", 1),
    ('        SceneManager.Roots.Add(new GameObject("Camera"));\n        SceneManager.Roots.Add(shop);\n', "        made.Add(shop);\n", 1),
    # At once and not at the end of the frame.
    ("UnityEngine.Object.Destroy(shop)", "UnityEngine.Object.DestroyImmediate(shop)", 1))
edit("Large.cs",
    ('''        canvas.transform.Below.Add(window.transform);
        SceneManager.Roots.Add(canvas);
        SceneManager.Kept.Clear();
        SceneManager.Kept.Add(new GameObject("Music"));
''', '''        window.transform.SetParent(canvas.transform);
        made.Add(canvas);
        var music = new GameObject("Music");
        UnityEngine.Object.DontDestroyOnLoad(music);
        made.Add(music);
''', 1),
    ("static void Large()", "static System.Collections.IEnumerator Large()", 1),
    ("static void LargeScripts(", "static System.Collections.IEnumerator LargeScripts(", 1),
    # In Unity what comes after an await runs in the next frame, and a coroutine begins at once.
    ("System.Threading.Thread.Sleep(5)", "yield return null", 1), ("System.Threading.Thread.Sleep(2)", "yield return null", 1),
    ("        MonoBehaviour.Frame();\n        string first", "        string first", 1), ("MonoBehaviour.Frame();", "yield return null;", 3),
    # Whether an address was opened shows on the screen here.
    ('Application.Opened + Get(app, "version")', 'Get(app, "version")', 1))
P
echo "$g"
