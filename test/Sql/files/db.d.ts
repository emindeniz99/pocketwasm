// Made from Sql in C#. Change it there.
/** Values of all kinds that SQLite has, for compiled plugins, which want types: a letter for each in Kinds, and the value in the list for that letter. n: null, w: Wholes, f: Numbers, t: Texts, b: Bytes. */
interface SqlValues {
	kinds: string;
	wholes: (number | bigint)[];
	numbers: number[];
	texts: string[];
	bytes: Uint8Array[];
}

interface SqlRows {
	/** Empty when there is no row. */
	columns: string[];
	/** Row after row. */
	values: SqlValues;
}

/** The game's database for plugins and scripts, as "db". They read all of it, and write nothing until you raise MostChanges. Copy this file and change it; it needs no tick but the one for classes with [Guest]. docs/sql.md */
declare const db: {
	/** Such as 3019003 for 3.19.3. A script asks it before it uses what came later, such as window functions, 3025000. */
	readonly version: number;
	/** One statement that begins with SELECT, WITH or VALUES, and a value for each of its question marks. A script gets a list of objects, one for each row, with the names of the columns. */
	rows(sql: string, ...values: any[]): any[];
	/**
	 * For compiled plugins: one statement that begins with SELECT, WITH or VALUES, and a value for each of its question marks.
	 * @throws an Error with the reason when it does not work
	 */
	table(sql: string, values: SqlValues): SqlRows;
	/** One INSERT, UPDATE, DELETE or REPLACE, whole or not at all, and a value for each of its question marks. Tables, indexes and transactions belong to the game. Gives how many rows it changed. */
	execute(sql: string, ...values: any[]): number;
	/**
	 * For compiled plugins: one INSERT, UPDATE, DELETE or REPLACE, whole or not at all. Gives how many rows it changed.
	 * @throws an Error with the reason when it does not work
	 */
	change(sql: string, values: SqlValues): number;
};
