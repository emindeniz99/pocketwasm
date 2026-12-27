# The life of a scene in a real Unity

1. A project with the package, `test/AttackGuests2/scene/SceneLife.cs` and `LifeModule.cs`, and `LifeDrive.cs` from here in `Assets`, `LifeEditor.cs` in `Assets/Editor`, and the module `com.unity.modules.unitywebrequest`.
2. `python3 server.py 8190`, a server that sends slowly. It listens on this computer only.
3. `Unity -batchmode -projectPath PROJECT -executeMethod LifeEditor.All -logFile LOG`, without `-quit`. The lines `LIFE`, `DRIVE` and `EDITOR` of the log say what came.
4. For a phone: `-quit -buildTarget Android -executeMethod LifeEditor.Android`, `adb reverse tcp:8190 tcp:8190`, and `adb shell am start -n org.wasmtest.life/com.unity3d.player.UnityPlayerGameActivity -e unity "'-life sleep'"`, or `tests`, or `leave`. With `sleep`, press Home after 15 seconds and come back after two minutes.
