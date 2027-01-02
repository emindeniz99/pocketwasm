# Games made of scripts

The sample *Script games* has seven small games. **Each is one script, in JavaScript or Lua:**

- `arena.js`: monsters, shots that fly by themselves, and a shop.
- `board.lua`: a garden on which equal plants are pulled together.
- `towers.js`: beetles on a way, and towers beside it.
- `weather.lua`: three of a kind in a row, chains that count more, and lightning. Change `KINDS` to 3 and pull once.
- `quiz.js`: questions against the clock. Some are texts and some are functions that draw, so a script from a server brings a new kind of question too. Write one of your own at the top.
- `topple.js`: a tower in 3D on a table in the air. Pull to turn it, tap to shoot, and all of it has to go over the edge. Change `BALL` to 3, or `GRAVITY` to -3.
- `sand.lua`: coloured sand in glass jars, poured until each jar has one colour. With `SLOPE` at 0 it is water.

Below them is one host in C#, the same for all: it puts things on the screen, moves them, hears the finger, makes sounds and keeps data.

You change a line while the game plays, and the game changes. The gold, the monsters and the hero stay. A mistake shows its line, and the game plays on with the script from before. So it does after an endless loop.

## Start

1. *Edit > Project Settings > WebAssembly*, tick *One class for all guests*, *Apply*.
2. *Window > Package Manager > WebAssembly > Samples*, import *Script games*.
3. Put the component *Script Games* on an empty object and press Play. *Games* of the component says which game comes first.

`topple.js` needs *Physics*, one of Unity's own packages. A new project has it. A project without it has all other games.

## Change a game while it plays

You need a clone of the repository and Node 18 or later. In the folder of your scripts:

```sh
node $WASM/tools/live/live.mjs serve arena.js board.lua
```

Take the texts from the sample's `Resources`, or begin with your own file. It prints an address and a code. **In the editor** put the component *Live Link* beside *Script Games* and press Play. Save `arena.js`, and the game has it. A file that ends in `.ts` loses its types on the way, so write your own game in TypeScript: your editor knows all that `stage` has.

**The Console says that http is not allowed?** Set *Project Settings > Player > Other Settings > Allow downloads over HTTP* to *Allowed In Development Builds*.

**On a phone:**

1. Start the server with `--lan`. Phone and computer have to be in the same network.
2. Write the address and the code that it prints into *Address* and *Code* of *Live Link*.
3. Make a *Development Build*. In a release *Live Link* does nothing. **Take it out before one all the same:** the address and the code are fields of the scene, so they would be in the app for everybody to read. Whoever has the code and is in your network while `tools/live` runs gets your scripts. The Console warns in the editor, each time you press Play, as long as *Code* is filled in. Nothing looks at it when you build.

An Android phone on a cable needs no `--lan`: `adb reverse tcp:8123 tcp:8123`, and leave the address as it is.

**From a terminal,** also for an AI agent, while the server runs:

```sh
live="node $WASM/tools/live/live.mjs"
$live send arena.js                 # the script, and whether it runs
$live run "state.gold = 100"        # a line in the script that plays, and its value
$live touch 0 14                    # a finger: 0 0 is the middle, y goes up
$live look screen.svg               # what is on the screen, the state, and a picture
$live lines                         # what the game printed, and its errors
```

`send` ends with 1 when the script has a mistake, and says its line. [All commands](../tools/live/live.mjs) stand at the front of the file.

**Who can send scripts:** who has the code. It never goes over the network: each message has a sum over its text, a new number and the code. Without `--lan` nobody but your computer reaches the server at all. Who listens in your network can read the scripts, for this is http.

## Write a game

In TypeScript, as `chest.ts`. [Unity takes the types away](first-script.md#from-your-server), and the same without them is JavaScript:

```ts
stage.view(100, 100)                      // the screen shows this much at least. 0, 0 is the middle

function start() {                        // a new game
  state = { gold: 0 }                     // what stays when you change the script
}
function build() {                        // after start, and again after each change
  gold = stage.text('', 0, 40, 8, 'yellow')
  chest = stage.add('box', 0, 0, 20, 15, 'brown')
  stage.count(gold, state.gold)
}
function touch(what: string, x: number, y: number, thing: number) {   // "down", "up", "press" of a button, "drop"
  if (what !== 'down' || thing !== chest) return
  state.gold += 5
  stage.count(gold, state.gold)
  stage.flash(chest)
  stage.rise('+5', x, y, 'yellow')
  stage.sound(500, 1200, 0.1)
}
let gold: number, chest: number
```

There are two more functions: `frame(seconds)` in each frame, and `arrived(thing)` when a way has ended. Leave out what you do not need.

- **Say things once.** `stage.move(shot, x, y, 0.7)` is one call, and C# does the rest. A game that moves its things in `frame` makes a call for each of them in each frame, about 20 µs each on a cheap phone.
- **`state` holds numbers, texts, lists and tables.** A function in it cannot be kept. In Lua a table is a list or has names, and a list has no holes: write 0 for an empty place.
- **A thing in a group stays** when the script changes: `stage.group(id, 'monsters')`. All others go, and `build` makes them anew.
- **Pictures are text:** `stage.picture('heart', ['.r.r.', 'rrrrr', '.rrr.', '..r..'])`. Letters are colours. Beside them there are circle, box, ring, triangle, diamond, star and glow.
- **No emoji:** in a browser Unity has the letters of its own font only.
- **Smooth things without a file:** `stage.corners(id, [x, y, x, y, ...], [colours])` gives a thing corners of its own. Colours run into each other, and `'#ffffff80'` is half to be seen. The jars of `sand.lua` are made of that: glass, light and sand. `stage.add('sand', ...)` has grains.
- **Things that go together:** after `stage.join(cork, jar)` the cork goes wherever the jar goes, and turns with it.
- **All 32 functions** with a line for each: `Stage.cs` of the sample, or `stage.d.ts` and `stage.d.lua` for your editor, which Unity writes into the folder that you choose with *Tools > WebAssembly > Write Files For Guests*.

### In 3D

`world` stands beside `stage`. Unity's own physics lets the things fall, and your script has the rules:

```ts
world.material('wood', '#dba76a', 'wood')             // a name, a colour and a look: plain, wood, stone, glass, metal
world.material('iron', '#3b4254', 'metal', 7)         // seven times as heavy
function build() {
  world.look(25, 16, 15)                              // turned by 25 degrees, 16 from above, 15 metres away
  world.add('box', 0, -0.5, 0, 6, 1, 6, 'wood', 0, true)   // the table. true: it stays where it is
  for (let i = 0; i < 6; i++) world.group(world.add('box', 0, i + 0.5, 0, 1, 1, 1, 'wood'), 'tower')
}
function touch(what: string, x: number, y: number) {
  if (what !== 'up') return
  const [, toX, toY, toZ] = world.under(x, y), [eyeX, eyeY, eyeZ] = world.eye()   // what lies under the finger
  const ball = world.add('ball', eyeX, eyeY - 1, eyeZ, 0.9, 0.9, 0.9, 'iron')
  world.push(ball, (toX - eyeX) * 2, (toY - eyeY + 1) * 2 + 2.5, (toZ - eyeZ) * 2)
}
function frame() {
  for (const id of world.below(-2)) world.remove(id)  // what fell from the table
}
```

- **Forms:** box, ball, post, barrel, cone and rock, in metres. `world.join(leaves, pot)` makes one thing of two.
- **Who hit whom:** `world.knocks(5)` once in a frame, with how hard. Glass that breaks and a barrel that goes off are rules of `topple.js`, and not of the host.
- **`stage` lies in front of it,** with its texts, buttons, sounds, `shake` and `pace`. `world.seen(x, y, z)` says where a place of the world is on the screen.
- **Light and shadow are in two small shaders** of the sample. They ask for no light, no shadow map and no texture, and are made for the Built-in and the Universal Render Pipeline.
- **The physics is beside yours:** a scene of its own, so nothing of your game touches the tower.

The host is yours. When your game wants more, write a public method into `Stage.cs`, and scripts have it. **No C# comes into an app after its release,** so what a script of a later day shall use has to be there from the first one. That goes for `world` too.

## On a web page

The folder `WebPage~` of the sample is a template: the script on the left, the game on the right.

1. Copy the folder as `Assets/WebGLTemplates/ScriptGames`, and choose *Script Games* in *Project Settings > Player > Resolution and Presentation*.
2. Take the tick *The browser's engine* in *Project Settings > WebAssembly*, if you want the box on the page that compares both engines.
3. Build for WebGL, and put the folder on a server.

**The field for the script is plain.** [The page to try PocketWasm](https://emindeniz99.github.io/pocketwasm/game/) has a better one there, with suggestions, TypeScript, the editor of VS Code as a choice, and a button to share a script. For your own page:

1. In a clone of the repository [build that page](../tools/page/README.md), and copy its folder `editor` beside your `index.html`.
2. Your `Stage.cs` has more than ours? Put the `stage.d.ts` and `stage.d.lua` that Unity wrote for you into that folder.
3. Write these lines before `</head>` of `index.html`:

```html
<link rel="stylesheet" href="editor/editor.css">
<script type="module" src="editor/games.js"></script>
```

An editor of your own can come in the same way: `scriptPage` in `page.js` says what the page asks of it.

**At first PocketWasm runs the scripts there, as on a phone.** The box gives them to the browser's own engine, which a phone does not have. The page shows the time of both. For a game that you ship for browsers, take [the browser's engine](settings.md#webgl).

## Frames a second

*Frame Rate* of the component is 0 at first: as many as the screen shows. A browser follows its screen by itself, 120 times a second where the screen does. On a phone Unity begins with 30, so the sample sets the rate of the screen there. **An iPhone or iPad with 120 needs one tick more:** *Project Settings > Player > iOS > Other Settings > Enable ProMotion Support*, which a new project does not have. Without it the rate is 60 ([Unity](https://docs.unity.com/en-us/engine/6000.0/script-reference/unityengine/application/targetframerate)), and with it the battery is empty sooner.

*Show Speed* is the small line in the corner: frames a second, and what the script takes of a frame. A frame has 8.3 ms at 120 and 16.7 at 60.

## Limits

- A script may take 5 million steps in a frame, *Million Steps* of the component, and five times as many while it is read. All calls of `arrived` in a frame share the steps of one: what is left over comes in the next frame, in its order, and 1,500 can wait. An endless loop holds the game up for that long: 10 to 25 ms on a PC, and more than 0.1 s on a cheap phone.
- `stage.hits` and `stage.near` compare 500,000 things in a frame at most, all calls together: each call looks at all things on the screen, and `hits` at each pair of its groups. That is 700 shots against 700 monsters; the games need some 900 at most. More is an error in the script.
- `stage.save` keeps 100,000 letters for each game, all its names and texts together, and 10,000 in one text. They are one key of `PlayerPrefs`, `script-games/arena.js`, which is written at the end of a frame.
- When a loop begins in the middle of a game, the game goes on from a second ago at most.
- An endless loop has no line in its message, only the function of yours in which it ran.
- `world` has 200 things at most, and 60 steps of its physics in a second. A phone that is too slow for that gets a slower game and not fewer frames.
- One finger, and no camera that follows on the flat stage.
