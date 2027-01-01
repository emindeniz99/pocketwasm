# Each line that ends so is right in some apps only. "lacks": which ones it breaks. "types": the same, and the simple search does not see it.
if hasattr(game, "hero"): game.hero().fly(3)  # lacks 2.0
game.gift(5)  # lacks 1.9 2.0
if game.old: print(1)  # lacks 1.9 3.0
shop.buy("x")  # lacks 1.9 2.0
print(f"{game.bonus} is the bonus")  # lacks 1.9 2.0
if hasattr(game, "offers"): print(game.offers()[0].left.upper())  # types 2.0
if hasattr(game, "hero"): game.hero().hit(1)
