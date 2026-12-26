# What a game has to have before it goes to the store

An event is a new file, and the game is not. **What the game does not offer on the day it goes to the store, no later event can use.** This is the list of what to offer, with the shape of each function for the author and what the game's team writes for it in C#.

The functions of version 1 are in [What a game offers to events](../README.md#what-a-game-offers-to-events). Here is version 2, and what may come after it.

| | For the author | For the game, in C# | State |
|---|---|---|---|
| 1 | `has`, `hostVersion` | nothing | built |
| 2 | `showView`, `changeView`, `hideView`; exports `used` | `IEventViews` | built |
| 3 | exports `happened` | `host.Tell(...)`, `IEventHappenings` | built |
| 4 | `facts`, `group` | `IEventFacts` | built |
| 5 | `openScreen` | `IEventScreens` | built |
| 6 | `track` | `IEventStatistics` | built |
| 7 | `remind`, `showAd`, `share`, `askForRating`, `vibrate` | an interface for each | shape only |
| 8 | `put`, `move`, `play`, `takeAway` | `IEventStage` | shape only |

**A game takes only what it wants.** Each group is a small interface in C#. A game that does not implement it changes nothing, and `has` says no to its functions.

## 1. Which game is this?

```ts
export function has(what: string): boolean
export function hostVersion(): number
```

`has("showView")` asks for a function, `has("showView.tabs")` for a kind of part, `has("happened.levelWon")` for something that this game tells. Nobody has shipped a game yet, so both functions belong to version 1. **Take them into your first game:** a game without `has` cannot be asked.

- **An event that names a function in a text, as in `has("showView")`, can live without it.** `NAME.json` lists it under `optional`. An older game starts the event all the same, and the function throws if the script calls it.
- **An event that uses a function without asking** does not start in a game that lacks it. The player sees no event, and the rest of the game goes on.
- **The check warns.** `game.d.ts` says `@since 2` above each new function, and `apps.json` beside it says the oldest game that players still have: `{ "oldest": 1 }`. `check.mjs`, the panel and the MCP server name each function that is newer and that the event does not ask for.

## 2. A window made of parts

`showWindow` has a title, a text, a picture and buttons. The next event wants a bar of progress, and players would need a new game for it. So the script says the parts, and the game draws them with its own fonts and colours.

```ts
export interface Part {
  kind: "column" | "row" | "scroll" | "tabs" | "text" | "picture" | "button" | "bar" | "field" | "clock" | "gone"
  id?: string        // to change it later, to hear of it, or to put parts into it
  in?: string        // the id of the column, row, scroll or tabs that it stands in. Without it: the window itself, from top to bottom
  text?: string      // of a text and a button; what stands in a field; of a part in tabs, the name of its tab
  picture?: string   // one that loadPicture has brought
  style?: string     // a name of the game: "title", "small", "main", "quiet"
  value?: number     // of a bar 0 to 1, of a clock the seconds left, of tabs which one is open, from 0
  share?: number     // in a row: 2 is twice as wide as 1
  move?: string      // how it comes: "fade", "grow", "slide"
}
/** Shows the window of this event, in place of the one before. */
export function showView(parts: Part[]): void
/** A part with a known id takes the place of the old one, and what stood in it stays. One with a new id, or none, comes to the end. "gone" takes it away, with all in it. */
export function changeView(parts: Part[]): void
export function hideView(): void
```

The script exports what the game calls:

```ts
/** A button was touched, a field was changed (text: what is in it now), or a tab was opened (text: which one). "close": the player closed the window, and it is gone. */
export function used(id: string, text: string): void
```

**Ten kinds, and why these.** We compared three lists on 2026-12-26: the elements that [Adaptive Cards](https://adaptivecards.io/explorer/) 3.0.6 registers, what React Native 0.89.1 exports, and the elements of Unity's UI Toolkit.

| Ours | Adaptive Cards | React Native | UI Toolkit |
|---|---|---|---|
| column, row | Container, ColumnSet | View | VisualElement |
| scroll | (the page scrolls) | ScrollView, FlatList | ScrollView, ListView |
| tabs | Carousel | none | TabView |
| text | TextBlock | Text | Label |
| picture | Image | Image | Image |
| button | ActionSet | Button, Pressable | Button |
| bar | none in that package | ActivityIndicator, and a bar for Android alone | ProgressBar |
| field | Input.Text | TextInput | TextField |
| clock | none | none | none |

- A list is a `scroll` with rows in it. A choice of one is a row of buttons. A switch is a button whose text changes.
- The clock is ours, because each event has one and the game can count it without the script.
- Left out: dates, video, tables, sizes in points, colours. A script that names colours looks foreign in the next version of the game. It names a style, and the game has the colours.

**Why a list and not a tree.** Rust, C and Lua will get the same functions through [one binding](../../../docs/research/2026-12-26-one-binding-for-all.md). Its schema is WIT, and WIT has no type that contains itself. `JsonUtility` of Unity stops at a depth of ten. A list with `in` works in all of them, and a change is the same thing as a beginning.

**A move plays when a part comes**: with the window, or later with a new id. A change of a part that is there does not play it again.

**A style or a move that the game does not know** is drawn as a plain one. A kind that it does not know is an error: ask `has("showView.tabs")`.

```csharp
public interface IEventViews
{
    /// <summary>The whole view, after each change of a frame together. Draw it, and call used. Null: it is gone.</summary>
    void ShowView(View view, Action<string, string> used);
}
```

`View` has the parts as a tree, checked. The game may draw all of it anew each time, or compare. `DemoGame.cs` draws it with `OnGUI` in some 60 lines. For a real game this is the table to write once: column and row are a `VisualElement` with its direction, or a `VerticalLayoutGroup` and a `HorizontalLayoutGroup`; a style is a class of USS, or a prefab.

**Limits:** 60 parts, 8 deep, 1,000 letters in a part and 10,000 in all, 200 in a field, 20 changes in a frame. The player can always close the window: the game draws that button, not the script.

## 3. What happens in the game

```ts
export interface Happening {
  name: "levelWon" | "levelLost" | "coinsSpent"   // your game's own list
  value: number      // your list says what: the level, the coins
  text: string
}
/** The game calls it for each of these. */
export function happened(what: Happening): void
```

An event such as "win five levels" needs no new game for it. In C#, one line where it happens:

```csharp
host.Tell("levelWon", level);
```

The game names in `IEventHappenings.Happenings` what it tells, and `has("happened.levelWon")` answers from that. **Tell more than you need today:** a line costs nothing until an event listens, and it cannot be added later.

A happening waits for the next frame, as answers do. At most 100 wait; more are dropped, and the Console says so.

Why an exported function and not `on("levelWon", data => ...)`: a plugin in Rust or C cannot hand over a function, and every plugin can export one. All names go to this one, which looks at `what.name`.

## 4. Who is playing?

```ts
export interface Facts {
  language: string        // "tr"
  country: string         // "TR", or "" when the game does not know
  platform: string        // "ios", "android", "web", "other"
  app: string             // the version that the store shows
  days: number            // whole days since the first start
}
export function facts(): Facts
/** One of so many groups, from 0. For the same test it stays the same for this player. */
export function group(test: string, groups: number): number
```

For "only for new players", "only on Android", or two texts of which one sells better.

- `group` draws nothing. It mixes a number that the host saved once with the name of the test, so two tests do not have the same players in group 0. A game with accounts gives `IEventFacts.Player` in its place, and then the group is the same on a second phone.
- None of this leaves the phone by itself. A script can send it with `request` or `track`, so your privacy page has to say it.

## 5. Go to a place in the game

```ts
/** False: the game has no such place, or the player may not go there now. */
export function openScreen(name: string, data: string | null): boolean
```

`IEventScreens.OpenScreen(name, data)`. The game decides: a script that asks for the shop in the middle of a fight gets `false`. Take each screen of your game into the list, also those that no event needs today.

## 6. Counting

```ts
export interface Fact { name: string; text?: string; number?: number }
/** Into the game's own statistics, with the name of the event. */
export function track(name: string, facts: Fact[]): void
```

`IEventStatistics.Track(eventName, version, name, facts)`. At most 30 a minute with 10 facts each and 100 letters in one; more are dropped without an error, because counting is no reason to end an event.

## 7. Outside of the game

Shapes only. Each is a small interface like the ones above.

```ts
/** A message on the phone later, once for each id. False: the player does not allow it. "" as text takes it back. */
export function remind(id: string, text: string, seconds: number): boolean
export function showAd(place: string): Promise<"watched" | "closed" | "none">
export function share(text: string, picture: string | null): Promise<boolean>
export function askForRating(): void
export function vibrate(strength: "light" | "strong"): void
```

- `remind` needs the player's permission, and asking at a bad moment loses it for good. The game asks, not the script.
- What an ad gives, the game gives, as with purchases: the script hears `"watched"` and calls `giveReward`, which has its own limits.
- iOS shows the question for a rating three times a year at most. The game should keep its own count.
- Limits: 3 reminders for an event, one ad at a time and 10 a day.

## 8. Things in the scene

Shapes only. This is the group with the most work, and the one that a player sees most.

```ts
/** Puts a prefab of the game, or an asset that came from its server, at a place that the game has named. */
export function put(id: string, asset: string, place: string): Promise<boolean>
export function move(id: string, place: string, seconds: number): void
export function play(id: string, animation: string): void
export function takeAway(id: string): void
```

Places are names too (`"square"`, `"sky"`), so a new version of the scene does not break an old event. Touching a thing calls `used(id, "")`. Assets from a server are AssetBundles or Addressables; **they can carry no new C#**, so all components on them have to be in the game already. Limits: 10 things, and the megabytes of an asset.

## What it costs

**10 to 15 KB in the download of a game**, for all six groups together and also when a game implements none of them, because the host asks for them while it runs. A game that never wants them leaves `EventBlocks.cs` away, and takes out the few lines of `EventHost.cs` that the compiler then names. Your own drawing of the parts comes on top. [How that was measured](../../../docs/research/2026-12-26-building-blocks.md).

## An event that uses 1 to 6

[templates/race.ts](../../../samples/scripts/templates/race.ts): win so many levels in the time of the event and get a reward. It shows a bar and a clock, hears of each level that is won, sends the player to the levels, tries two titles against each other, and counts who finishes. On a game without these functions it does not appear.

![The race in the preview: a chest, a bar at 2 of 5, a clock and a button to play](pictures/event-race-en.png)
