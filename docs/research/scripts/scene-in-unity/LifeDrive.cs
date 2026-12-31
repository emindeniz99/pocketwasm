// Starts one of the steps in a player or in Play Mode: tests, leave, sleep or frame. In a player it stands behind -life, in the editor LifeEditor.cs says it.
using System;
using System.Collections;
using System.Reflection;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;
using PocketWasm;

public class LifeDrive : MonoBehaviour
{
    static string want = "";
    float last;

    static void Say(string text)
    {
        Debug.Log("DRIVE " + Time.realtimeSinceStartup.ToString("F1") + " s " + text);
    }

    [RuntimeInitializeOnLoadMethod]
    static void Begin()
    {
        Application.SetStackTraceLogType(LogType.Log, StackTraceLogType.None);
#if UNITY_EDITOR
        want = UnityEditor.SessionState.GetString("life.want", "");
#else
        string[] given = Environment.GetCommandLineArgs();
        int at = Array.IndexOf(given, "-life");
        want = at < 0 ? "tests" : given[at + 1];
#endif
        var o = new GameObject("drive");
        DontDestroyOnLoad(o);
        o.AddComponent<LifeDrive>();
    }

    static WasmBehaviour Slow(string name)
    {
        var b = new GameObject(name).AddComponent<WasmBehaviour>();
        b.Source = WasmSource.Url;
        b.Place = "http://127.0.0.1:8190/" + name;
        b.TimeoutSeconds = 60;
        return b;
    }

    static string Bytes(WasmBehaviour b)
    {
        var r = (UnityWebRequest)typeof(WasmBehaviour).GetField("download", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(b);
        return r == null ? "no download" : r.downloadedBytes + " bytes";
    }

    IEnumerator Start()
    {
        Screen.sleepTimeout = SleepTimeout.NeverSleep;
        Say("begins " + want + ", " + Application.platform + ", Unity " + Application.unityVersion);
        if (want == "tests")
        {
            SceneLife.IsDone = false;
            new GameObject("life").AddComponent<SceneLife>();
            while (!SceneLife.IsDone)
                yield return null;
        }
        if (want == "frame")
        {
            WasmBehaviour b = WasmBehaviour.Create(new GameObject("frame"), Asset());
            b.FrameFunction = "frame";
            b.Imports.Add("game", "tell", "i:", c => 0);
            b.Imports.Add("game", "ask", ":i", c => 0);
            yield break;
        }
        if (want == "leave")
        {
            Scene first = SceneManager.GetActiveScene(), scene = SceneManager.CreateScene("left");
            SceneManager.SetActiveScene(scene);
            Slow("left");
            SceneManager.SetActiveScene(first);
            yield return new WaitForSecondsRealtime(5);
            yield return SceneManager.UnloadSceneAsync(scene);
            Say("the scene is gone");
            yield return new WaitForSecondsRealtime(75);
        }
        if (want == "sleep")
        {
            // Beside the component a bare request without a timeout: does the connection live on?
            UnityWebRequest bare = UnityWebRequest.Get("http://127.0.0.1:8190/bare");
            bare.SendWebRequest();
            WasmBehaviour b = Slow("component");
            float began = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - began < 230)
            {
                yield return new WaitForSecondsRealtime(5);
                Say("component: " + Bytes(b) + ", error " + (b.Error ?? "none") + "; bare: " + bare.downloadedBytes + " bytes, " + bare.result + " " + bare.error);
            }
            bare.Abort();
        }
        Say("END " + want);
    }

    void OnApplicationPause(bool paused)
    {
        Say(paused ? "goes to sleep, " + DateTime.UtcNow.ToString("HH:mm:ss") : "is awake, " + DateTime.UtcNow.ToString("HH:mm:ss"));
    }

    static WasmFile Asset()
    {
        var file = ScriptableObject.CreateInstance<WasmFile>();
        file.name = "life";
        typeof(WasmFile).GetField("bytes", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(file, Convert.FromBase64String(LifeModule.Base64));
        return file;
    }
}
