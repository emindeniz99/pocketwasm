// Runs the same on both engines: it only knows what Game.cs offers.
class Item {
	constructor(name, price) { this.name = name; this.price = price; }
	toString() { return `${this.name} for ${this.price}`; }
}
const items = ["sword", "größter Schild", "potion", "crown"].map((name, i) => new Item(name, 10 * (i + 1) + game.random(5)));
let bought = [];
for (const item of items) {
	try { game.pay(item.price); bought.push(item); game.log("bought " + item); }
	catch (e) { game.log(`no ${item.name}: ${e.message}`); }
}
JSON.stringify({ bought: bought.length, gold: game.gold, left: items.filter(i => !bought.includes(i)).map(i => i.name) });
