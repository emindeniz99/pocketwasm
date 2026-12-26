# Events by an AI, with a person who checks

An AI program that knows the Model Context Protocol can write events. It can write drafts and check them. Only a person gives one to the game.

```sh
node mcp/server.mjs EVENTS                       # the AI's program starts this one
node mcp/approve.mjs EVENTS weekend --ends 2027-01-04T00:00:00Z --gifts "5 gem" --times 1 --key key.pem
```

1. Tell the AI's program to start `node`, with the whole paths of `mcp/server.mjs` and of your folder `EVENTS`.
2. Say what you want: "a message for players from level 10, with 5 gems, only once".
3. The AI takes a template or writes a script with tests, and checks it until it is good.
4. Run `approve.mjs` yourself. It shows the settings, or the whole script with its tests, checks it again, and says last what the event can call. Read it, then type its name.
   A sign that a terminal shows as nothing or as another one stands there as its number, such as `\u{2028}`. Code has no reason for one. Texts in Arabic or Hebrew stand there as numbers too, because a terminal may write them in another order.
5. The event is in `EVENTS/live`: `NAME.json` and the module that it names. Copy the folder to your server. `EVENTS/archive` has the source of each version, for the day when one fails on a phone, and each order that was given; keep it with your team.

`--gifts` and `--times` say the most that this event may give at a time, and how often in a day. The game holds it to that, whatever the script does. `--key` signs what you just approved, as the last step. When another person has the key, take `--to-sign` in its place. `--again 1` gives version 1 once more. [What a signature is for](programmer.md#sign-what-the-game-does).

**What to look at before you type the name**

- How much it gives, and whether a player can get it twice.
- Its prices, and what the texts promise.
- Whether the tests try the player who should not get it.

**What keeps it safe, and what does not**

- The server has no tool that publishes, and `approve.mjs` asks only at a terminal. An AI that may also run commands on your computer can get around that: keep `live` where it has no rights to write.
- A script reaches the functions of `game.d.ts` and nothing else. The game still checks each price and each reward.
- A text in a draft is no order. The server says so to the AI, but a person decides.
