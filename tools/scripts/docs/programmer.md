# Events for programmers

You write an event in TypeScript, and it reaches players without a new version of the game.

1. Open the panel, or work in your editor with `build.mjs` and `check.mjs`. Both use the same compilers and give the same module.
2. Import what the event needs from `"game"`. `game.d.ts` has the whole list; the game's team writes it once.
3. Export `start(settings)`, which the game calls when the event begins, and `touched()` for a touch on your offer or badge.
4. Write tests: calls, answers and waiting times, and what has to happen. [How](../README.md#what-the-check-does)
5. Press **Check**. Read the yellow messages: they name what this compiler does otherwise than JavaScript.
6. Press **Save**. You get `NAME.VERSION.wasm` and `NAME.json`, and a source file to keep. Somebody of the team puts both where the game looks.

```ts
import { askNow, giveReward, save, saved } from "game"

export function start(): void {
  if (saved() !== null) return
  // The script stands still here until the player answers. Frames and timers go on.
  if (askNow("A gift for you", ["Take"]) !== 0) return
  giveReward("gift", [{ kind: "gem", count: 5 }])
  save("taken")
}
```

## In your own game

`DemoGame.cs` has the windows, the player and the start of an event. Make a class like it for your game, on `UnityGame`. Put this script on the same object, leave **Module** and **About** of the game empty, and write the name of the event into **Event Name**. A new event under another name needs a list of names on your server. The script brings it an event from your server, keeps the module on the device, and asks for the newest `NAME.json` at each start:

```csharp LiveEvent.cs
using System;
using System.Collections;
using System.Security.Cryptography;
using EventSample;
using UnityEngine;
using UnityEngine.Networking;
using WasmCore;

public class LiveEvent : MonoBehaviour
{
	public string address = "https://example.com/events/", eventName = "weekend";

	IEnumerator Start()
	{
		using var json = UnityWebRequest.Get(address + eventName + ".json");
		yield return json.SendWebRequest();
		if (json.result != UnityWebRequest.Result.Success) yield break;    // no event today
		string text = json.downloadHandler.text;
		var about = JsonUtility.FromJson<About>(text);
		// Only the module that NAME.json names.
		var loader = new Loader(Application.persistentDataPath, (name, version, file) => Hash(file) == about.module.sha256);
		Module wasm = loader.Find(about.name, about.version);
		if (wasm == null)
		{
			using var module = UnityWebRequest.Get(address + about.module.file);
			yield return module.SendWebRequest();
			if (module.result != UnityWebRequest.Result.Success) yield break;
			// Not the file that NAME.json names, such as in the middle of an upload.
			try { wasm = loader.Keep(about.name, about.version, module.downloadHandler.data); }
			catch (WasmTrap e) { Debug.LogWarning(e.Message); yield break; }
		}
		GetComponent<DemoGame>().Begin(wasm, text);
	}

	static string Hash(byte[] file)
	{
		using var sha = SHA256.Create();
		return BitConverter.ToString(sha.ComputeHash(file)).Replace("-", "").ToLowerInvariant();
	}
}
```

Put the module on the server first and `NAME.json` last. Whoever can change `NAME.json` on your server can change the event. A key prevents that: [signed modules](../../../README.md#modules-from-a-server).

## When it fails

- **In the panel** the line is marked, and the reason stands in plain words below the phone. `check.mjs` says the line too, such as `at event.ts:12`.
- **On a phone** the game sends a report to its server: the event, its version, the class of the error, the line, and which function of the game refused. It does so once a day for each event and version on a phone. It never sends the message, because a script can write the name of a player into it.
- **To find the line**, open **An event failed on a phone** in the panel, paste what the server got, and choose `NAME.VERSION.source.json`. The editor shows the text of that version at the line.
- **Keep the source file of each version.** The panel saves it beside the two files, and `approve.mjs` puts it into `EVENTS/archive`. It is for your team; do not put it on the server for games.

**What to know**

- **Put the price on the button:** `showWindow({ ..., buttons: ["Buy", "Later"], price: 400 })`, or `price` of a button in a view. Then `pay(400)` asks nobody. Without it the game asks the player a second time.
- `Date.now()` is the time that the game gives, so use a server's time there. `Date.parse` loses the time of day: use `Date.UTC`.
- Give first, with `giveReward` and a name, and `save` then. The game gives each name once, also when it closes in between. When it refuses the gift, nothing is saved, and the player gets it the next time.
- The check begins the event once more with the settings that you save, so a wrong name in them does not pass.
- The price in steps is the same on each device. A call that takes more than the game allows ends the event.
- `check.mjs` also runs your text in Node, and Node keeps nobody in. Use it for scripts of people whom you trust; the panel and the MCP server do not run a text there.
