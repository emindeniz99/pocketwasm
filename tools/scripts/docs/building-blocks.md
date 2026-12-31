# What a game has to have before it goes to the store

An event is a new file, and the game is not. **What the game does not offer on the day it goes to the store, no later event can use.** This is the list of what to offer, with the shape of each function for the author and what the game's team writes for it in C#.

The functions of version 1 are in [What a game offers to events](../README.md#what-a-game-offers-to-events). Here are versions 2 and 3.

| | For the author | For the game, in C# | State |
|---|---|---|---|
| 1 | `has`, `hostVersion` | nothing | built |
| 2 | `showView`, `changeView`, `hideView`; exports `used` | `IEventViews` | built |
| 3 | exports `happened` | `host.Tell(...)`, `IEventHappenings` | built |
| 4 | `facts`, `group` | `IEventFacts` | built |
| 5 | `openScreen` | `IEventScreens` | built |
| 6 | `track` | `IEventStatistics` | built |
| 7 | `remind`, `showAd`, `share`, `askForRating`, `vibrate` | `IEventReminders`, `IEventAds`, `IEventSharing`, `IEventRating`, `IEventVibration` | built |
| 8 | `put`, `move`, `play`, `takeAway`; `used` hears of a touch | `IEventStage` | built, with `UnityStage` for a scene |

**A game takes only what it wants.** Each group is a small interface in C#. A game that does not implement it changes nothing, and `has` says no to its functions.

## What a studio has to know

Read these three before the first release. No limit makes the decision for you.

1. **An event can take coins.** A touch on a button with a price pays that price, once. For any other `pay` the game asks the player in a window of its own. `CoinsWithoutAsking` in `EventRules` lets an event take coins without a question: it is 0, and with 1,000 there **one wrong line takes 1,000 coins of each player at each start.**
2. **What a player writes can leave the phone.** A field and `request` are enough, and so are `playerName` and `request`. The text goes to your own server, so it belongs on your privacy page. `track` takes only names, with no sentence in them, because statistics are often those of another company. To forbid it, leave `request` or `showView.field` out: `EventRules.May` and `EventRules.Shows`.
3. **`openScreen` opens every name that your game takes, with 1,000 letters of the script's choice.** A screen for testers, one that opens web addresses and one that spends something do not belong into the list.

And one that belongs to them: **a gift without a name needs the clock of your server.** Whoever turns the clock of the phone has as many days as they like. So `giveItems` is there only with `ServerClock = 1`, and `Begin` then insists on `script.Clock`. `giveReward` works everywhere, because each name counts once. A name made of the day, as in the wheel of fortune, is as good as the clock behind `Date.now()`: give your server's time to `script.Clock` there too.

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
  price?: number     // of a button: the coins that it costs. The game draws them on it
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

**A price belongs to the button that says it.** The game draws the price with its own coin beside the text, so no text of an event can say something else. `pay(100)` goes through without a question only after a touch on a button that costs 100, once, within 30 seconds. `showWindow` has the same `price`, for its first button. In every other case the script stands still in the line with `pay`, and the game asks. When the player says no, `pay` throws, nothing behind that line runs, and the next question needs a touch first.

**A touch belongs to the view that the player saw.** Two quick touches on "Buy" pay once. When the script changes the view between the touch and the answer, the touch is dropped: the button could say something else by then. What is written into a field still comes.

**Whoever closes a window can play.** For five seconds after it (`SecondsAfterClose`) the event opens no window, no screen and no store by itself. A window comes when they are over, `openScreen` says `false`, and `buy` says `"cancelled"`. A touch on the badge or on another part ends the five seconds. After a no in the store, it opens again only for a touch. So the game calls `host.Touched()` when the player touches the badge or the offer.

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

**Why a list and not a tree.** Rust, C and Lua will get the same functions through one binding. Its schema is WIT, and WIT has no type that contains itself. `JsonUtility` of Unity stops at a depth of ten. A list with `in` works in all of them, and a change is the same thing as a beginning.

**A move plays when a part comes**: with the window, or later with a new id. A change of a part that is there does not play it again.

**A style or a move that the game does not know** is drawn as a plain one. A kind that it does not know is an error: ask `has("showView.tabs")`.

```csharp
public interface IEventViews
{
    /// <summary>The whole view of one event, after each change of a frame together. Draw it, and call used. Null: it is gone.</summary>
    void ShowView(string eventName, Part view, Action<string, string> used);
}
```

`view` is a column, and `Parts` of each part has what stands in it, checked. The game may draw all of it anew each time, or compare. `eventName` says whose window it is, for a game with several events at a time: the end of one leaves the window of the other. The functions of version 1 do not say it, so give each event an `IEventGame` of its own there. `DemoGame.cs` draws the parts with `OnGUI` in some 60 lines and leaves the moves out. Its button that closes stands above the parts, where no part can push it off the screen. For a real game this is the table to write once: column and row are a `VisualElement` with its direction, or a `VerticalLayoutGroup` and a `HorizontalLayoutGroup`; a style is a class of USS, or a prefab.

**Limits:** 60 parts, 8 deep, 1,000 letters in a part and 10,000 in all, 200 in a field, 20 changes in a frame. The player can always close the window: the game draws that button, not the script. `EventRules.Holds` and `Shows` have the kinds; take out what your game does not draw, and `has` says no to it.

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
  minutesFromUtc: number  // how far the player's clock is ahead of UTC now: 180 in Istanbul, 0 when the game does not know
}
export function facts(): Facts
/** One of so many groups, from 0. For the same test it stays the same for this player. */
export function group(test: string, groups: number): number
```

For "only for new players", "only on Android", "tonight from 20 to 22", or two texts of which one sells better.

- **`Date` is UTC in a script,** on each device and on a server. For the player's own time add the minutes, and then ask for UTC: `new Date(Date.now() + facts().minutesFromUtc * 60000).getUTCHours()`. A player can set their zone. The clock of your server still says when it is, and the zone moves that by 14 hours at most.
- `group` draws nothing. It mixes a number that the host saved once with the name of the test, so two tests do not have the same players in group 0. A game with accounts gives `IEventFacts.Player`, and then the group is the same on a second phone.
- **An account that comes later keeps its group.** The host saves the first number that it gets, so whoever plays first and logs in then stays in the group of before. A second phone that knows the account from the start can have another group. Keep `Load` and `Save` of the player on your server, and it has the same one.
- **`IEventFacts.Secret` goes with `Player`:** 16 letters or more that only your team knows. Without it, a script that asks for forty groups finds the number of the account in a second. The host does not start with an account and no secret. Your server finds the group of a player with `EventHost.GroupOf`.
- None of this leaves the phone by itself. A script can send it with `request` or `track`, so your privacy page has to say it.

## 5. Go to a place in the game

```ts
/** False: the game has no such place, or the player may not go there now. */
export function openScreen(name: string, data: string | null): boolean
```

`IEventScreens.OpenScreen(name, data)`. The game decides: a script that asks for the shop in the middle of a fight gets `false`. So does one that asks more than ten times a minute, or just after the player closed a window. Take each screen for players into the list, also those that no event needs today, and [no other one](#what-a-studio-has-to-know).

## 6. Counting

```ts
export interface Fact { name: string; text?: string; number?: number }   // text: a name, no sentence
/** Into the game's own statistics, with the name of the event. */
export function track(name: string, facts: Fact[]): void
```

`IEventStatistics.Track(eventName, version, name, facts)`. At most 30 a minute and 300 a day, with 10 facts each; more are dropped without an error, because counting is no reason to end an event.

## 7. Outside of the game

```ts
/** A message on the phone later, once for each id. False: the player does not allow it. "" as text takes it back. */
export function remind(id: string, text: string, seconds: number): boolean
export function showAd(place: string): Promise<"watched" | "closed" | "none">
export function share(text: string, picture: string | null): Promise<boolean>
export function askForRating(): void
export function vibrate(strength: "light" | "strong"): void
```

Each is an interface of its own in `EventOutside.cs`. **The host has the limits, and your game has the service behind them:** Unity has no window for sharing and no ads, and your team has chosen its own. `DemoGame` has a stand-in for each that says on the screen what a real game does.

| | What the host sees to | What your game does |
|---|---|---|
| `remind` | 3 that wait for each event and 6 for all, 60 seconds to 30 days, 120 letters | asks the player for permission, at a good moment of its own: a phone lets a game ask once. Moves a message out of the night. For Unity: the package Mobile Notifications |
| `showAd` | only after a touch, once for each, one at a time, 10 a day | says `watched` only when the ad ran to its end |
| `share` | only after a touch, 10 a day | opens the phone's window, with a plugin |
| `askForRating` | once in 60 days, not in the first 3 minutes, and not just after a window was closed. No touch is asked for: iOS may show nothing behind a button | shows the phone's window. For iOS: `Device.RequestStoreReview` |
| `vibrate` | 2 seconds in 10. A light one counts as a tenth of a second, a strong one as half of one | **puts the player's own setting first,** and does nothing when vibration is off |

- **These limits belong to the player and not to the event.** Five events that are open at a time share them, and a new version does not start them anew. So do the statistics of a day, the screens that events open, and the peace after a window was closed. What an event may *give* counts for each event, because you sign that for each: with `--times 1` for five events, a player can have five gifts a day.
- **It works when all events of a player get the same `IEventGame`.** Make one object of your game, and an `EventHost` for each event.
- **What an ad gives, the game gives,** as with purchases: the script hears `"watched"` and calls `giveReward`, which has its own limits. When a reward is worth something, let the ad service tell your server.
- **A reminder stays when the event ends.** Take it back with `remind(id, "", 0)`, or let its text be true on any day.

## 8. Things in the scene

This is the group that a player sees most.

```ts
/** Puts a prefab of the game, or an asset that came from its server, at a place that the game has named. False: there is no such asset or place. */
export function put(id: string, asset: string, place: string): Promise<boolean>
export function move(id: string, place: string, seconds: number): void
export function play(id: string, animation: string): void
export function takeAway(id: string): void
```

A touch on a thing calls `used(id, "")`, as a button does. Places are names too (`"square"`, `"sky"`), so a new version of the scene does not break an old event. **Name more places than you need today:** they cannot be added later without a new game.

For Unity, put `UnityStage` on an object of your scene, give it the objects that are **Places**, and hand the four calls of `IEventStage` in your game on to it. The prefabs stand in `Resources/events`; a thing with a collider hears a touch, with the old input of Unity. Override `Bring` for Addressables or an AssetBundle from your server.

- **An asset from a server brings no new C#,** so all components on it have to be in the game already.
- **Nothing here checks such a file.** The signature of an event covers its module and not its assets: check them as you check a module, or take them from Addressables that your game's own build made.

**Limits:** 10 things, 20 changes in a frame, a minute for a move. All go when the event ends, also one that was still loading.

## What it costs

**You pay for the files that you copy.** `EventHost.cs` is the only one that an event needs. Leave another one away and nothing else changes: its functions are not there, and `has` says so to each event. KB in the download, more than the host of version 1:

| Stripping, optimization | `EventHost.cs`, group 1 and prices | `EventViews.cs`, group 2 | `EventBlocks.cs`, groups 3 to 6 | `EventOutside.cs`, group 7 | `EventStage.cs`, group 8 | all |
|---|---:|---:|---:|---:|---:|---:|
| Minimal, `-Os` | 8.6 | 6.8 | 5.4 | 5.8 | 2.4 | 29.1 |
| Minimal, `-O3` | 11.1 | 6.4 | 6.1 | 6.4 | 4.5 | 34.5 |
| High, `-Os` | 7.5 | 7.9 | 4.6 | 3.9 | 5.4 | 29.2 |
| High, `-O3` | 8.0 | 10.0 | 4.8 | 2.8 | 4.9 | 30.5 |

- **What you leave away, no later event can have.** Without a reason, take all of them: 30 KB is a small picture.
- **Windows and nothing else** are some 15 to 18 KB.
- **`DemoGame` uses all of them.** In a game that leaves one away, take its interfaces and their functions out of your copy.
- Your own drawing of the parts comes on top. [How this was measured](../../../docs/research/2026-12-26-building-blocks.md).

## Two events that use them

[templates/race.ts](../../../samples/scripts/templates/race.ts): win so many levels in the time of the event and get a reward. It shows a bar and a clock, hears of each level that is won, sends the player to the levels, tries two titles against each other, and counts who finishes. On a game without these functions it does not appear.

[templates/balloon.ts](../../../samples/scripts/templates/balloon.ts): once a day a balloon flies over the scene. Whoever touches it gets a reward, the same again for an ad, and a message on the phone a day later. In a game without ads or messages it does the rest.

![The race in the preview: a chest, a bar at 2 of 5, a clock and a button to play](pictures/event-race-en.png)
