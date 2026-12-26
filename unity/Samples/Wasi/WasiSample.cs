using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace WasmCore.Samples
{
	/// <summary>
	/// Add it to an empty object and press Play: a program for WASI (greeting.c.txt) prints a line. WASI answers it from the part of the core, a tick in Project Settings > WebAssembly, or from a plugin of 1 KB that
	/// can come from a server. The plugin does not make the game smaller: what C# has to do for it weighs as much as the part of the core. It is for a game whose WASI should change without a new game.
	/// </summary>
	public sealed class WasiSample : MonoBehaviour
	{
		[Tooltip("WASI from the plugin, also when the core has it")] public bool UsePlugin;
		[Tooltip("Where the plugin is, such as https://example.com/wasi.wasm. Empty: the one in Resources")] public string Address = "";

		IEnumerator Start()
		{
			var program = Resources.Load<WasmFile>("greeting");
			byte[] plugin = null;
#if WASM_NO_WASI
			UsePlugin = true;
#endif
			if (UsePlugin)
			{
				if (Address.Length == 0) plugin = Resources.Load<WasmFile>("wasi").Bytes;
				else
					using (UnityWebRequest request = UnityWebRequest.Get(Address))
					{
						yield return request.SendWebRequest();
						if (request.result != UnityWebRequest.Result.Success) { Debug.LogError("The plugin did not load: " + request.error + ": " + Address, this); yield break; }
						plugin = request.downloadHandler.data;
					}
			}
			WasmBehaviour b = WasmBehaviour.Create(gameObject, program);
			b.StartFunction = "_start";
			var line = new StringBuilder();
			// What the game gives stays, so the component does not put the WASI of the core in its place.
			if (plugin != null)
				new WasiPlugin(new Module(plugin))
				{
					Arguments = new[] { "the plugin" },
					// This program prints whole lines, a piece at a time.
					Write = (stream, bytes) => { line.Append(Encoding.UTF8.GetString(bytes)); if (bytes[bytes.Length - 1] == '\n') { Debug.Log(line.ToString().TrimEnd(), this); line.Length = 0; } }
				}.AddTo(b.Imports, new Module(program.Bytes));
		}
	}
}
