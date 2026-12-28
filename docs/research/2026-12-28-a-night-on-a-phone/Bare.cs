// The same app without one line of WebAssembly: it asks for 60 frames a second and moves a cube. bare.sh puts it away and brings it back, again and again. One line for each return goes into log/bare.tsv.
// With "returns" the whole app of the night runs, and this only writes the lines (log/returns.tsv). With "still" nobody puts it away: a line for each minute says what Unity's own memory is, the first 20 minutes without a new scene, then with one each minute (log/still.tsv).
#if WASM_GUESTS
using System;
using System.IO;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.SceneManagement;

public sealed class Bare : MonoBehaviour
{
    readonly float[] frames = new float[180];
    int count = -10,
        returns;
    string first = "";
    public static string Mode = "bare";
    int minutes;
    Transform cube;

    static string Rate()
    {
        return Screen.currentResolution.refreshRateRatio.value.ToString("F2");
    }

    void Awake()
    {
        if (Mode == "returns")
            return;
        Application.targetFrameRate = 60;
        Screen.sleepTimeout = SleepTimeout.NeverSleep;
        Screen.brightness = 0.01f;
        Directory.CreateDirectory(Path.Combine(Application.persistentDataPath, "log"));
        cube = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
        DontDestroyOnLoad(cube.gameObject);
    }

    void OnApplicationPause(bool isPaused)
    {
        if (isPaused)
            return;
        returns++;
        count = -10;
        first = Rate();
    }

    void Write(string text)
    {
        File.AppendAllText(Path.Combine(Application.persistentDataPath, "log", Mode + ".tsv"), DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss") + "\t" + text + "\n");
    }

    void Update()
    {
        if (cube != null)
            cube.Rotate(0, 1, 0);
        if (Mode == "still")
        {
            if (Time.realtimeSinceStartup < (minutes + 1) * 60)
                return;
            minutes++;
            Write("minute=" + minutes + "\tframes=" + Time.frameCount + "\tUnity=" + Profiler.GetTotalAllocatedMemoryLong());
            if (minutes >= 20)
                SceneManager.LoadSceneAsync("Scene" + minutes % 3, LoadSceneMode.Single);
            return;
        }
        if (count >= 0 && count < frames.Length)
            frames[count] = Time.unscaledDeltaTime * 1000;
        if (++count != frames.Length)
            return;
        Array.Sort(frames);
        Write("return=" + returns + "\tmedian=" + frames[90].ToString("F3") + "\tlongest=" + frames[179].ToString("F3") + "\tscreen at the return=" + first + "\tscreen now=" + Rate() + "\tasked=" + Application.targetFrameRate);
    }
}
#endif
