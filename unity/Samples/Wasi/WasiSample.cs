using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace WasmCore.Samples
{
    /// <summary>
    /// Add it to an empty object and press Play: a program for WASI (greeting.c.txt) prints a line. WASI answers it from the part of the core, a tick in Project Settings > WebAssembly, or from a plugin of 4 KB that
    /// can come from a server (wasi.c.txt). The plugin needs the class Services, another tick, and files.wasm of the package. With a Folder that class gives a program files too, and WASI can change without a new game.
    /// </summary>
    public sealed class WasiSample : MonoBehaviour
    {
        [Tooltip("WASI from the plugin, also when the core has it")]
        public bool UsePlugin;

        [Tooltip("Where the plugin is, such as https://example.com/wasi.wasm. Empty: the one in Resources")]
        public string Address = "";
#if !WASM_NO_SERVICES
        Services services;

        // The system may end a game in the background without a word. What the program wrote into files and did not close is on the disk then.
        void OnApplicationPause(bool pauses)
        {
            if (pauses)
                services?.Flush();
        }

        void OnDestroy()
        {
            services?.Close();
        }
#endif

        IEnumerator Start()
        {
            var program = Resources.Load<WasmFile>("greeting");
            byte[] plugin = null;
#if WASM_NO_WASI
            UsePlugin = true;
#endif
            if (UsePlugin)
            {
                if (Address.Length == 0)
                    plugin = Resources.Load<WasmFile>("wasi").Bytes;
                else
                    using (UnityWebRequest request = UnityWebRequest.Get(Address))
                    {
                        yield return request.SendWebRequest();
                        if (request.result != UnityWebRequest.Result.Success)
                        {
                            Debug.LogError("The plugin did not load: " + request.error + ": " + Address, this);
                            yield break;
                        }
                        plugin = request.downloadHandler.data;
                    }
            }
            WasmBehaviour b = WasmBehaviour.Create(gameObject, program);
            b.StartFunction = "_start";
            var line = new StringBuilder();
            if (plugin == null)
                yield break;
#if !WASM_NO_SERVICES
            services = new Services
            {
                Files = new Module(Resources.Load<WasmFile>("files").Bytes),
                Arguments = new[] { "the plugin" },
                // This program prints whole lines, a piece at a time.
                Write = (stream, bytes) =>
                {
                    line.Append(Encoding.UTF8.GetString(bytes));
                    if (bytes[bytes.Length - 1] == '\n')
                    {
                        Debug.Log(line.ToString().TrimEnd(), this);
                        line.Length = 0;
                    }
                },
            };
            // The plugin works in the memory of the program, so it comes after it and is linked then.
            b.Make = (module, imports, store) =>
            {
                imports.MissingFunctionsTrap = true;
                var made = new Instance(module, imports, store);
                made.Link(
                    "wasi_snapshot_preview1",
                    new Instance(
                        new Module(plugin),
                        services.AddTo(new Imports().Add("env", "memory", made.Export("memory"))),
                        store
                    )
                );
                return made;
            };
#else
            Debug.LogError(
                "The plugin needs the class Services: Project Settings > WebAssembly, tick \"Services\"",
                this
            );
#endif
        }
    }
}
