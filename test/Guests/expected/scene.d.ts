// Made from Scene in C#. Change it there.
interface Foe {
	hp: number;
	hit(by: number): number;
	/** @throws an Error with the reason when it does not work */
	bite(): number;
}

interface Blow {
	who: Foe;
	points: number;
}

declare const scene: {
	readonly nearest: Foe;
	find(): Foe;
	seek(): Foe | null;
	all(): Foe[];
	last(): Blow;
	wait(): Promise<Foe>;
	take(foe: Foe): void;
};
