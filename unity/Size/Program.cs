// What ticks.sh measures: a game with a component of its own that asks a server for something, as most games do (not with NO_WEB), and with WASM also with a WebAssembly component that it makes, gives a function and calls. The rest is what the component uses by itself.
using System;
using UnityEngine;
#if WASM
using WasmCore;
#endif

public class Own : MonoBehaviour
{
    void Update()
    {
        transform.position += new Vector3(Time.deltaTime, 0, 0);
    }
}

static class Program
{
    static void Main()
    {
        try
        {
            new GameObject().AddComponent<Own>();
#if !NO_WEB
            var request = UnityEngine.Networking.UnityWebRequest.Get("https://example.com/scores");
            request.SendWebRequest().completed += x =>
                Debug.Log(request.result + " " + request.error + request.downloadHandler.data.Length);
#endif
#if WASM
            WasmBehaviour b = WasmBehaviour.Create(new GameObject(), Resources.Load<WasmFile>("a"));
            b.FrameFunction = "update";
            b.Imports.Add("game", "say", "ii:", c =>
            {
                Debug.Log(c.Text(0));
                return 0;
            });
#if WASM_BROWSER
            var file = new Module(new byte[8]);
            if (!Browser.Use(file, out string why))
                Debug.Log(why);
#endif
            b.Started += x => Debug.Log(x.Call("add", 2, 3));
#if !WASM_NO_SNAPSHOTS
            b.Make = (module, imports, store) =>
                Instance.Continue(new Instance(module, imports).Save(), module, imports, store);
#endif
#endif
        }
        catch (Exception e)
        {
            Console.WriteLine(e.GetType().Name);
        }
    }
}
