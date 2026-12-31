# Modules from a file or a server

The component [WebAssembly](README.md#use) takes a module from the project, from the device or from a server, keeps what it downloaded, and checks who signed it. Without the component, [the loader](../docs/use.md#modules-from-a-server) does the same in your own C#.

| *Source* | *Place* |
|---|---|
| Asset | none: the `.wasm` file of the project |
| File | a path on the device; without a root it is below `Application.persistentDataPath`. The folder StreamingAssets of an Android game is no folder of files: use an asset |
| Url | an address. *Modules from a server* of the settings has to be on, as it is in a new project |

**A module of a server stays on the device** under the name in *Signed Name*, also without a key. The next start does not ask the server and works without a network; a development build says so in the Console. Raise *Lowest Version* to get a newer module, and put that one on the server first: until it is there, nothing runs, and each start asks again. For that the file has to say its version, which `sign.mjs` writes into it, also without a key. The validator checks a file when
it comes and not at each start. When the device has no room, the module runs, and the Console says that it was not kept.
**So a number that stands in your app is the last one that its players get.** The class below has it in a field: set that from a file on your server before the component starts, or take [the kit](../docs/live-game.md), which has such a file and a switch.
A kept module belongs to its server, all before the third slash of the address. So a phone that had the build for your test server asks the real one. An address that sends on to another one is an error.

```csharp Assets/Download.cs
using UnityEngine;
using PocketWasm;

public class Download : MonoBehaviour
{
	public string publicKey;    // the text behind "base64:" that sign.mjs prints
	[Tooltip("A number that is fixed in the app means that the first download is the last one: read it from your server")]
	public int lowestVersion = 2;

	void Awake()
	{
		var plugin = gameObject.AddComponent<WasmBehaviour>();
		plugin.Source = WasmSource.Url;
		plugin.Place = "https://example.com/coins.wasm";
		plugin.SignedName = "coins";
		plugin.LowestVersion = lowestVersion;
		plugin.PublicKey = publicKey;
		plugin.FrameFunction = "update";
		plugin.MillionSteps = 5;
		plugin.MemoryMegabytes = 4;
		plugin.Imports.Add("game", "show", "iif:", c => { Debug.Log(c.Text(0) + ": " + c.Float(2)); return 0; });
	}
}
```

A download ends in an error after *Timeout Seconds*, 300 at first, when nothing of it has come in 30 seconds, or above *Max Download Megabytes*, 64 at first. It ends without a word when its object goes, such as with the scene. The game plays on meanwhile: a download never holds up a frame.

**To ask again,** call `Load()` of the component, such as from a button *Try again*. It starts from the front, also after an error, and what runs then ends. After a download that failed, the component also asks once each time when the app comes back to the front.

**Sign what comes from outside.** The first command makes a key, once, and prints its public half: the text behind `base64:` is for *Public Key*. The second signs a module for a name and a version.

```sh run
SIGN=Packages/com.emindeniz99.pocketwasm/Tools~/sign.mjs
mkdir -p ../secret ../server
node $SIGN new-key ../secret/key.pem
node $SIGN ../secret/key.pem coins 2 Assets/coins.wasm ../server/coins.wasm
```

Without a key, `node $SIGN about coins 2 IN.wasm OUT.wasm` writes only the name and the version.

Keep the key out of the project and out of the repository. With a public key the component takes only modules that this key signed for *Signed Name*, of *Lowest Version* or a newer one. Needs the tick *Signed modules*; without it a public key is an error, and nothing runs. If you trust your server and use HTTPS, you do not need it for the way of the file. But only a key tells when a player puts another module into the place of the kept one on their own device.

## A version that does not start

The component keeps a new version only when its start and its first frame ended without an error. The version before stays on the device. So when version 3 is bad:

| What happens | What the player has |
|---|---|
| Version 3 ends in its start or in its first frame | version 1 at once, without a network. `Error` says what was wrong with 3, so send it home |
| Version 3 ends the game itself, such as with too much memory on an old phone | version 1 at the next start. The start after that tries 3 again |
| Version 3 starts, and is wrong in what it does | version 3, until you take it back |

**To take a version back,** put version 1 on the server and write 1 into *Lowest Version* and *Highest Version*, from your configuration. Who still has version 1 on the device needs no download. Before the next version, put *Highest Version* back to 0.

- When no version on the device starts, the component asks the server, once in each start of the game. So it is after an update of the app that does not take its old modules. When that one ends too, nothing runs, and the Console says why.
- *Started* comes a second time when the first frame of version 3 fails and version 1 takes its place. Take `Instance` from the component each time.
- Version 1 runs then though it is below *Lowest Version*. If an old version must never run again, such as after a hole in it, change *Signed Name*.
- Without a *Signed Name* nothing stays on the device, and so there is no version before.

**A game with many players** wants more: a switch on the server, a new version for 1 percent first, and reports. [A kit to copy, and check lists](../docs/live-game.md).

## Events for a live game

The sample Event shows how a team can give players a new event without a new game. `offer.ts.txt` is the script; `game.d.ts.txt` lists the functions of the game that it may call, and `EventGame.cs` has them. `EventSample.cs` loads the
module from the *Address*, a plain web address, or without one from the project. It keeps the time that the server says in its answer, because a player can change the clock of the device. `EventWindows.cs` makes the windows
in code and loads pictures from their address.

`tools/scripts/build.mjs` in the repository turns a script into a module and says what is wrong with it; `check.mjs` beside it plays a list of tests before players get it. The classes `Script` and `JzScript` of the sample carry texts,
lists and objects between C# and the script. The sample trusts the device with coins and items. A real game asks its server.
