// Step 2: Play, take a gift, Stop, delete the files, Play, in one editor.
using System;
using System.Collections;
using System.IO;
using EventSample;
using UnityEngine;
// Beside it in the project: the host of samples/scripts, files.wasm of the package and the template daily, all in Resources.
public class Six : MonoBehaviour
{
    public static bool Done;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Begin() { Done = false; new GameObject("Six").AddComponent<Six>(); }
    IEnumerator Start()
    {
        var on = new GameObject("Game"); on.SetActive(false);
        var game = on.AddComponent<DemoGame>();
        game.module = Resources.Load<PocketWasm.WasmFile>("daily"); game.about = Resources.Load<TextAsset>("daily-about"); game.anyTime = true;
        on.SetActive(true);
        yield return new WaitForSeconds(2);
        string file = Path.Combine(Application.persistentDataPath, "events");
        Debug.Log("SIX before: coins " + game.Coins + ", the gift is " + (Asks(game) ? "there" : "NOT there") + ", files " + (Directory.Exists(file) ? Directory.GetFiles(file).Length : 0));
        // The first button of the window, as a finger does it.
        for (int i = 0; i < 5 && Asks(game); i++) { Press(game); yield return new WaitForSeconds(0.5f); }
        Debug.Log("SIX after: coins " + game.Coins + ", files " + (Directory.Exists(file) ? Directory.GetFiles(file).Length : 0));
        Done = true;
    }
    static readonly System.Reflection.BindingFlags all = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
    static object Of(DemoGame g, string name) { return typeof(DemoGame).GetField(name, all).GetValue(g); }
    static bool Asks(DemoGame g) { return Of(g, "window") != null || Of(g, "view") != null; }
    static void Press(DemoGame g)
    {
        if (Of(g, "window") != null) { var a = (Action<int>)Of(g, "answer"); typeof(DemoGame).GetField("window", all).SetValue(g, null); a(0); }
        else Debug.Log("SIX a view of building blocks, not pressed");
    }
}
