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
  /** Takes coins from the player. An error when there are too few. */
  export function pay(price: number): void
  export function giveItems(items: Item[]): void
  /** Shows an offer in the shop until hideOffer. */
  export function showOffer(offer: Offer, secondsLeft: number): void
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
}
