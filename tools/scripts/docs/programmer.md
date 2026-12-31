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

`DemoGame.cs` has the windows, the player and the start of an event. Make a class like it for your game, on `UnityGame`. Put this script on the same object, leave **Module** and **About** of the game empty, and write the name of the event into **Event Name**. This is for one event at a time; [many](#many-events-at-a-time) have a class of their own. The script brings it an event from your server, keeps the module on the device, and asks for the newest `NAME.json` at each start:

```csharp LiveEvent.cs
using System;
using System.Collections;
using System.IO;
using EventSample;
using UnityEngine;
using PocketWasm;

public class LiveEvent : MonoBehaviour
{
	public string address = "https://example.com/events/", eventName = "weekend";
	public float secondsToLookAgain = 300;

	IEnumerator Start()
	{
		var game = GetComponent<DemoGame>();
		byte[] json = null, file = null;
		yield return game.Download(address + eventName + ".json", 100000, got => json = got);
		// No event today, or one that this game does not follow. Then the Console says why.
		About about = json == null ? null : game.Follow(eventName, json);
		if (about == null) yield break;
		// Only the module that NAME.json names, also when it goes back to an older version.
		var loader = new Loader(Application.persistentDataPath, about.Takes);
		Module wasm = loader.Find(about.name, about.version, about.version);
		if (wasm == null)
		{
			yield return game.Download(address + about.module.file, 5000000, got => file = got);
			if (file == null) yield break;
			try { wasm = Keep(loader, about, file); }
			// Not the file that NAME.json names, such as in the middle of an upload.
			catch (WasmTrap e) { Debug.LogWarning(e.Message); yield break; }
		}
		game.Begin(wasm, about);
		StartCoroutine(Watch(game));
	}

	// The team can take an event back while somebody plays it. A new version waits for the next start.
	IEnumerator Watch(DemoGame game)
	{
		while (true)
		{
			yield return new WaitForSecondsRealtime(secondsToLookAgain);
			byte[] json = null;
			yield return game.Download(address + eventName + ".json", 100000, got => json = got);
			About about = json == null ? null : game.Follow(eventName, json);
			if (about != null) game.EndsAt(about);
		}
	}

	static Module Keep(Loader loader, About about, byte[] file)
	{
		try { return loader.Keep(about.name, about.version, file, about.version); }
		// The phone is full: play it now, and download it again the next time.
		catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return loader.Read(about.name, about.version, file); }
	}
}
```

`Download` takes files over HTTPS only, follows no other server, stops at the size that you give, and has a timeout. It also reads the time of your server: then the event begins and ends by that, and `Date.now()` in the script is that time too.

Put the module on the server first and `NAME.json` last.

**Is a reward worth money, or do your players have accounts?** Then read [what your server has to do](your-server.md) before the first release.

### Many events at a time

`UnityEvents.cs` in place of the script above runs all events of your server at once: it begins each when its time comes, also while the game is open, and ends it at its end or when your team takes it back. One that fails ends alone.

```csharp LiveEvents.cs
using EventSample;
using UnityEngine;

public class LiveEvents : MonoBehaviour
{
	public string address = "https://example.com/events/";
	UnityEvents events;
	float next;

	void Start() { events = new UnityEvents(GetComponent<UnityGame>(), address, Application.persistentDataPath); }

	void Update()
	{
		if (Time.realtimeSinceStartup >= next)
		{
			next = Time.realtimeSinceStartup + 300;
			events.Look();
		}
		events.Advance(Time.unscaledDeltaTime * 1000);
	}

	void OnDestroy() { events?.End(); }

	// Your game calls these: a touch on the badge or the offer of an event, and what happened in the game.
	public void Touched(string eventName) { events.Touched(eventName); }
	public void Won(int level) { events.Tell("levelWon", level); }
}
```

- **The game asks for one file, `all.json`,** which has each `NAME.json` in it with its own signature. `approve.mjs` and `sign.mjs` write it into `live/`. For files of the panel, run `node tools/scripts/gather.mjs FOLDER` before you upload the folder. Do two people publish? [Ask before each upload](after-release.md#two-people-publish).
- **One object of your game is behind all events.** Then the limits of a player count for all of them together, and only one window is open at a time: the others wait, and also give some peace after a closed one.
- **Your game draws several badges and offers.** Each call says the name of the event that it is from. A window with `null` in place of its content goes, because its event has ended. `DemoGame` draws one of each and is for a try of one event.
- **Your server shall check what an event gave?** `events.Prepare = (name, host, script) => { script.Seed = seed; }`, before the first `Look`, gives each event the start of its random numbers, and `host.Draw` there says what `giveDrawn` draws. Send the seed home: [run it again on a server](../../../docs/script-host.md#run-it-again-on-a-server).
- **Players of a test build get events from another folder and server.** An order for the channel `test` in the folder of the players would take the event from them, so `approve.mjs` refuses it.
- **A template of your own that saves a day** takes a day after tomorrow for none: `if (kept.day >= today && kept.day - today < 2) return`. Else one start with a wrong clock ends it for a year.

### Sign what the game does

**Without a key you trust whoever can write on your server:** they can change what an event gives, when it ends, and bring an old one back. With a key they can do none of that.

1. Make a key once: `node tools/sign.mjs new-key key.pem`. Keep the file out of the repository. It prints the public half.
2. Write the name of your game into `apps.json` beside `game.d.ts`: `{ "game": "com.example.mygame", "oldest": 1 }`.
3. In Unity, tick *Signed modules* in the settings of this package. Write the public half into **Public Key** of your `DemoGame`, and the same name into **Game Id**. **Channel** is `store` for players; give the build for your test server another one.
4. Sign each event: choose the key in the panel, or give `--key key.pem` to `approve.mjs`. From the second version on the panel also asks for the `NAME.json` that your server has now, for the number.
5. When another person has the key, `--to-sign` leaves the order in `to-sign/`, and they run `node tools/sign.mjs order key.pem EVENTS/to-sign/NAME.json EVENTS/live/NAME.json`. It shows what the order says and asks them. **They are the last to look,** so compare the gifts and the SHA-256 with what was approved.

**What is signed is `NAME.json`, every byte of it.** It is the order to the game: which event, for which game and channel, its number, begin and end, the functions, the most that it may give, its settings, and the SHA-256 of the module. So the module needs no signature of its own.

- **The number only grows.** A phone remembers the highest `serial` that it followed for a name, and the SHA-256 of that order. It takes no lower number and no other order with the same one, so an old event does not come back.
- **To go back to version 1,** give a new order that names it: `approve.mjs EVENTS weekend --again 1 --key key.pem`. It takes only an order that has the signature of your key in `archive/`; with `--to-sign`, write the public half as `"publicKey"` into `apps.json` for that. In the panel, open the source file of version 1 and save it as the next version.
- **Do not change a signed file,** not even a space at its end or the ends of its lines. Git and some editors do that by themselves.
- **An order that somebody changed is not signed.** The tools sign only a text that they would write themselves, and go on from no order in `live/` with a wrong signature.
- **What a key does not prevent:** whoever holds your server can keep the newest event from players. A phone that follows its first event ever knows no number yet and takes any order that you signed. An end for each event helps against an old file that a CDN still has.
- **Whoever holds your server says what time it is.** They can let an event go on after its end, and they can say that each start of the game is another day. Then the gifts of a day come with each start. So the most that they get is what `gifts` allows, as often as they like. For a reward that is worth something, [let your own server count](your-server.md).
- **An event ends while the game is open too.** `DemoGame` looks at the end in each frame; do the same in your game.

## When it fails

- **In the panel** the line is marked, and the reason stands in plain words below the phone. `check.mjs` says the line too, such as `at event.ts:12`.
- **On a phone** the game sends a report to its server: the event, its version, the class of the error, the line, and which function of the game refused. It does so once a day for each event and version on a phone. It never sends the message, because a script can write the name of a player into it.
- **To find the line**, open **An event failed on a phone** in the panel, paste what the server got, and choose `NAME.VERSION.source.json`. The editor shows the text of that version at the line.
- **Keep the source file of each version.** The panel saves it beside the two files, and `approve.mjs` puts it into `EVENTS/archive`. It is for your team; do not put it on the server for games.

### How your team notices

A report goes to `POST /events/failed` of your server: `{ "name", "version", "report" }`, 2 KB at most. Let the server write each body as one line into a file, and add nothing about who sent it: no address, no account. Then look at the file every few minutes:

```sh
node tools/scripts/reports.mjs failed.txt --events EVENTS --more-than 20
```

It says how often each version failed, where, and with what, the most frequent first. With `--events` it shows the line of the script. It ends with 1 when one failure came more often than `--more-than` says, so your usual alarm can hang on that. In the panel, paste the same lines under **An event failed on a phone**.

**A report is a hint and no proof.** Each phone sends one a day for a version, and anybody can send as many as they like. The file has all failures and not how many players had none.

### How to take an event back

**At night, all events, from a phone:** [one line on your server](after-release.md#a-bad-event-at-night).

```sh
node tools/scripts/mcp/approve.mjs EVENTS weekend --stop --key key.pem
```

Then put `live/weekend.json` on your server. It is the same order with a new number and an end that is now. In the panel, choose your key and the `NAME.json` of your server, and press **Take it back**. To go back to the version before in place of nothing, take `--again`.

- **A game that starts** does not begin the event any more.
- **A game that is open** ends it when it looks again: `secondsToLookAgain` of `LiveEvent`, or `Look()` of `UnityEvents`, five minutes. An event of a game without `Watch` goes on until the game closes.
- **Both wait for your CDN.** Send `NAME.json` and `all.json` with `Cache-Control: max-age=60`, and the modules, which never change, with a year.
- **What players got stays with them.** Nothing here takes a reward back.

**What to know**

- **Put the price on the button:** `showWindow({ ..., buttons: ["Buy", "Later"], price: 400 })`, or `price` of a button in a view. Then `pay(400)` asks nobody. Without it the game asks the player a second time.
- `Date.now()` is the time that the game gives, so use a server's time there. `Date.parse` loses the time of day: use `Date.UTC`.
- Give first, with `giveReward` and a name, and `save` then. The game gives each name once, also when it closes in between. When it refuses the gift, nothing is saved, and the player gets it the next time.
- The check begins the event once more with the settings that you save, so a wrong name in them does not pass.
- The price in steps is the same on each device. A call that takes more than the game allows ends the event.
- `check.mjs` also runs your text in Node, and Node keeps nobody in. Use it for scripts of people whom you trust; the panel and the MCP server do not run a text there.
