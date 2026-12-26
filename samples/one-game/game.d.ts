// Made from Game in C#. Change it there.
type Rarity = "common" | "rare" | "epic";

/** Something that the shop sells. A struct is copied. */
interface Offer {
	name: string;
	price: number;
	rarity: Rarity;
}

/** A hero of the player. The object stays in C#, and guests hold a number for it. */
interface Hero {
	readonly name: string;
	readonly hp: number;
	/** Drinks a potion. */
	heal(points: number): number;
}

/** The game, as guests see it. */
declare const game: {
	/** What the player owns. */
	readonly gold: number;
	/** A line in the log of the game. */
	log(text: string): void;
	/**
	 * Takes gold for something.
	 * @throws an Error with the reason when it does not work
	 */
	pay(price: number): void;
	/** What the shop has today. */
	offers(): Offer[];
	/** The hero with this name, or nothing. */
	find(name: string): Hero | null;
	/** Asks the player. Gives the number of the button from 0 on, or nothing when the window was closed. */
	ask(text: string, buttons: string[]): Promise<number | null>;
};
