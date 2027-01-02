# For an AI agent that works with PocketWasm

You write a plugin, a script or C# for a game that uses this engine. You change the engine itself? Then [AGENTS.md](../AGENTS.md) has the rules.

**You need no window, no Unity and no MCP server for most of it.** Each step below is a command that ends with 0 or says what is wrong.

## The way that works

1. **Read one page:** the row of your task in the table below.
2. **Write the plugin or script,** small, with one function.
3. **Run it:** `dotnet run -c Release --project tools/run -- FILE FUNCTION ARGUMENTS` in the folder of this repository. [What it says](../tools/run/README.md). An error has the function and, in scripts, the line.
4. **Then in the game.** What fails only there is most often a [missing part](../unity/first-plugin.md#it-runs-in-the-editor-and-fails-on-the-phone) of the app.

| The task | Read | Try it with |
|---|---|---|
| a script in TypeScript, JavaScript or Lua | [scripts.md](scripts.md), then [script-host.md](script-host.md) | `tools/run` with the `.js`, `.ts` or `.lua` file. Nothing there checks types |
| a game that is a script, or its script while the game runs | [script-games.md](../unity/script-games.md) | `node tools/live/live.mjs send FILE`, then `run`, `touch` and `look`. Without Unity: `test/ScriptGames/run.sh play ADDRESS CODE` |
| a script that opens, fills and moves windows | [windows.md](../unity/windows.md) | `test/Windows/run.sh`, which plays the sample without Unity |
| a plugin in Rust or C | [rust-plugin.md](rust-plugin.md), [first-plugin.md](../unity/first-plugin.md) | `tools/run` with the `.wasm` file |
| an event for players, in TypeScript | [programmer.md](../tools/scripts/docs/programmer.md) | `node tools/scripts/check.mjs event.ts`, which plays its tests, after `pnpm install --frozen-lockfile` in `tools/scripts` |
| C# around the engine | [module-store-instance.md](module-store-instance.md), [use.md](use.md) | `dotnet run`, as in [net.md](net.md) |
| a script for an app that is in the store | [a new version of the app](new-version.md#a-new-version-of-the-app): ask for what is new | `dotnet run -c Release --project tools/apps -- check FOLDER`, which says what each app lacks |
| a plugin for an app that is in the store | [doors.md](doors.md), and [one plugin for apps of different ages](compiled-plugins.md#one-plugin-for-apps-of-different-ages) | [tools/lower](../tools/lower/README.md) with `-for "$PARTS"`, which says what the app lacks |

## Where agents went wrong

- **A float as an argument:** `Call("half", 3)` passes the bits of a whole number and gives a wrong result without an error. Write `Bits.Of(3f)`.
- **A new `Module` for each call.** Reading and checking is the slow part: keep the module, and most often the instance too.
- **Guessing a name of the C#.** The comments in `src` are the reference: `git grep -n "public" src/PocketWasm/Instance.cs`.
- **Speed measured with .NET on a PC,** and told as that of a phone. Say what you measured. Steps are the same everywhere, time is not.
- **Raising *Million Steps* until an error goes away.** Look for the endless loop first: the error names the function. An honest call that reads much belongs into `Started`, or into `Begin`, which have *Million Steps For Long Work*.
- **Editing `Packages/com.emindeniz99.pocketwasm` in a game.** The next version of the package writes over it.
- **Publishing.** A person decides what players get: no upload, no release, no change of a live plan without their word.
