// What an editor says of kinds.d.ts. A line below @ts-expect-error has to be wrong, and no other one.
const point: Point = kinds.point({ x: 1, y: 2 });
const thing: Thing = { tiny: 1, name: "lamp", large: 2n ** 60n, rarity: "rare", path: [point], isOpen: true };
kinds.thing({ ...thing, at: null, note: "a" });
kinds.things([thing]).map((one) => one.name.length);
kinds.best = "veryRare";
kinds.gold += 1;
const large: number | bigint = kinds.s64(5);
kinds.maybe();
kinds.maybe(null);
kinds.strength([kinds.make("Ada")]);
kinds.optional("a");
kinds.any({ a: [1] }).a.length; kinds.rest("a"); kinds.rest("a", 1, null, "b"); kinds.size([1, "a"]);
// @ts-expect-error
kinds.rest(1);
kinds.optional("a", 1, null, "common");
kinds.bytes(new Uint8Array(3)).byteLength;
kinds.find("Ada")?.hit(5);
const button: number | null = await kinds.ask("Buy?", ["yes", "no"]);
await kinds.later();
// @ts-expect-error a text for a number
kinds.u8("1");
// @ts-expect-error no such name
kinds.rarity("Rare");
// @ts-expect-error the record has no name
kinds.thing({ tiny: 1 });
// @ts-expect-error can be null
kinds.find("Ada").hit(5);
// @ts-expect-error only to read
kinds.count = 5;
// @ts-expect-error only to read
kinds.make("Ada").hp = 5;
// @ts-expect-error a point is no item. A hero would pass, because TypeScript looks at the members alone; the call fails then.
kinds.use(point);
// @ts-expect-error a promise is no number
kinds.ask("Buy?", []) + 1;
// @ts-expect-error hidden in C#
kinds.hidden();
// @ts-expect-error can be a bigint, and a number does not go with one
const small: number = kinds.s64(5);
