import { askNow, giveReward, save, saved, showBadge } from "game"
export function start(): void {
  if (saved() !== null) return
  showBadge("hi", 5)
  if (askNow("A gift", ["Take", "No"]) === 0) giveReward("g", [{ kind: "gem", count: 5 }])
  save("done")
}
export function touched(): void { askNow("again", ["ok"]) }
