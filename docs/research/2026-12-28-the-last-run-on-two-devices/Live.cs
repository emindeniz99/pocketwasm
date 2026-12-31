#if WASM_GUESTS
// The kit for a live game on a device, as docs/live-game.md builds it in, and the six functions of the sample Phone.cs out of a script. It writes what a player would see into log/live.txt: the price, each time that it changes. A file "mode" with "phone" in it asks for the six functions.
using System;
using System.Collections;
using System.IO;
using LiveGame;
using UnityEngine;
using PocketWasm;
using PocketWasm.Samples;

public sealed class Live : MonoBehaviour
{
    string log,
        shown;
    ShopPrices shop;
    float longest;

    [RuntimeInitializeOnLoadMethod]
    static void Begin()
    {
        var o = new GameObject("Live");
        DontDestroyOnLoad(o);
        o.AddComponent<Live>();
    }

    void Say(string text)
    {
        File.AppendAllText(log, DateTime.Now.ToString("HH:mm:ss.f") + "  " + text + "\n");
        Debug.Log("LIVE " + text);
    }

    void Awake()
    {
        Application.targetFrameRate = 60;
        Screen.sleepTimeout = SleepTimeout.NeverSleep;
        Directory.CreateDirectory(Path.Combine(Application.persistentDataPath, "log"));
        log = Path.Combine(Application.persistentDataPath, "log", "live.txt");
        int start = PlayerPrefs.GetInt("starts") + 1;
        PlayerPrefs.SetInt("starts", start);
        Say("START " + start);
        Application.logMessageReceived += (text, stack, type) =>
        {
            if (type != LogType.Log)
                Say("  " + type + ": " + text.Replace("\n", " / "));
        };
        string[] where = Resources.Load<TextAsset>("where").text.Split('\n');
        var plugins = new GameObject("Plugins").AddComponent<LivePlugins>();
        plugins.Address = where[0].Trim() + "1/";
        plugins.Reports = where[0].Trim() + "failed";
        plugins.PublicKey = where[1].Trim();
        shop = plugins.gameObject.AddComponent<ShopPrices>();
        shop.Live = plugins;
    }

    IEnumerator Start()
    {
        string mode = Path.Combine(Application.persistentDataPath, "mode");
        if (!File.Exists(mode) || !File.ReadAllText(mode).StartsWith("phone"))
            yield break;
        yield return new WaitForSecondsRealtime(3);
        var scripts = new ScriptHost().Give(new Phone());
        // As the sample JavaScript does it, with nothing but the tick One class for all guests on top of Tiny.
        WasmBehaviour quickjs = WasmBehaviour.Create(gameObject, Resources.Load<WasmFile>("quickjs"));
        scripts.AddTo(quickjs.Imports);
        bool isReady = false;
        quickjs.Started += x =>
        {
            scripts.First(x.Instance);
            isReady = true;
        };
        for (float end = Time.realtimeSinceStartup + 10; !isReady && Time.realtimeSinceStartup < end; )
            yield return null;
        if (!isReady)
        {
            Say("PHONE WRONG the engine did not start: " + quickjs.Error);
            yield break;
        }
        foreach (
            string script in new[]
            {
                "phone.language",
                "phone.battery",
                "phone.network",
                "phone.copy('friend-code-4711 äöü'); 'copied'",
                "phone.vibrate(); 'vibrated'",
                "try { phone.open('http://example.com'); 'OPENED' } catch (e) { 'refused: ' + e.message }",
                "try { phone.open('tel:123'); 'OPENED' } catch (e) { 'refused: ' + e.message }",
            }
        )
        {
            try
            {
                Say("PHONE " + script + " => " + scripts.Run(script));
            }
            catch (Exception e)
            {
                Say("PHONE WRONG " + script + " => " + e.Message);
            }
            yield return new WaitForSecondsRealtime(1);
        }
        // Does it really shake? The sensor of the phone says so: how far its value goes from its mean, lying still and then while it vibrates.
        for (int turn = 0; turn < 6; turn++)
        {
            if (turn % 2 == 1)
                scripts.Run("phone.vibrate()");
            Vector3 sum = Vector3.zero;
            var all = new System.Collections.Generic.List<Vector3>();
            for (float end = Time.realtimeSinceStartup + 0.45f; Time.realtimeSinceStartup < end; )
            {
                yield return null;
                all.Add(Input.acceleration);
                sum += Input.acceleration;
            }
            float most = 0;
            foreach (Vector3 one in all)
                most = Mathf.Max(most, (one - sum / all.Count).magnitude);
            Say("PHONE the sensor " + (turn % 2 == 1 ? "while it vibrates: " : "at rest: ") + (most * 1000).ToString("F1") + " thousandths of g");
            yield return new WaitForSecondsRealtime(0.8f);
        }
        Say("PHONE to paste: " + GUIUtility.systemCopyBuffer);
        yield return new WaitForSecondsRealtime(4);
        scripts.Run("phone.open('https://example.com')");
        Say("PHONE opened");
    }

    void OnApplicationPause(bool isPaused)
    {
        if (log != null)
            Say(isPaused ? "away" : "here");
    }

    void Update()
    {
        if (Time.frameCount > 10)
            longest = Mathf.Max(longest, Time.unscaledDeltaTime);
        string now = shop.Price(1) + "";
        if (now == shown)
            return;
        Say("price " + now + ", longest frame so far " + (longest * 1000).ToString("F0") + " ms");
        shown = now;
    }

    void OnGUI()
    {
        GUI.matrix = Matrix4x4.Scale(Vector3.one * (Screen.height / 500f));
        GUILayout.Label("price " + shown);
    }
}
#endif
