# A game with several players

A script sends a message to the other players, and a message of theirs reaches the script. Your game keeps the connection that it has already: Netcode, Mirror, Photon or a WebSocket of your own. Between it and the scripts stands one class with limits, and this page has all of it.

**Why the game keeps the connection and not the script:** it has one already, and decides who hears a message. It also works in a browser, which has no sockets for a module. A plugin with [a connection of its own](sockets.md) is for other things, such as news from your server.

The script only knows "send" and "a message came". So the game can change what lies below without a new script, such as from WebSocket to [WebTransport](https://developer.mozilla.org/docs/Web/API/WebTransport_API), which all current browsers have since March 2026, Safari on iOS from 26.4.

## The class

It needs no part of Unity and no network library, so it goes into a Unity project as it stands. Here it goes into the folder of [Classes of the game, in TypeScript and Lua](scripts.md#classes-of-the-game-in-typescript-and-lua), with its `quickjs.wasm` and its project file:

```sh run
dotnet new console -o board
cp game/game.csproj board/board.csproj
```

```csharp board/Players.cs
using System;
using System.Collections.Generic;
using PocketWasm;

[Guest("players")]
public sealed partial class Players
{
    const int PerFrame = 5, Waiting = 100, Letters = 200;
    readonly Queue<Action> came = new Queue<Action>();
    readonly ScriptHost scripts;
    readonly Action<string> toOthers;
    int left;

    public Players(ScriptHost scripts, int me, Action<string> toOthers)
    {
        this.scripts = scripts;
        this.toOthers = toOthers;
        Me = me;
    }

    public int Me { get; }

    // For scripts. False: too long, or too many in this frame.
    public bool Send(string text)
    {
        if (text.Length > Letters || left == 0) return false;
        left--;
        toOthers(text);
        return true;
    }

    // Your connection calls this. It says who sent the text, never the text itself.
    [GuestHidden]
    public void Came(int from, string text)
    {
        if (text.Length <= Letters && came.Count < Waiting) came.Enqueue(() => scripts.Call("received", from, text));
    }

    [GuestHidden]
    public void Frame() // in each frame, in front of scripts.Update()
    {
        left = PerFrame;
        for (int i = 0; i < PerFrame && came.Count > 0; i++) came.Dequeue()();
    }
}
```

The game calls a function of the script, `received`, for each message. The other way, a script that asks what came, costs a call in each frame, also when nothing came.

## The script

Noughts and crosses. Player 0 begins, and each player has a board of their own:

```ts board/board.ts
const board: (number | null)[] = Array(9).fill(null)
let turn = 0

const fits = (player: number, field: number) => player === turn && board[field] === null
function put(player: number, field: number) { board[field] = player; turn = 1 - turn }

// The game calls this when the player presses a field.
function play(field: number): boolean {
  if (!fits(players.me, field) || !players.send(String(field))) return false
  put(players.me, field)
  return true
}

// And this for each message of another player.
function received(from: number, text: string) {
  const field = Number(text)
  if (text === String(field) && fits(from, field)) put(from, field)
}

const show = () => board.map(player => player ?? '.').join('')
```

The engine runs JavaScript. Unity takes the types away by itself, and in a .NET program [one line of Node](../unity/first-script.md#from-your-server) does it:

```sh run
node -p 'require("module").stripTypeScriptTypes(require("fs").readFileSync("board/board.ts", "utf8"))' > board/board.js
```

**Never trust what another player sends.** They can change their game and send any text at any time. So `received` asks the same as `play`: is it their turn, and is there such a field, and is it free? A text that is no number is no field. All else changes nothing. What is worth money is decided by your server: [what it has to do](../tools/scripts/docs/your-server.md).

## Two players without a network

In place of the connection, what one sends goes straight to the other. Each has an engine and a store of their own, as on two phones:

```csharp board/Program.cs
using PocketWasm;

var engine = new Module(File.ReadAllBytes("quickjs.wasm"));
var scripts = new ScriptHost[2];
var players = new Players[2];
for (int i = 0; i < 2; i++)
{
    int me = i, other = 1 - i;
    scripts[me] = new ScriptHost();
    players[me] = new Players(scripts[me], me, text => players[other].Came(me, text)); // in place of the connection
    var instance = new Instance(engine, scripts[me].Add(players[me]).AddTo(new Imports()), new Store(new Limits { Fuel = 50_000_000, Bytes = 32 << 20 }));
    instance.Call("_initialize");
    scripts[me].Start(instance);
    scripts[me].Run(File.ReadAllText("board/board.js"), "board.js");
    scripts[me].Checkpoint();
}

void Play(int who, int field)
{
    foreach (Players one in players) one.Frame(); // your Update
    Console.WriteLine($"player {who} on {field}: {scripts[who].Call("play", field)}");
}

Play(0, 4);
Play(0, 5); // not their turn
Play(1, 4); // not free
Play(1, 0);
players[0].Came(1, "8"); // a player who cheats: it is not their turn
foreach (Players one in players) one.Frame();
Console.WriteLine($"{scripts[0].Call("show")} {scripts[1].Call("show")}");
Console.WriteLine(scripts[1].Run("let sent = 0; for (let i = 0; i < 10000; i++) if (players.send('hello')) sent++; sent") + " of 10000 messages went out");
```

```sh run
dotnet run --project board
```

```text
player 0 on 4: True
player 0 on 5: False
player 1 on 4: False
player 1 on 0: True
1...0.... 1...0....
5 of 10000 messages went out
```

## In your Unity game

You have done [your first script](../unity/first-script.md). Put `Players.cs` and `board.ts` below `Assets`, and this on an object in place of *Shop Scripts*. `Connection` stands for yours, with three things: your number, a way to send to the others, and an event for what came.

```csharp
using UnityEngine;
using PocketWasm;

[RequireComponent(typeof(WasmBehaviour))]
public class BoardScripts : MonoBehaviour
{
	public TextAsset Script;
	public Connection Connection;
	ScriptHost scripts;
	Players players;

	void Awake()
	{
		scripts = new ScriptHost();
		players = new Players(scripts, Connection.Me, Connection.SendToOthers);
		var engine = GetComponent<WasmBehaviour>();
		scripts.Add(players).AddTo(engine.Imports);
		engine.Started += Begin;
	}

	void Begin(WasmBehaviour engine)
	{
		scripts.Start(engine.Instance);
		scripts.Run(Script.text, Script.name);
		scripts.Checkpoint();
		Connection.Received += players.Came;    // join the round after this, and no message is lost
	}

	public void Press(int field) { scripts.Call("play", field); }    // your buttons call this

	void Update()
	{
		players.Frame();
		scripts.Update();
	}
}
```

## What a bad script or player can do

- **An endless loop** stops at the store's `Fuel`, in Unity at *Million Steps*, 20 at first, and is a `ScriptError`. The engine goes back to `Checkpoint()`, here to an empty board: keep what must not be lost in C#.
- **10,000 messages** of a script: five in a frame go out, and for the others `send` gives `false`.
- **10,000 messages of another player:** 100 wait, the others are lost, and five in a frame reach the script. Each of these calls has all of the `Fuel`. One player can fill the 100 places, so let your server slow down who sends too much.
- **A lost message** leaves two boards that differ. Let your library send these messages in order and without loss, and give the whole board to who comes back.
- **Call `Came` on the thread that calls `Frame`.** When your library reports on another one, hand the message over first.
