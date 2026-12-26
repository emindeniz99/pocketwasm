# Events for programmers

You write an event in TypeScript, and it reaches players without a new version of the game.

1. Open the panel, or work in your editor with `build.mjs` and `check.mjs`. Both use the same compilers and give the same module.
2. Import what the event needs from `"game"`. `game.d.ts` has the whole list; the game's team writes it once.
3. Export `start(settings)`, which the game calls when the event begins, and `touched()` for a touch on your offer.
4. Write tests: calls, answers and waiting times, and what has to happen. [How](../README.md#what-the-check-does)
5. Press **Check**. Read the yellow messages: they name what this compiler does otherwise than JavaScript.
6. Press **Save**. You get `NAME.wasm` and `NAME.json`. Somebody of the team puts both where the game looks.

```ts
import { askNow, giveReward, save, saved } from "game"

export function start(): void {
  if (saved() !== null) return
  // The script stands still here until the player answers. Frames and timers go on.
  if (askNow("A gift for you", ["Take"]) !== 0) return
  giveReward("gift", [{ kind: "gem", count: 5 }])
  save("taken")
}
```

**What to know**

- `Date.now()` is the time that the game gives, so use a server's time there. `Date.parse` loses the time of day: use `Date.UTC`.
- Give first, with `giveReward` and a name, and `save` then. The game gives each name once, also when it closes in between. When it refuses the gift, nothing is saved, and the player gets it the next time.
- The check begins the event once more with the settings that you save, so a wrong name in them does not pass.
- The price in steps is the same on each device. A call that takes more than the game allows ends the event.
- `check.mjs` also runs your text in Node, and Node keeps nobody in. Use it for scripts of people whom you trust; the panel and the MCP server do not run a text there.
