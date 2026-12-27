// The same idea as shop.lua. An editor knows `game` from game.d.ts.
for (const offer of game.offers()) {
	try {
		game.pay(offer.price);
		game.log(`bought ${offer.name} (${offer.rarity}), ${game.gold} gold left`);
	} catch (e) {
		game.log(`no ${offer.name}: ${e.message}`);
	}
}
const hero = game.find("Ada");
if (hero) {
	const button = await game.ask(`${hero.name} has ${hero.hp} points. Heal?`, ["yes", "no"]);
	if (button === 0) game.log(`${hero.name} has ${hero.heal(50)} points now`);
}
