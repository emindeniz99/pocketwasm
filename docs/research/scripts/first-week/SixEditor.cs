using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
[InitializeOnLoad]
public static class SixEditor
{
    static int Round { get { return SessionState.GetInt("six", 0); } set { SessionState.SetInt("six", value); } }
    static double wait;
    static SixEditor() { Application.logMessageReceived += (t, s, k) => { if (k != LogType.Log && Round > 0) Debug.Log("SIX console " + k + (EditorApplication.isPlaying ? "" : ", after Stop") + ": " + t.Split('\n')[0]); }; if (Round > 0) EditorApplication.update += Step; Debug.Log("SIX a new domain"); }
    static string Folder { get { return Path.Combine(Application.persistentDataPath, "events"); } }
    public static void Go()
    {
        Debug.Log("SIX Enter Play Mode of a new project: options " + (EditorSettings.enterPlayModeOptionsEnabled ? EditorSettings.enterPlayModeOptions.ToString() : "off"));
        if (Directory.Exists(Folder)) Directory.Delete(Folder, true);
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        Round = 1; EditorApplication.update += Step; EditorApplication.EnterPlaymode();
    }
    static void Step()
    {
        if (EditorApplication.timeSinceStartup < wait) return;
        if (EditorApplication.isPlaying) { if (Six.Done) { Six.Done = false; EditorApplication.ExitPlaymode(); wait = EditorApplication.timeSinceStartup + 1; } return; }
        if (EditorApplication.isPlayingOrWillChangePlaymode || Six.Done) return;
        if (Round == 2 || Round == 3) { }
        if (Round >= 3) { Round = 0; EditorApplication.Exit(0); return; }
        if (wait == 0) return;
        Round++;
        if (Round == 2) { Directory.Delete(Folder, true); Debug.Log("SIX the folder events is deleted"); }
        else { Debug.Log("SIX once more, the files stay"); }
        wait = EditorApplication.timeSinceStartup + 1; EditorApplication.EnterPlaymode();
    }
}
