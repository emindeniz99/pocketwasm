# From an idea to a phone

An event is two files: `NAME.VERSION.wasm`, which is what happens, and `NAME.json`, which says what it is. You make them in the panel, a page in your browser, and give them to the game.

**You only want to see it?** Ask a programmer for the address of the panel, or let them start one: [four commands and a minute](../README.md#the-panel). Then go through [the six steps for a designer](designer.md): nothing in them needs a game.

## Once, with a programmer: 1 to 5

Before your game goes to the store, look through the [building blocks](building-blocks.md): what it lacks on that day, no later event can use. **Read [what a studio has to know](building-blocks.md#what-a-studio-has-to-know) there:** what an event may take from a player, what can leave the phone, and which screens it can open.

1. Copy the folder `samples/scripts` of the repository and make it yours: put your own pictures as PNG into its `pictures`, 512 by 512 like those that are there. Then make the panel with `--game` and that folder, and put it where your team can open it. [How](../README.md#the-panel)
2. Put the package WebAssembly into the Unity project. [How](../../../unity/README.md#install) Any choice in *Project Settings > WebAssembly* runs the events of the panel, also **Tiny**.
3. Copy into `Assets`: `Script.cs`, `JzScript.cs` and `Utf8.cs` from `tools/scripts/csharp`, and `EventHost.cs`, `EventViews.cs`, `EventBlocks.cs`, `EventOutside.cs`, `EventStage.cs`, `EventOrder.cs`, `UnityGame.cs`, `UnityEvents.cs` and `DemoGame.cs` from `host` of your folder of step 1, and `Checks.cs` from `src/WasmCore`. Copy `Files/files.wasm` of the package into `Assets/Resources`: with it the game keeps what events save.
4. Copy the PNG files of `pictures` into `Assets/Resources/events`, also your own. Put sounds and effects for events there too. Write their names down: small letters, digits, - and _.
5. Make an empty scene with one object and add the component **Demo Game** to it. This is your test game. Tick **Any Time**, so that an event can be tried before it begins.
   Write the words that players read, such as `gold` and `Close`, in their language into its fields. **Server** may stay empty; with an address, `https://` in front, the game asks it for `/events/...` and sends it reports of failures.

## For each event: 6 to 12

6. **Say it in one sentence.** Who gets it, what do they see, what do they get, and when is it over? "Players from level 5 find a chest this weekend, with 100 gold, once."
7. **Choose a template** in the panel: [offer, seven days of rewards, wheel of fortune, questionnaire, treasure hunt](five-events.md), message, countdown, level race, balloon or treasure. The sentence above is **treasure** with *From which level on* at 5. None fits? Ask a programmer for a new one.
8. **Fill in the form.** For pictures, sounds and effects write the names of step 4. At its end each form asks who gets the event: from which level on, from how many days after the first start on, who has bought before or has not, and in which countries. Whoever has begun an event goes on with it.
9. **Play it in the panel** as three players: one who should get it, one who should not, and one who comes a second time.
10. **Press Check, then Save.** Choose a name and a version. Write when it begins and ends, in UTC.
11. **Try it on a phone.** Put both files into `Assets`, pull them onto **Module** and **About** of Demo Game, and press *File > Build And Run* with the phone connected.
    - Look at long texts, and at the smallest phone that you support.
    - Switch the network off and begin again.
    - For the second day, set the date of the phone one day on.
    - The test game keeps the player and what they got. To begin as a new player, remove the app and install it again.
12. **Give `NAME.VERSION.wasm` and `NAME.json` to the person who puts them on the server.** `NAME.json` takes the place of the one before, and names the module. A browser that has saved it before may call it `NAME (1).json`: give it its name again. Keep `NAME.VERSION.source.json` with your team.

**To change an event**, choose that third file under **Open a saved event**. The form is filled in again, and the version is the next one. A player who had a turn or a reward today does not get another one because the version is new.

**To bring events to players**, your finished game has to download them. That is a programmer's work, once: [how](programmer.md#in-your-own-game).

## When something is wrong

| You see | It means |
|---|---|
| the module needs a part that WASM_NO_EXCEPTIONS took out | The event was made by an older panel, and the game was built with **Tiny**. Save it again with the new panel |
| No event: not now | The phone's clock is before the beginning or after the end. **Any Time** of Demo Game tries it all the same |
| the panel or the check: ... came with version 2 of the game | Players with an older game do not get this event. `apps.json` beside `game.d.ts` says which version is the oldest that they have |
| the script needs a function of the game that is not there | The event is newer than this game: players need an update, or take another template |
| an event cannot give ... | It gives more than the game allows. A programmer changes `EventRules` in `EventHost.cs` in both places, your folder and `Assets`, and makes the panel again |
| out of fuel | A limit of steps: the event works too long in one go. Tell a programmer |
| A sentence on the screen of the test game, or a warning in the Console | The event failed. The Console has the report, with the line |
| Your server gets something at `/events/failed` | The event failed on a phone. A programmer pastes it into the panel and sees the line: [how](programmer.md#when-it-fails) |
| The picture is missing | The name is wrong, the file is not in `Assets/Resources/events`, or there is no network. The event goes on without it |

Nobody has tried this page on a phone yet. The panel and the C# are tested on a computer, and Unity's own compiler takes the parts for Unity.
