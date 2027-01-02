![PocketWasm. Change your game without an app update.](docs/pictures/banner.avif)

**PocketWasm runs small scripts inside your Unity game.** Your server sends a new offer, event or rule, and the game that players already have shows it. On iPhone too.

**[Change the rule yourself](https://emindeniz99.github.io/pocketwasm/)** · [Write a script in your browser](https://emindeniz99.github.io/pocketwasm/play/) · [Your first script in Unity](unity/first-script.md)

![You change the price or the rule, your server sends a small script, and the game shows it](docs/pictures/first-screen.avif)

There are two ways to write an event or a rule:

- **If you write code:** write a script as text, in TypeScript or another language, and your server sends it. [Your first script](unity/first-script.md)
- **If you plan events:** fill in the forms of the event panel, a page in your browser, and it makes the file for your server. [From an idea to a phone](tools/scripts/docs/idea-to-phone.md)

What you get:

- **A mistake stays small.** A script sees the functions that you give it, and nothing else. An endless loop stops, after 12 ms in our sample, and the game goes on.
- **It is small.** The core adds 68 to 74 KB to the download of your game. [What each part adds](docs/README.md#what-it-runs-and-what-each-part-adds)
- **The stores have rules for downloaded code.** As we read them, new events for the same game are allowed, and another game is not: [read this first](docs/app-stores.md).

## Is it for you?

| Yes | Not yet, or no |
|---|---|
| Offers, events, rules and small games that change after the release | Heavy work in each frame: it interprets ([speed](docs/research/2026-12-27-speed.md)). On a PC or a server take [Wasmtime](https://wasmtime.dev) |
| iPhone, Android and the browser, with the same files | A game that ships this week: there is no release, and no finished game uses it ([the risk](docs/README.md#what-it-costs)) |

## Install it in Unity

For the latest version of each line: Unity 2021.3, 2022.3, 6000.0 and later. There is no release yet, so you need [Node](https://nodejs.org) 18 or later. Close Unity, and write the path of your project in place of `MyGame`:

```sh
git clone https://github.com/emindeniz99/pocketwasm
node pocketwasm/unity/stage.mjs MyGame/Packages/com.emindeniz99.pocketwasm
```

Open the project, tick *One class for all guests* in *Edit > Project Settings > WebAssembly*, and press *Apply*. Without Unity: [see it in a minute](docs/README.md#see-it-in-a-minute), or [in a .NET program](docs/net.md).

## Your first script

Scripts see the public members of a class with `[Guest]`, and not the rest of your game:

```csharp
[Guest("shop")]
public sealed partial class ShopGame
{
	public int Gold { get; private set; } = 100;
	public void Log(string text) { Debug.Log(text); }
}
```

This is a script in TypeScript that uses it. Your editor knows `shop` while you type, and a wrong name is a red line. The script is text, so it can come from your server:

```ts
shop.log(`the shop is open, you have ${shop.gold} gold`)
```

[Your first script, step by step](unity/first-script.md) has the component that runs it, and a script that buys a sword.

**PocketWasm does not care about the language.** All of them use the same class of your game:

| | |
|---|---|
| A script as text, without a compiler | TypeScript, JavaScript, Lua, Python |
| A plugin, which a compiler makes | C#, Rust, C, C++, Go, Kotlin |

[The same rule in each of them, and what each adds](docs/languages.md)

## Read on

[Games made of scripts](unity/script-games.md) · [Windows from a server](unity/windows.md) · [Your language](docs/languages.md) · [A live game](docs/live-game.md) · [Is it safe?](docs/security-check.md) · [Roadmap](docs/roadmap.md) · **[All pages, and what it costs](docs/README.md)**

**Need help?** Ask on [GitHub Issues](https://github.com/emindeniz99/pocketwasm/issues). To work on it: [CONTRIBUTING.md](CONTRIBUTING.md), and [CHANGELOG.md](CHANGELOG.md) will have the versions.

Built with AI, led by Emin Deniz, and checked by 64,201 official tests: all those of WebAssembly 3.0 for the binary format. MIT licence. [Code and files of others](THIRD-PARTY-NOTICES.md).
