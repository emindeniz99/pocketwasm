// Every type of the class Kinds, both ways, and what goes wrong. script.lua does the same. The last value is a list of the checks that failed.
const wrong = [];
let count = 0;
const same = (is, should, what) => {
	count++;
	const a = JSON.stringify(is, plain), b = JSON.stringify(should, plain);
	if (a !== b) wrong.push(`${what}: ${a}, should be ${b}`);
};
const plain = (_, v) => typeof v === "bigint" ? `${v}n` : v instanceof Uint8Array ? [...v] : Object.is(v, -0) ? "-0" : typeof v === "number" && !Number.isFinite(v) ? String(v) : v;
const fails = (f, message, what = message) => {
	count++;
	try { f(); wrong.push(`${what}: no error`); }
	catch (e) { if (!`${e}`.includes(message)) wrong.push(`${what}: ${e}`); }
};
const k = kinds, ada0 = () => k.find("Ada");

for (const x of [true, false]) same(k.bool(x), x, "bool");
for (const [name, least, most] of [["u8", 0, 255], ["s8", -128, 127], ["u16", 0, 65535], ["s16", -32768, 32767], ["u32", 0, 2 ** 32 - 1], ["s32", -(2 ** 31), 2 ** 31 - 1]]) {
	for (const x of [least, most, 0, 1]) same(k[name](x), x, name);
	fails(() => k[name](least - 1), `${name}: argument 1 should be a whole number from ${least} to ${most}`);
	fails(() => k[name](most + 1), "should be a whole number");
	fails(() => k[name](0.5), "and is a number");
}
for (const x of [0, 2 ** 53, -(2 ** 53), 2n ** 63n - 1n, -(2n ** 63n), 7n]) same(k.s64(x), typeof x === "bigint" && x === 7n ? 7 : x, "s64");
for (const x of [0, 2 ** 53, 2n ** 63n - 1n]) same(k.u64(x), x, "u64");
fails(() => k.s64(2n ** 63n), "64 bits"); fails(() => k.s64(2 ** 63), "whole number"); fails(() => k.u64(-1), "whole number"); fails(() => k.s64(NaN), "whole number");
for (const x of [0, -0, 0.1, 1e308, 5e-324, NaN, Infinity, -Infinity, 3]) same(k.f64(x), x, "f64");
same(k.f32(0.1), Math.fround(0.1), "f32");
for (const x of ["", "a", "größter Schild 🛡", "a\0b", "x".repeat(100000)]) same(k.text(x), x, "text");
for (const x of ["common", "rare", "veryRare"]) same(k.rarity(x), x, "rarity");
for (const x of ["left", "right", "middle"]) same(k.side(x), x, "side");
fails(() => k.rarity("Rare"), "one of: common, rare, veryRare"); fails(() => k.rarity(1), "one of"); fails(() => k.side("links"), "one of"); fails(() => k.side(""), "one of");
same(k.bytes(new Uint8Array([0, 255, 7])), [0, 255, 7], "bytes"); same(k.bytes(new Uint8Array(0)), [], "no bytes");
same(k.bytes(new Uint8Array([1, 2, 3, 4]).subarray(1, 3)), [2, 3], "a part of bytes");

same(k.maybe(null), null, "maybe"); same(k.maybe(), null, "maybe left out"); same(k.maybe(undefined), null, "maybe undefined"); same(k.maybe(0), 0, "maybe 0");
same(k.maybeText(null), null, "maybeText"); same(k.maybeText(""), "", "maybeText empty");
same(k.point({ x: 1.5, y: -2 }), { x: 1.5, y: -2 }, "point"); same(k.price({ gold: 9.5 }), { gold: 9.5 }, "price");
const thing = { tiny: 255, name: "lamp", large: -(2n ** 63n), rarity: "veryRare", at: { x: 1.5, y: 2 }, note: null, path: [{ x: 0, y: 1 }, { x: 2, y: 3 }], isOpen: true };
same(k.thing(thing), thing, "thing");
same(k.thing({ ...thing, note: "", at: undefined, path: [], more: { deep: [1, { a: 2 }] } }), { ...thing, note: "", at: null, path: [] }, "thing with less and more");
same(k.thing({ get tiny() { k.say("in a getter"); return 1; }, ...{ name: "a", large: 1, rarity: "rare", path: [], isOpen: false } }).tiny, 1, "a getter that calls the game");
fails(() => k.thing({ ...thing, name: undefined }), "thing: argument 1, name, should be a text and is null");
fails(() => k.thing({ tiny: 1 }), "argument 1 has no name"); fails(() => k.thing({ ...thing, at: { x: 1 } }), "has no y"); fails(() => k.thing([1]), "should be an object and is a list");
same(k.maybeThing(null), null, "maybeThing"); same(k.maybeThing(thing), thing, "maybeThing"); same(k.things([thing, { ...thing, at: null }, thing]).length, 3, "things"); same(k.things([]), [], "no things");
same(k.texts(["a", "", "ü"]), ["a", "", "ü"], "texts"); same(k.lists([[], [1, 2], [3]]), [[], [1, 2], [3]], "lists"); same(k.holes([null, "x", undefined]), [null, "x", null], "holes");
same(k.rarities(["rare", "common"]), ["rare", "common"], "rarities"); same(k.sides(["right", "left"]), ["right", "left"], "sides");
fails(() => k.texts(["a", 1]), "texts: argument 1 should be a text and is a whole number"); fails(() => k.texts("a"), "should be a list and is a text"); fails(() => k.lists([[1], 2]), "should be a list");
same(k.many("a", 2 ** 40, thing, true, "e", 0.5), "a1099511627776lamp2Truee0.5", "many");
same(k.sixteen(..."abcdefgh"), "abcdefgh", "sixteen"); same(k.seventeen(..."abcdefgh", true), "abcdefghTrue", "seventeen"); same(k.sided("right"), "Right 7", "sided");
for (const n of [0, 200, 300, 5000, 300000, 100]) same(k.letters(n), "x".repeat(n), "letters");
fails(() => k.many("a", 1, thing, true), "argument 6 is missing, it should be a number");
same(k.optional("a"), "a5noneRare1.5", "optional"); same(k.optional("a", 1, "c", "common", 2), "a1cCommon2", "all of them"); same(k.optional("a", 1, undefined, undefined), "a1noneRare1.5", "undefined at the end is left out"); same(k.optional("a", undefined, null, "common"), "a5-Common1.5", "some of them");

fails(() => k.text(), "text: argument 1 is missing"); fails(() => k.text(null), "should be a text and is null"); fails(() => k.bool(1), "true or false"); fails(() => k.f64("1"), "should be a number and is a text");
fails(() => k.text(() => 1), "a function cannot"); fails(() => k.text(Symbol()), "a symbol cannot"); fails(() => k.texts(Promise.resolve([])), "write await");
let deep = []; for (let i = 0; i < 200; i++) deep = [deep]; fails(() => k.texts(deep), "100 deep"); const round = []; round.push(round); fails(() => k.lists(round), "100 deep");
fails(() => k.texts(new Proxy({}, { ownKeys() { throw new Error("from a trap"); } })), "from a trap");
fails(() => k.pay(1000), "not enough gold: 100"); fails(() => k.check(false), "not good"); fails(() => k.broken(), "broken"); same(k.nothing(), null, "nothing");
try { k.pay(1000); } catch (e) { same([e instanceof Error, e instanceof TypeError, e.message], [true, false, "not enough gold: 100"], "the error"); }
try { k.text(1); } catch (e) { same([e instanceof TypeError, e.stack.includes("script.js")], [true, true], "the TypeError"); }
fails(() => k.none(), "not a function");

for (const x of [null, true, 5, 0.5, 2n ** 60n, "ü", new Uint8Array([1, 0]), [1, [2], "a"], { a: 1, b: { c: [null] } }, [], {}]) same(k.any(x), x, "any");
same(k.any(ada0()) === ada0(), true, "any object of the game"); same(k.any(), null, "any left out"); fails(() => k.any(() => 1), "a function cannot"); fails(() => k.any(deep), "100 deep");
same(k.rest("n"), ["n0"], "rest of none"); same(k.rest("n", 1, null, [2], { a: "b" }, false), ["n5", 1, null, [2], { a: "b" }, false], "rest"); same(k.rest("n", undefined), ["n0"], "rest of undefined"); fails(() => k.rest(), "rest: argument 1 is missing"); fails(() => k.rest("n", 1, () => 1), "a function cannot");
same([k.size([1, null, "a"]), k.size([]), k.size([1], 0)], [3, 0, 101], "size"); fails(() => k.size(1), "should be a list");
k.gold = 50; same(k.gold, 50, "gold"); same(k.pay(20), 30, "pay"); k.best = "rare"; same(k.best, "rare", "best"); fails(() => { k.gold = "x"; }, "gold: argument 1 should be a number");
fails(() => { "use strict"; k.count = 5; }, "setter"); same(k.count, 0, "count");

const ada = k.find("Ada"), boss = k.find("Boss");
same(k.find("nobody"), null, "nobody"); same([ada.name, ada.hp, boss.armour], ["Ada", 100, 3], "heroes"); same(k.find("Ada") === ada, true, "the same object"); same(k.all()[0] === ada, true, "the same in a list");
same([ada.hit(30), ada.hp, boss.hit(30)], [70, 70, 90], "hit"); ada.name = "Ada L."; same(ada.name, "Ada L.", "a new name"); same(ada.friend(boss) === boss, true, "friend"); same(k.strength([ada, boss]), 160, "strength"); same(k.strength([], ada), 70, "strength of one");
same(k.use(k.sword), "used sword", "use"); fails(() => k.use(ada), "argument 1 should be a Item"); fails(() => k.use({ name: "sword" }), "should be a Item"); fails(() => k.strength([ada, k.sword]), "should be a Hero"); fails(() => k.use(null), "should be a Item");
const { pay, text } = kinds; same(text("a"), "a", "a function taken out"); const hit = ada.hit; fails(() => hit(1), "needs its object"); fails(() => hit.call(k.sword, 1), "is of Hero"); fails(() => hit.call({}, 1), "needs its object"); fails(() => text.call(ada, "a"), "is of Kinds");
fails(() => Object.getPrototypeOf(ada).hit.call(boss, 1), "is of Hero");
same(typeof Object.getPrototypeOf(ada).constructor, "function", "no way to more"); same(Object.isFrozen(Object.getPrototypeOf(ada)), true, "nobody changes the class");
// A script that changes what objects do when a field is set.
Object.defineProperty(Object.prototype, "gold", { set() { throw new Error("a setter of a script"); }, configurable: true }); same(k.price({ gold: 1 }).gold, 1, "a setter of a script"); delete Object.prototype.gold;
k.say("from script"); console.log("printed", 1, true);
globalThis.add = (a, b) => a + b; globalThis.give = x => x; globalThis.later = async x => { const n = await k.ask("Buy?", [x]); k.say(`answer ${n}`); if (n === 13) throw new Error("bad luck"); return n; };
const shop = { open: name => `${name} is open` };
wrong.length ? wrong : `${count} good`;
