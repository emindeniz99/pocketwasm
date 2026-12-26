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
  /** Takes coins from the player. An error when there are too few. When it is the price of the offer that is there, the offer is sold: bought() has it from then on. */
  export function pay(price: number): void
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
  /** picture: one that loadPicture has brought, or null. */
  export interface WindowContent { title: string; text: string; picture: string | null; buttons: string[] }
  /** A window of its own. The answer is the place of the button, or null when the player closes it. */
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
  export function buy(id: string): Promise<"bought" | "cancelled" | "failed">
}
