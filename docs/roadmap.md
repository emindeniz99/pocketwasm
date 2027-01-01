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
2. **One list of cases for all.** [It is there](../tools/server/test/cases.mjs), and .NET, the Worker and the page give the same bytes for its 110 cases. Java is next. Each platform plays it, and each answer has to be that of PocketWasm in a game. The engines that Java and Node have themselves play it too, as a second opinion.
3. **An example to copy for each:** Java, Node, Cloudflare Workers and .NET, with plugins, events in TypeScript, JavaScript and Lua. [The one for Cloudflare](../samples/server/worker/README.md) is there, for scripts and events.
4. **Packages** on Maven and npm about a month later. Other languages when somebody asks.

## A page to try it

The page is there: [tools/page](../tools/page/README.md) runs scripts and plugins in the browser, with the event panel beside them and small Unity games whose scripts change while they play. [The maintainer publishes it](publish-page.md). Still to come:

- **A script that runs on a Worker too, with both answers side by side,** is built and waits for [its publishing](publish-server.md). A plugin could follow.
- **[A game for events](../tools/page/README.md#change-a-game-that-is-in-the-store)** is built, with a form beside it: an offer, daily rewards, a lucky wheel. [A Mac](../unity/MAC.md#the-build-for-the-demo-page) has to build it and look at it, and then it can go online. The panel could write such an offer later.

The page itself is plain files, on GitHub Pages at first.

## Tools for who writes scripts and plugins

All of them have to work from a terminal, so that an AI agent can use them as well as a person. [tools/run](../tools/run/README.md) is the first one.

- **Save, and see it in the running game,** on the phone too: [tools/live](../unity/script-games.md#change-a-game-while-it-plays) does it for the sample *Script games*, and no real phone has tried it yet.
- **Windows from a server in a real app:** [the sample](../unity/windows.md) runs on a stand-in for Unity. [A Mac and two phones](../unity/MAC.md#windows-from-a-server) have to load the first real file, also with stripping *High*.
- **One script for all ages of an app, in a real Unity:** [it is built](new-version.md#a-new-version-of-the-app), and only a stand-in for Unity has played it. [A Mac](../unity/MAC.md#the-files-for-scripts-and-old-apps) has to look at it. That somebody reminds the writer of a compiled plugin to ask is not planned yet.
- **TypeScript on the phone:** [what it costs](research/2026-12-31-types-that-know-old-apps.md), and nobody needs it so far.
- **Which functions take how much time.**
- **Faster scripts as text:** a server could join a script with its engine into one file. [Research](research/2026-12-28-eighteen-ideas-for-speed.md), and nobody knows yet what it brings.

## Later, or when somebody asks

- **A debugger for scripts:** stop at a line, look at the values, go on. Not before QuickJS-ng has one itself, [which they work at](https://github.com/quickjs-ng/quickjs/pull/1421): it would be the largest change of ours in an engine of others. Lua has what it takes in its own library. Until then an error names its line and its calls, and [tools/live](../unity/script-games.md) runs a line in the game that plays. A debugger for WebAssembly itself helps nobody who writes scripts.
- NuGet and OpenUPM: the files fit both already.
- A look at the code by somebody from outside. [The texts for it](ask-for-a-review.md) are ready.
- More devices: [an iPhone](research/2026-12-31-on-an-iphone.md) ran for two minutes and needs a whole round, then more Android phones and old ones with 32 bits.
