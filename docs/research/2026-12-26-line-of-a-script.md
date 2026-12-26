# Which line of a script failed?

A script for an event is TypeScript that JZ 1.0.3 compiles to WebAssembly. When it fails on a phone, a programmer wants the line. Since 2026-12-26 the script says it itself.

## Why not a source map

- **JZ writes one only without its optimizer.** For `samples/scripts/offer.ts` such a module had 104,278 bytes in place of 76,881, and it frees no memory between calls. Nobody would send it to players.
- **The optimized module can have the names of its functions, and no lines.**
- **A map would miss most failures.** When a script throws, the glue around it catches the error and hands it to C#. By then the place is gone, and the core sees no trap.

## What it does

`tools/scripts/lines.mjs` writes a note before each statement: a number for the file and the line, kept in one variable. An error takes that number with it to C#. After a limit, C# asks the script for it (`$where`). A function sets the number back when it returns, so the line is that of the caller again.

The notes stand in the text itself, so csharp-js-engine and Node say the same line without a change in either.

## Is it right?

`tools/scripts/test/lines.mjs` fails in eight ways on four engines: directly, in a function of another file, in a timer, after an `await`, in a promise that nobody waits for. Each engine said the right line each time. A loop without an end was tried on WasmCore alone, since the others have no limit.

## What it costs

`node docs/research/scripts/script-lines.mjs`, in a cloud container. Steps are those of WasmCore over all tests of the script.

| Script | Bytes | With Brotli | Steps |
|---|---|---|---|
| `offer.ts` | +1.0 % | +0.8 % | +2.7 % |
| template countdown | +0.6 % | +0.4 % | +0.8 % |
| template daily | +0.2 % | +0.5 % | +0.2 % |
| template hunt | +1.4 % | +2.0 % | +4.2 % |
| template message | +0.6 % | +0.7 % | +0.7 % |
| template offer | +1.3 % | +1.0 % | +2.2 % |
| template questions | +0.7 % | +0.7 % | +0.8 % |
| template treasure | +0.5 % | +0.5 % | +0.6 % |
| template wheel | +0.6 % | +0.1 % | +0.6 % |
| a loop that only counts | +0.4 % | +0.2 % | +40.0 % |
| objects and texts | +0.9 % | +1.5 % | +2.0 % |

`build.mjs --fast` leaves the notes out. So does scriptc.

## Limits

- The line is that of a statement, or of a short function. A statement over five lines gives its first one.
- After a function has thrown and the script caught it, the number is the one of that function until the next statement.
- No phone has run it, and no real server has got a report. `unity/Trial/check.sh` did not get as far as the events here: the module `asks2.wasm` that it wants was empty in this container.

## What it found

JZ lost the error of a promise that nobody waits for. Node reports it. The notes catch it now, and C# gets it through `Script.Unhandled`. **A game that does not set `Unhandled` gets an exception there that it did not get before.**
