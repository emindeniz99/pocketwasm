// Made from Game in C#. Change it there.
/**
 * How rare a thing is.
 * "legendary": since app 2.1. An older one takes it for an error.
 */
type Rarity = "common" | "rare" | "legendary";

interface Hero {
	hp: number;
	hit(by: number): number;
	/**
	 * Up, for a while.
	 * Not every app has it. Ask first: if (hero.fly)
	 * @since 2.1
	 */
	fly?(height: number): boolean;
}

interface Offer {
	name: string;
	/**
	 * Not every app has it.
	 * @since 2.1
	 */
	left?: string;
}

/** What scripts can do. */
declare const game: {
	readonly gold: number;
	best: Rarity;
	pay(price: number): void;
	/**
	 * Not every app has it. Ask first: if (game.hero)
	 * @since 2.0
	 */
	hero?(): Hero;
	/**
	 * Not every app has it. Ask first: if (game.offers)
	 * @since 2.0
	 */
	offers?(): Offer[];
	/**
	 * Not every app has it. Ask first: if (game.bonus)
	 * @since 2.1
	 */
	readonly bonus?: string;
	/**
	 * Gives gold.
	 * Not every app has it. Ask first: if (game.gift)
	 * @since 2.1
	 */
	gift?(count: number, why?: string): void;
	/**
	 * Not every app has it. Ask first: if (game.ask)
	 * @since 3.0
	 */
	ask?(text: string): Promise<number | null>;
	/**
	 * Only for a while.
	 * Not every app has it. Ask first: if (game.old)
	 * @since 2.0
	 * @deprecated The last app that has it is 2.1.
	 */
	old?(count: number): void;
};
