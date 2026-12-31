// An event of chance, for test/UnityEvents: what a server has to be able to do again.
import { giveDrawn, showBadge } from "game"
export function start(): void {
  const shares = 1, place = giveDrawn("wheel", [{ shares, items: [{ kind: "gem", count: 1 }] }, { shares, items: [{ kind: "gem", count: 2 }] }, { shares, items: [{ kind: "gem", count: 3 }] }])
  showBadge(Math.random() + " " + Math.random() + ", place " + place, null)
}
