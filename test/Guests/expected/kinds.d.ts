// Made from Kinds in C#. Change it there.
/** How rare a thing is. */
type Rarity = "common" | "rare" | "veryRare";

type Side = "left" | "right" | "middle";

interface Point {
	x: number;
	y: number;
}

interface Price {
	gold: number;
}

/** A thing with everything in it. */
interface Thing {
	tiny: number;
	/** What players read. */
	name: string;
	large: number | bigint;
	rarity: Rarity;
	at?: Point | null;
	note?: string | null;
	path: Point[];
	isOpen: boolean;
}

/** Somebody of the game. */
interface Hero {
	name: string;
	readonly hp: number;
	/** Takes some points. */
	hit(damage: number): number;
	friend(other: Hero): Hero;
}

interface Item {
	name: string;
}

/** Gives back what it gets. */
declare const kinds: {
	back2(n: number, x: string[]): string;
	gold: number;
	readonly count: number;
	best: Rarity;
	bool(x: boolean): boolean;
	u8(x: number): number;
	s8(x: number): number;
	u16(x: number): number;
	s16(x: number): number;
	u32(x: number): number;
	s32(x: number): number;
	u64(x: number | bigint): number | bigint;
	s64(x: number | bigint): number | bigint;
	f32(x: number): number;
	f64(x: number): number;
	text(x: string): string;
	bytes(x: Uint8Array): Uint8Array;
	rarity(x: Rarity): Rarity;
	side(x: Side): Side;
	maybe(x?: number | null): number | null;
	maybeText(x?: string | null): string | null;
	point(x: Point): Point;
	price(x: Price): Price;
	thing(x: Thing): Thing;
	maybeThing(x?: Thing | null): Thing | null;
	things(x: Thing[]): Thing[];
	texts(x: string[]): string[];
	lists(x: number[][]): number[][];
	holes(x: (string | null)[]): (string | null)[];
	rarities(x: Rarity[]): Rarity[];
	sides(x: Side[]): Side[];
	say(text: string): void;
	many(a: string, b: number | bigint, c: Thing, d: boolean, e: string | null, f: number): string;
	sixteen(a: string, b: string, c: string, d: string, e: string, f: string, g: string, h: string): string;
	seventeen(a: string, b: string, c: string, d: string, e: string, f: string, g: string, h: string, i: boolean): string;
	sided(x: Side): string;
	letters(count: number): string;
	/** @throws an Error with the reason when it does not work */
	pay(price: number): number;
	/** @throws an Error with the reason when it does not work */
	check(good: boolean): void;
	broken(): number;
	nothing(): string;
	find(name: string): Hero | null;
	make(name: string): Hero;
	all(): Hero[];
	readonly sword: Item;
	use(item: Item): string;
	strength(team: Hero[], last?: Hero | null): number;
	ask(text: string, buttons: string[]): Promise<number | null>;
	load(name: string): Promise<string>;
	/** @throws an Error with the reason when it does not work */
	get(name: string): Promise<string>;
	soon(x: number): Promise<number>;
	later(): Promise<void>;
	optional(a: string, b?: number, c?: string | null, d?: Rarity, e?: number): string;
	/** Whatever a script has. Compiled guests do not see it. */
	any(x?: any): any;
	rest(first: string, ...more: any[]): any[];
	/** A list, for once not of all arguments. */
	size(list: any[], other?: any): number;
};
