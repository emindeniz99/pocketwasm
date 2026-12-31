# What comes next

As of 2026-12-31. The order can change, and [an issue](https://github.com/emindeniz99/pocketwasm/issues) can change it. What is settled and why stands in [the decisions](decisions.md).

## Before 0.1.0

1. All checks green on GitHub.
2. The repository becomes public.
3. Somebody installs it from the public address as a stranger would, in Unity and in .NET.
4. **0.1.0, for games:** the Unity package, the package for .NET as a file, the script engines. [The steps](versions.md#a-release-step-by-step).

## 0.2: the same plugins on a server

The game and its server shall give the same answer to the same plugin, event or script.

1. **A trial first:** PocketWasm itself as one WebAssembly file, in Java, in Node and in a Worker of Cloudflare. Does it run, how large is it, how long does it take? [What is known so far](research/2026-12-31-the-same-plugin-on-a-server.md). Speed matters less than on a phone: a server mostly checks things.
2. **One list of cases for all.** Each platform plays it, and each answer has to be that of PocketWasm in a game. The engines that Java and Node have themselves play it too, as a second opinion.
3. **An example to copy for each:** Java, Node, Cloudflare Workers and .NET, with plugins, events in TypeScript, JavaScript and Lua.
4. **Packages** on Maven and npm about a month later. Other languages when somebody asks.

## A page to try it

- Write JavaScript or Lua and run it, in the browser.
- [The event panel](../tools/scripts/README.md#the-panel), to try without installing it.
- A plugin that runs on a Worker too, with both answers side by side.
- **A small Unity game in the browser with this engine, and its script beside it.** Change a line, and the game changes at once. Write an endless loop, and the game plays on. [The game and its page](../unity/script-games.md) are written; [a Mac has to build them](../unity/MAC.md#the-games-made-of-scripts).

## Tools for who writes scripts and plugins

All of them have to work from a terminal, so that an AI agent can use them as well as a person. [tools/run](../tools/run/README.md) is the first one.

- **Save, and see it in the running game,** on the phone too: [tools/live](../unity/script-games.md#change-a-game-while-it-plays) does it for the sample *Script games*, and no real phone has tried it yet.
- **A debugger for scripts:** stop at a line, look at the values, go on.
- **Which functions take how much time.**
- **Faster scripts as text:** a server could join a script with its engine into one file. [Research](research/2026-12-28-eighteen-ideas-for-speed.md), and nobody knows yet what it brings.

## Later, or when somebody asks

- NuGet and OpenUPM: the files fit both already.
- A look at the code by somebody from outside. [The texts for it](ask-for-a-review.md) are ready.
- More devices: an iPhone, more Android phones, old ones with 32 bits.
