# A connection of a plugin's own

A plugin can open connections over TCP and UDP: for a protocol that is not HTTP, or for news that your server sends by itself, such as a live table of scores. **When a question and an answer are enough, [a request over HTTP](components.md#ask-a-server) is the better way:** it is encrypted, runs in a browser and is in every new project. For messages between players take [the connection that your game has already](several-players.md).

**The tick *Sockets*** in *Project Settings > WebAssembly* puts it into a game. It is off at first, in *Full* as in *Tiny*: it adds 108 to 117 KB to the download, nearly all of it .NET's own code. Decide before the release, for no download brings it later. In .NET it is the define `WASM_SOCKETS`.

## The plugin

Ordinary Rust, with the connections of its standard library. It says who plays, and prints each line that the server sends, whenever one comes:

```rust score.rs
use std::io::{BufRead, BufReader, Write};
use std::net::TcpStream;

fn main() -> std::io::Result<()> {
    let server = std::env::args().nth(1).unwrap_or("game.example.com:7777".into());
    let connection = TcpStream::connect(server)?;
    writeln!(&connection, "Ada")?;
    for line in BufReader::new(&connection).lines() {
        println!("{}", line?);
    }
    Ok(())
}
```

You need Rust 1.101 or newer with `rustup target add wasm32-wasip3`, and Node. `WASM` is your clone of this repository. The second command makes the ordinary module that a game loads, and can [sign it](publish-component.md):

```sh run
rustc --edition 2021 -O --target wasm32-wasip3 score.rs -o score.component.wasm
node $WASM/plugins/components/publish.mjs -known score 1 score.component.wasm score.wasm
```

## In a .NET program

```sh run
dotnet new console -o game
dotnet add game reference $WASM/src/PocketWasm/PocketWasm.csproj
```

```csharp game/Program.cs
using System.Net;
using System.Text;
using PocketWasm;

// Your server, here on the same computer: it greets the player, and has news a second later.
var server = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0);
server.Start();
_ = Task.Run(async () =>
{
    using var player = await server.AcceptTcpClientAsync();
    string? name = await new StreamReader(player.GetStream(), leaveOpen: true).ReadLineAsync();
    await player.GetStream().WriteAsync(Encoding.UTF8.GetBytes($"hello {name}\n"));
    await Task.Delay(1000);
    await player.GetStream().WriteAsync(Encoding.UTF8.GetBytes("1. Ada 120\n2. Bob 90\n"));
});

// The game.
var services = new Services
{
    Arguments = new[] { "score", "localhost:" + ((IPEndPoint)server.LocalEndpoint).Port },
    Write = (stream, bytes) => Console.Write(Encoding.UTF8.GetString(bytes)),
};
var sockets = new Sockets();
var store = new Store();
var plugin = new Instance(new Module(File.ReadAllBytes("score.wasm")), new Stacks(store).AddTo(sockets.AddTo(services.AddTo(new Imports()))), store);

Execution run = plugin.Begin("wasi:cli/run@0.3.0#run");
int frames = 0;
while (!run.RunFor(2))    // two milliseconds of each frame
{
    sockets.Update();
    Thread.Sleep(16);     // the rest of the frame
    frames++;
}
sockets.Clear();          // closes what the plugin left open
Console.WriteLine($"the game went on: {frames > 30}");
```

```sh run
dotnet run --project game -p:Ticks=WASM_SOCKETS    # or beside the engine in game.csproj: docs/net.md
```

```text
hello Ada
1. Ada 120
2. Bob 90
the game went on: True
```

With [the loader for components](components.md#programs-that-need-wasi) give `services.More = (s, imports) => sockets.AddTo(imports);` and put `sockets3.wasm` beside `wasi3.wasm`.

## In Unity

Take the tick, put `score.wasm` on a component *WebAssembly*, and start the program:

```csharp
using UnityEngine;
using PocketWasm;

public class Scores : MonoBehaviour
{
	public WasmBehaviour Plugin;

	void Awake()
	{
		Plugin.Started += b => b.Begin("wasi:cli/run@0.3.0#run", (call, error) => Debug.Log("the connection is over"));
	}
}
```

The component does the rest: it wakes the plugin when something came, and closes all connections when its object goes or another module starts. `Plugin.Sockets` has the limits. A program that only waits takes some 20,000 steps in a second, so *Million Steps For Long Work* ends it after six hours. Set it to -1 for a plugin that you trust.

## To whom

The list is the one for requests: *Servers* of the component, or `Hosts` of the class `Sockets`.

| A line | Whom the plugin may talk to |
|---|---|
| `*`, at first | everybody |
| `game.example.com`, `127.0.0.1`, `[::1]` | this one, on any port |
| `game.example.com:7777` | this one, on this port |
| `https://game.example.com`, `https://*`, `http://*` | nobody: such a line is for requests only |

A name stands for the addresses that the plugin got when it looked the name up, so a plugin that knows only the number does not get in. Who is on no line is refused in both directions: nobody else can come in where a plugin listens, and a packet of a stranger is thrown away.

**What the list does not hold:** many names can share one address, as behind Cloudflare, and then the plugin reaches all of them. And whoever owns the name decides where it leads, also into the player's home. For a plugin of strangers leave the tick off.

`MaxSockets`, 32 at first, counts connections and names that are looked up. `MaxBuffer`, 1 MB, is the most that a plugin may have the system keep for a connection in each direction. Without a word of the plugin the system decides. [The plan of the kit](live-game.md#the-limits-of-a-plugin) can set both.

## What to know

- **Nothing is encrypted.** TLS is the work of the plugin, and no plugin of ours has it yet. Never send a password or a token this way.
- **Not in a browser,** which has no sockets. A WebGL build leaves the part out, whatever the tick says, and a plugin hears that it is not supported.
- **Each connection ends some day.** iOS stops an app in the background and may take its sockets, and a phone changes from Wi-Fi to mobile. The plugin gets an error or the end of the bytes: look the name up again and connect anew, and wait longer after each time that it fails.
- **Nobody says that a phone lost its network.** Let the plugin send a few bytes every half minute, and count it as lost when no answer comes.
- **The network at home needs a permission.** iOS asks the player, with a sentence from your `Info.plist` ([Apple](https://developer.apple.com/documentation/technotes/tn3179-understanding-local-network-privacy)). Android wants `ACCESS_LOCAL_NETWORK` in the manifest and asks too, for apps that target Android 17 ([Google](https://developer.android.com/privacy-and-security/local-network-permission)). A server on the internet needs neither.
- **The permission for the internet, Android:** Unity adds it by itself when the game [uses a networking API](https://docs.unity.com/en-us/engine/6000.0/manual/platform-specific/android/getting-started/class-player-settings). Nobody tried whether it sees this one. *Player Settings > Internet Access > Require* is sure.
- **WASI 0.3 only.** A program for WASI 0.2 that names sockets runs with `MissingFunctionsTrap`, as long as it does not use them.
- **Unity's own .NET does not know** the three times of keep-alive, and the number of hops for IPv6. The plugin may set them, and the system keeps its own.

[The functions below it](doors.md#the-functions), for a plugin that does without WASI. [How it was measured and why it goes over .NET](research/2027-01-02-a-connection-that-stays-open.md).
