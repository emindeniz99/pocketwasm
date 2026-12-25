// What a script finds without an import, beside the language itself. There is no DOM and no Node.
/** Calls a function once, when so many milliseconds of the game's time have passed. */
declare function setTimeout(run: () => void, milliseconds?: number): number;
/** Calls a function again and again. */
declare function setInterval(run: () => void, milliseconds?: number): number;
declare function clearTimeout(id: number | undefined): void;
declare function clearInterval(id: number | undefined): void;
/** Writes a line to the log of the game. */
declare const console: { log(...values: unknown[]): void; warn(...values: unknown[]): void; error(...values: unknown[]): void };
