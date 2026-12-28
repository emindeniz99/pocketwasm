repair("Shop.Price", lambda shop, item, level: max(0, old(item, level)) + item.worth + shop.gold)


def pay(shop, price):
    shop.say("pays " + str(price))
    old(price // 2)


repair("Shop.Pay", pay)
repair("Shop.Best", lambda shop, all, by: all[1] if len(all) > 1 else None)
repair("Rules.Difficulty", lambda level, before: old(level, before) / 2)
repair("rules.offers", lambda most, names, rarity, isOpen: [*old(most, names, rarity, isOpen), {"name": f"{'null' if most is None else most} {rarity} {str(isOpen).lower()}", "price": 7, "rarity": "veryRare"}])
repair("Rules.Sum", lambda event, a, b, c, f, bytes, r: event + a.price + b.price + c.price + int(f) + len(bytes) + len(r) + 1000)


def start():
    old()
    old()


repair("Rules.Start", start)
