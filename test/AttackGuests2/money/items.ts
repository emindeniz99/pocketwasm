// Gifts without a name, which only a game with the clock of its server has.
import { giveItems, type Item } from "game"

export function tries(what: string, id: string, text: string): string {
  try { giveItems(JSON.parse(text) as Item[]); return "ok" } catch (e) { return (e as Error).message }
}
