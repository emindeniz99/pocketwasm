// What goes away, and what stays where it is. good.js is the answer.
import type { Offer } from './offers'
import { type Hero, type Item } from './heroes'
export {}
export interface Bag { gold: number; items?: Item[] }
export type Kind = 'sword' | 'shield'
declare const game: { pay(price: number): void; gift?(count: number): void }
const bag: Bag = { gold: 100 }, kinds = ['sword', 'shield'] as const
let last!: string
function buy<T extends Kind>(this: void, kind: T, price: number = 5, ...more: number[]): string | null {
	if (bag.gold < price) return null
	bag.gold -= price; game.gift?.(more.length as number)
	return `one ${kind satisfies Kind}, ${bag.gold} left`
}
abstract class Shop<T> implements Iterable<T> {
	private readonly all: T[] = []
	declare hidden: string
	static #count: number = 0
	constructor(public_: T) { this.all.push(public_!) }
	abstract open(): void
	*[Symbol.iterator](): Iterator<T> { yield* this.all }
}
const ask = async (text: string): Promise<number> => (await answers.get(text)!) as number
const answers = new Map<string, Promise<number>>([['ü€😀', Promise.resolve(1)]]); throw_(new Error('here: 26:97'))
function throw_(e: unknown): asserts e is never { last = String(e) }
const wide = (
	a: number,
	b: number,
): number => a + b
