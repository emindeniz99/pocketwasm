// The event of a week: one chest for each player.
import { giveReward } from "game"

export function start(): void { giveReward("chest", [{ kind: "gem", count: 5 }]) }
