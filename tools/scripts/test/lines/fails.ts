import { pay, coins } from "game"
import { deep } from "./other"
const list: { a: string }[] = []
function help(n: number): number {
  const x = n + 1
  return x * 2
}
// Each way fails in a line of its own: test/lines.mjs has the list.
class Own extends Error {
  constructor() {
    super("own")
  }
}
const same = (n: number): number =>
  n
export function start(how: number): number {
  if (how === 1) return list[3]!.a.length
  if (how === 2)
    throw new Own()
  if (how === 3) pay(help(coins()))
  if (how === 4) for (;;) how = -how
  if (how === 5) return deep(how)
  if (how === 6) setTimeout(() => { deep(1) }, 10)
  if (how === 7) Promise.resolve(help(2)).then(x => deep(x))
  const later = async (): Promise<void> => { await Promise.resolve(); deep(2) }
  if (how === 8) later()
  if (how === 9)
    return [1, 2].map(x =>
      list[x]!.a.length)[0]!
  if (how === 10) pay(same(coins()))
  return 0
}
