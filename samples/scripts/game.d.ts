// What the game offers to scripts. The C# program that belongs to it is Program.cs.
declare module "game" {
  /** A thing that a player can buy. */
  export interface Offer { id: string; title: string; price: number; items: Item[] }
  export interface Item { kind: "gem" | "gold" | "skin"; count: number }

  export function playerName(): string
  export function level(): number
  export function coins(): number
  /** What was sold before. */
  export function bought(): string[]
  /** Takes coins from the player, without a question after a touch on a button that has this price. Else the game asks first, and the script stands still in this line. An error when there are too few, or when the player says no: nothing behind it runs. When it is the price of the offer that is there, the offer is sold: bought() has it from then on. */
  export function pay(price: number): void
  /** Gives things at each call, so only a game with the clock of its own server has it. giveReward gives once for a name, and each game has that. */
  export function giveItems(items: Item[]): void
  /** Shows an offer in the shop until hideOffer. */
  export function showOffer(offer: Offer, secondsLeft: number): void
  /** Hides the offer with this id. */
  export function hideOffer(id: string): void
  /** Asks the player. The answer comes when a button is touched: its place in the list, or null when the player closes the dialog. */
  export function ask(text: string, buttons: string[]): Promise<number | null>
  /** The same in one line of a plain function: the script stands still there until the answer comes. One question at a time. */
  export function askNow(text: string, buttons: string[]): number | null
  /** The same for a script without promises: the game calls answer later. */
  export function askThen(text: string, buttons: string[], answer: (button: number | null) => void): void
  /** A line on the button of the event, with a clock when there are seconds. */
  export function showBadge(text: string, secondsLeft: number | null): void
  export function hideBadge(): void
  /** What this event kept for this player with save, also after the game was closed. */
  export function saved(): string | null
  export function save(text: string): void

  // ---- more windows
  /** picture: one that loadPicture has brought, or null. price: the coins that the first button costs. The game draws them on it, and pay(price) asks no more. */
  export interface WindowContent { title: string; text: string; picture: string | null; buttons: string[]; price?: number }
  /** A window of its own. When the player has just closed one, it comes some seconds later. The answer is the place of the button, or null when the player closes it. */
  export function showWindow(content: WindowContent): Promise<number | null>

  // ---- rewards
  /** Gives things once for each id, for this player and this event, also after the game was closed. False: they were given before. */
  export function giveReward(id: string, items: Item[]): boolean
  /** shares: 3 of 10 shares in all is a chance of 30 %. */
  export interface Choice { items: Item[]; shares: number }
  /** The game draws one of the choices by their shares, and gives it: a script cannot draw again. Once for each id, as giveReward. The place of what was drawn, or null: it was drawn before. */
  export function giveDrawn(id: string, choices: Choice[]): number | null
  /** Things in the language of the player, such as "50 gold, 1 skin". */
  export function nameOf(items: Item[]): string

  // ---- the game's server
  /** A setting that the team can change on its server, or null. */
  export function remote(name: string): string | null
  export interface Reply { status: number; text: string }
  /** Asks the game's server. A path such as "/events/list"; body: what to send, or null to only read. The status is 0 without a network. */
  export function request(path: string, body: string | null): Promise<Reply>

  // ---- pictures, sounds, effects: names that the game or its server knows
  /** False: there is none, or no network. Then show the window without it. */
  export function loadPicture(name: string): Promise<boolean>
  export function playSound(name: string): void
  export function playEffect(name: string): void

  // ---- purchases with real money. The store asks the player, and the game gives what was bought, never the script.
  export interface Product { id: string; title: string; price: string }
  export function products(ids: string[]): Promise<Product[]>
  /** After "cancelled" the store opens again when the player touches something of the event, and not before: the answer is "cancelled" at once. */
  export function buy(id: string): Promise<"bought" | "cancelled" | "failed">

  // ---- which game this is
  /** Whether this game has something: a function, as in has("showView"), a kind of part, "showView.tabs", or something that happens, "happened.levelWon". An event that asks also starts in a game without it. */
  export function has(what: string): boolean
  /** The version of this list that the game has: the highest @since. */
  export function hostVersion(): number

  // ---- a window made of parts. The game draws it, with its own fonts and colours.
  export interface Part {
    /** column, row, scroll and tabs have others in them. gone takes a part away. */
    kind: "column" | "row" | "scroll" | "tabs" | "text" | "picture" | "button" | "bar" | "field" | "clock" | "gone"
    /** To change it later, to hear of it, or to put parts into it. */
    id?: string
    /** The id of the part that it stands in. Without it: the window itself, from top to bottom. */
    in?: string
    /** Of a text and a button; what stands in a field; of a part in tabs, the name of its tab. */
    text?: string
    /** One that loadPicture has brought. */
    picture?: string
    /** A name of the game: title, small, main, quiet. */
    style?: string
    /** Of a bar 0 to 1, of a clock the seconds left, of tabs which one is open, from 0. */
    value?: number
    /** Of a button: the coins that it costs. The game draws them on it, and pay(price) asks no more when the player touched it. */
    price?: number
    /** In a row: 2 is twice as wide as 1. */
    share?: number
    /** How it comes: fade, grow, slide. */
    move?: string
  }
  /** Shows the window of this event, in place of the one before. When the player has just closed one, it comes some seconds later, or at the next touch. The script exports used(id: string, text: string): a button was touched, a field changed, a tab opened, or "close". A touch on a button that a change took away or altered meanwhile does not come.
   * @since 2 */
  export function showView(parts: Part[]): void
  /** A part with a known id takes the place of the old one, and what stood in it stays. Others come to the end.
   * @since 2 */
  export function changeView(parts: Part[]): void
  /** @since 2 */
  export function hideView(): void

  // ---- what happens in the game. The script exports happened(what: Happening).
  export interface Happening { name: "levelWon" | "levelLost" | "coinsSpent"; value: number; text: string }

  // ---- who plays, and where
  /** language: tr; country: TR, or empty when the game does not know; platform: ios, android, web, other; app: the version of the game; days: since the first start; minutesFromUtc: how far the player's clock is ahead of UTC now, 180 in Istanbul, and 0 when the game does not know. Date is UTC here. */
  export interface Facts { language: string; country: string; platform: string; app: string; days: number; minutesFromUtc: number }
  /** @since 2 */
  export function facts(): Facts
  /** One of so many groups, from 0. For the same test it stays the same for this player.
   * @since 2 */
  export function group(test: string, groups: number): number
  /** Goes to a place in the game. False: there is none, or not now, such as just after the player closed a window.
   * @since 2 */
  export function openScreen(name: string, data: string | null): boolean
  /** text: a name as those of functions, small letters, digits, - and _. No sentence, and nothing that a player wrote. */
  export interface Fact { name: string; text?: string; number?: number }
  /** Into the statistics of the game, with the name of the event.
   * @since 2 */
  export function track(name: string, facts: Fact[]): void

  // ---- outside of the game
  /** A message on the phone later, in the place of the one with the same id. seconds: from 60 on, and 30 days at most. "" as text takes it back. False: the player allows no messages. Three at a time. Also false when too many of other events wait.
   * @since 3 */
  export function remind(id: string, text: string, seconds: number): boolean
  /** An ad to its end. It opens only after a touch on something of the event, once for each touch. "none": there is no ad now, or nobody touched anything. What the player gets for it, give with giveReward.
   * @since 3 */
  export function showAd(place: string): Promise<"watched" | "closed" | "none">
  /** Opens the phone's own window for sharing, after a touch. picture: one that loadPicture has brought, or null. False: not shared.
   * @since 3 */
  export function share(text: string, picture: string | null): Promise<boolean>
  /** Says that this is a good moment, such as after a win. The game asks a player once in 60 days, and not in the first minutes. Not for a button: the phone may show nothing.
   * @since 3 */
  export function askForRating(): void
  /** light: a tenth of a second, strong: half of one. All events together have two seconds in ten; more is dropped. Players can switch it off.
   * @since 3 */
  export function vibrate(strength: "light" | "strong"): void

  // ---- things in the scene. Assets, places and animations are names of the game. The script hears of a touch on one through used(id, "").
  /** Puts a thing to a place. False: the game has no such asset or place. Ten at a time, and all go at the end of the event.
   * @since 3 */
  export function put(id: string, asset: string, place: string): Promise<boolean>
  /** Moves it to another place in so many seconds, 60 at most.
   * @since 3 */
  export function move(id: string, place: string, seconds: number): void
  /** @since 3 */
  export function play(id: string, animation: string): void
  /** @since 3 */
  export function takeAway(id: string): void
}
