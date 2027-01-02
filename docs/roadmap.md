# What comes next

As of 2027-01-01. The order can change, and [an issue](https://github.com/emindeniz99/pocketwasm/issues) can change it. What is settled and why stands in [the decisions](decisions.md).

## Before 0.1.0

There is no day for it and no hurry: it comes when it feels right.

1. **What no later version can bring into an app that players have** is in: [what was looked for](research/2026-12-31-a-second-look-at-later.md). Windows from a server and large collections of scripts ran on real phones. [A question of a plugin whether the app has a function](compiled-plugins.md#one-plugin-for-apps-of-different-ages) has to run on one once.
2. **The website is online,** with [the guides](https://emindeniz99.github.io/pocketwasm/docs/), [scripts to write](https://emindeniz99.github.io/pocketwasm/play/), [games](https://emindeniz99.github.io/pocketwasm/game/) and [an event](https://emindeniz99.github.io/pocketwasm/events/). Next on it: a game that fills the screen of a phone, and two more games, a tower in 3D to knock over and coloured sand to sort.
3. **The newest versions of all that we use,** where they are old enough to trust.

Then, without hurry:

4. **The repairs of the security review of 2027-01-01** are in, each with its test, and a reviewer that wrote none of it has looked at them: two more faults, repaired too. Four small points are left. Then the whole review is published here, with a page on what became of each finding.
5. **The same outside review once more,** on the repaired code.
6. **A last round on real phones,** Android and iOS, and all checks green on GitHub, [the long ones](../.github/workflows/long.yml) too.
7. **Somebody installs it from the public address as a stranger would,** in Unity and in .NET.
8. **Somebody who knows nothing of it makes a small event** with the website and the guides alone. Where they get stuck, the guide is wrong and not they.
9. **0.1.0, for games:** the Unity package, the package for .NET as a file, the script engines. [The steps](versions.md#a-release-step-by-step).

## 0.2: the same plugins on a server

The game and its server shall give the same answer to the same plugin, event or script. A server wants that for three things:

- **Before an event or a fix goes live:** play it with its tests, also for different players. Does each group get what it should?
- **After a player did something:** run the same rules again and compare. Did they really earn the reward?
- **In the page of the team,** while somebody writes it. That exists: [the panel](../tools/scripts/README.md#the-panel).

The steps:

1. **The trial is done, and it runs in all three:** Java, Node and the program that Cloudflare runs Workers with. One file of 3.3 MB, 1.2 zipped, and 26 questions gave the same bytes as in .NET. An event with its tests takes about 15 ms in Node and below a second in Java. [The numbers, and what is risky](research/2026-12-31-the-engine-as-one-file.md).
2. **One list of cases for all.** [It is there](../tools/server/test/cases.mjs), and .NET, the Worker, the page and Java give the same bytes for its 110 cases. Each platform plays it, and each answer has to be that of PocketWasm in a game. The engines that Java and Node have themselves play it too, as a second opinion.
3. **An example to copy for each:** Java, Node, Cloudflare Workers and .NET, with plugins, events in TypeScript, JavaScript and Lua. [Java](../samples/server/java/README.md) and [Cloudflare](../samples/server/worker/README.md) are there, for scripts and events.
4. **Packages** on Maven and npm about a month later. Other languages when somebody asks.

## A page to try it

The page is there: [tools/page](../tools/page/README.md) runs scripts and plugins in the browser, with the event panel beside them, small Unity games whose scripts change while they play, and [an event whose offer you change](../tools/page/README.md#change-a-game-that-is-in-the-store). A script also runs [on a server](../samples/server/worker/README.md), with both answers side by side. GitHub builds all of it, and [the maintainer publishes it](publish-page.md). Still to come, when somebody wants it:

- A plugin on the server too, beside the scripts.
- The panel writes the offer of the event.
- All pages through Astro, so that none has a head or files of its own. Under way.

Ideas to talk over first, and nothing is decided:

- **The games:** a prettier tower and sand, more levels, and a better start of the page.
- **The texts:** shorter, so that somebody knows after ten seconds what it is for.
- **The page of the events:** clearer what one changes, and what then happens in the game.
- **The guides** find their place in the menu by themselves, and the reports of research get a part of their own.
- **Two lists on a server with a switch,** `all.json` for events and `live.json` for plugins and scripts, could be one. An event could be a line there: the version, the percent, the way back and the SHA-256 are the same. What stands against it is in the order of an event: each one is signed for itself, with its begin, its end and the most that it may give, a person says yes to it, and apps that are out read `all.json`. So the order would stay as it is, as a text of its own that a line names, and both lists would have to be on the server for years.
- **The page of the events in Safari:** after *Full screen* and *Close* the strip behind the clock is a little darker until one scrolls.

The page itself is plain files, on GitHub Pages at first.

## Tools for who writes scripts and plugins

All of them have to work from a terminal, so that an AI agent can use them as well as a person. [tools/run](../tools/run/README.md) is the first one.

- **Save, and see it in the running game,** on the phone too: [tools/live](../unity/script-games.md#change-a-game-while-it-plays) does it for the sample *Script games*, and no real phone has tried it yet.
- **Who writes a compiled plugin** could be told when it forgets to ask an old app.
- **TypeScript on the phone:** [what it costs](research/2026-12-31-types-that-know-old-apps.md), and nobody needs it so far.
- **Which functions take how much time.**
- **Faster scripts as text:** a server could join a script with its engine into one file. [Research](research/2026-12-28-eighteen-ideas-for-speed.md), and nobody knows yet what it brings.

## Trust in the team that writes the plugin

Whoever writes a plugin mostly makes the game too, so a limit that only holds back their own code can go. This is decided:

- **Any server:** done on 2027-01-01. [What a plugin may ask](../unity/settings.md#plugins-that-ask-a-server).
- **Sockets,** as a tick of its own, off at first: done on 2027-01-02, [a connection of a plugin's own](sockets.md). TLS for them, as a plugin, is open, and so are sockets of WASI 0.2.
- **No limit of steps:** done on 2027-01-01, `WasmBehaviour.NoLimit`. The engine still counts them. Whether a core without that count is faster is not measured.

What stays in any case: a mistake in a plugin does not end the game or write into its memory. That protects the team from itself, and costs little.

## Later, or when somebody asks

- **More events that are ready,** beside [those of today](../tools/scripts/docs/five-events.md): a season pass, a goal that a team reaches together.
- **A debugger for scripts:** stop at a line, look at the values, go on. Not before QuickJS-ng has one itself, [which they work at](https://github.com/quickjs-ng/quickjs/pull/1421): it would be the largest change of ours in an engine of others. Lua has what it takes in its own library. Until then an error names its line and its calls, and [tools/live](../unity/script-games.md) runs a line in the game that plays. A debugger for WebAssembly itself helps nobody who writes scripts.
- NuGet and OpenUPM: the files fit both already.
- A look at the code by somebody from outside. [The texts for it](ask-for-a-review.md) are ready.
- **The trial of the Unity package without a hand** (the owner, 2027-01-02: after 0.1.0). Today one command on a Mac runs it on all phones and versions of Unity that are there, [phones.py](../unity/Trial/phones.py), and [known.txt](../unity/Trial/known.txt) makes it wrong when a fault of Unity, Android or iOS goes or comes. Later GitHub does that each week: a player for Linux with real Unity, the simulator of iOS, and one issue that writes itself. [What was found out, and in which order](research/2027-01-02-the-trial-without-a-hand.md).
- More devices: [an iPhone](research/2026-12-31-on-an-iphone.md) ran for two minutes and needs a whole round, then more Android phones and old ones with 32 bits.
