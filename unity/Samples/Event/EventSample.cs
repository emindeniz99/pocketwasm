// The .asmdef beside this file sets WASM_SAMPLE_UI when the project has the package Unity UI. A project that was made from the command line has none.
#if WASM_SAMPLE_UI
using System;
using System.Collections;
using System.Globalization;
using UnityEngine;
using UnityEngine.Networking;
using WasmCore.Scripts;

namespace WasmCore.Samples
{
	/// <summary>
	/// Add it to an empty object and press Play: a weekend offer from a TypeScript file (offer.ts.txt), which JZ compiled to WebAssembly. The team changes the script on the server and players get the new event without
	/// a new game. The script knows only the functions of game.d.ts.txt; EventGame.cs has them for this game.
	/// </summary>
	public sealed class EventSample : MonoBehaviour
	{
		[Tooltip("Where the module is, such as https://example.com/weekend.wasm. Empty: the one in Resources")] public string Address = "";
		[Tooltip("The settings that the script's start gets, as JSON")] public string Settings = "{\"minutes\":2,\"discount\":25,\"minimumLevel\":5}";
		[Tooltip("The values of a new player, for tests. What is saved on the device wins")] public Player Player = new Player { name = "Ayşe", level = 12, coins = 1000 };
		[Tooltip("Begins with the values above, and not with those that are saved")] public bool Forget;

		Script script;
		EventWindows windows;
		bool hasEnded;
		double last, serverTime = -1, serverAt;

		IEnumerator Start()
		{
			byte[] file = null;
			if (Address.Length == 0) file = Resources.Load<WasmFile>("event").Bytes;
			else
				using (UnityWebRequest request = UnityWebRequest.Get(Address))
				{
					yield return request.SendWebRequest();
					if (request.result != UnityWebRequest.Result.Success) { Debug.LogError("The event did not load: " + request.error + ": " + Address, this); yield break; }
					file = request.downloadHandler.data;
					SetClock(request.GetResponseHeader("Date"), request.GetResponseHeader("Age"));
				}
			windows = new EventWindows(this);
			var game = new EventGame(Player, Forget, windows, (id, answer) => Try(() => script.Answer(id, answer)));
			windows.Touched = () => Try(() => script.Call("touched"));
			Try(() =>
			{
				script = new JzScript(new Module(file), game.Functions)
				{
					Log = (level, line) => Debug.Log("event: " + line, this),
					Unhandled = e => Debug.LogError("event: " + e.Name + ": " + e.Message, this),
					Clock = () => Now,
				};
				last = Time.realtimeSinceStartupAsDouble;
				if (script.Call("start", Settings) is false) Debug.Log("event: this player gets no offer", this);
			});
		}

		// The windows stand beside this object, not below it.
		void OnDestroy() { windows?.Destroy(); }

		void Update()
		{
			if (script == null || hasEnded) return;
			// The time in which the game was in the background counts too.
			double now = Time.realtimeSinceStartupAsDouble, passed = now - last;
			last = now;
			Try(() => script.Advance(passed * 1000));
		}

		// The clock of the device is what the player sets. A server says its own with each answer, and how long the answer lay in a cache.
		void SetClock(string date, string age)
		{
			if (!DateTime.TryParse(date, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out DateTime time)) return;
			double.TryParse(age, NumberStyles.Float, CultureInfo.InvariantCulture, out double seconds);
			serverTime = (time - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalMilliseconds + seconds * 1000;
			serverAt = Time.realtimeSinceStartupAsDouble;
		}

		/// <summary>The time for the script, in milliseconds since 1970: that of the server, if there was one.</summary>
		public double Now { get { return serverTime < 0 ? (DateTime.UtcNow.Ticks - 621355968000000000) / 10000.0 : serverTime + (Time.realtimeSinceStartupAsDouble - serverAt) * 1000; } }

		void Try(Action what)
		{
			if (hasEnded) return;
			try { what(); }
			// An error of the script: it goes on.
			catch (ScriptException e) { Debug.LogError("event: " + e.Name + ": " + e.Message, this); }
			// A limit or a fault: it cannot. The game goes on without the event.
			catch (WasmTrap e) { Debug.LogError("The event ended: " + e.Kind + ": " + e.Message, this); hasEnded = true; windows.Close(); }
		}
	}
}
#else
namespace WasmCore.Samples
{
	/// <summary>The sample Event without the package that its windows need.</summary>
	public sealed class EventSample : UnityEngine.MonoBehaviour
	{
		void Start() { UnityEngine.Debug.LogError("The sample Event needs the package Unity UI (com.unity.ugui). Install it with Window > Package Manager > Unity Registry", this); }
	}
}
#endif
