# What comes next

As of 2026-12-31. The order can change, and [an issue](https://github.com/emindeniz99/pocketwasm/issues) can change it. What is settled and why stands in [the decisions](decisions.md).

## Before 0.1.0

There is no hurry: it comes when it is good.

1. **What no later version can bring into an app that players have:** windows from a server on real phones, and large collections of scripts that start fast. [A question of a plugin whether the app has a function](compiled-plugins.md#one-plugin-for-apps-of-different-ages) is in, and has to run on a phone once.
2. [The demo](https://emindeniz99.github.io/pocketwasm/) shows what the engine is for: more games, a better editor beside them, an event with a window.
3. All checks green on GitHub, and on a phone with Android and one with iOS.
4. Somebody installs it from the public address as a stranger would, in Unity and in .NET.
5. **0.1.0, for games:** the Unity package, the package for .NET as a file, the script engines. [The steps](versions.md#a-release-step-by-step).

## 0.2: the same plugins on a server

The game and its server shall give the same answer to the same plugin, event or script. A server wants that for three things:

- **Before an event or a fix goes live:** play it with its tests, also for different players. Does each group get what it should?
- **After a player did something:** run the same rules again and compare. Did they really earn the reward?
- **In the page of the team,** while somebody writes it. That exists: [the panel](../tools/scripts/README.md#the-panel).

The steps:

1. **The trial is done, and it runs in all three:** Java, Node and the program that Cloudflare runs Workers with. One file of 3.3 MB, 1.2 zipped, and 26 questions gave the same bytes as in .NET. An event with its tests takes about 15 ms in Node and below a second in Java. [The numbers, and what is risky](research/2026-12-31-the-engine-as-one-file.md).
2. **One list of cases for all.** Each platform plays it, and each answer has to be that of PocketWasm in a game. The engines that Java and Node have themselves play it too, as a second opinion.
3. **An example to copy for each:** Java, Node, Cloudflare Workers and .NET, with plugins, events in TypeScript, JavaScript and Lua.
4. **Packages** on Maven and npm about a month later. Other languages when somebody asks.

## A page to try it

The page is there: [tools/page](../tools/page/README.md) runs scripts and plugins in the browser, with the event panel beside them. [The maintainer publishes it](publish-page.md). Still to come:

- A plugin that runs on a Worker too, with both answers side by side.
- **A small Unity game in the browser with this engine, and its script beside it.** Change a line, and the game changes at once. Write an endless loop, and the game plays on. [The game and its page](../unity/script-games.md) are written; [a Mac has to build them](../unity/MAC.md#the-games-made-of-scripts).
- **A better editor beside the games,** which have a plain field for text now: suggestions from the types of `stage`, a game in TypeScript, a link that carries a changed game, and Monaco, the editor of VS Code, as a switch. It loads only when somebody chooses it, on phones and tablets too.
- **A second one for events only:** the panel writes an offer, and the game beside it shows it.

The page itself is plain files, on GitHub Pages at first. The Worker comes later.

## Tools for who writes scripts and plugins

All of them have to work from a terminal, so that an AI agent can use them as well as a person. [tools/run](../tools/run/README.md) is the first one.

- **Save, and see it in the running game,** on the phone too: [tools/live](../unity/script-games.md#change-a-game-while-it-plays) does it for the sample *Script games*, and no real phone has tried it yet.
- **Windows from a server in a real app:** [the sample](../unity/windows.md) runs on a stand-in for Unity. [A Mac and two phones](../unity/MAC.md#windows-from-a-server) have to load the first real file, also with stripping *High*.
- **One script for all ages of an app:** [the plan](research/2026-12-31-apps-of-different-ages.md). Type files that write themselves, that know what an old app lacks, and a check before an upload. Compiled plugins can ask already; that somebody reminds them is not planned yet.
- **Scripts in TypeScript,** which Unity and the tools turn into JavaScript, and perhaps the phone.
- **A debugger for scripts:** stop at a line, look at the values, go on.
- **Which functions take how much time.**
- **Faster scripts as text:** a server could join a script with its engine into one file. [Research](research/2026-12-28-eighteen-ideas-for-speed.md), and nobody knows yet what it brings.

## Later, or when somebody asks

- NuGet and OpenUPM: the files fit both already.
- A look at the code by somebody from outside. [The texts for it](ask-for-a-review.md) are ready.
- More devices: [an iPhone](research/2026-12-31-on-an-iphone.md) ran for two minutes and needs a whole round, then more Android phones and old ones with 32 bits.
