repair("Shop.Price", (shop, item, level) => Math.max(0, old(item, level)) + item.worth + shop.gold)
repair("Shop.Pay", (shop, price) => { shop.say("pays " + price); old(price / 2) })
repair("Shop.Best", (shop, all, by) => all.length > 1 ? all[1] : null)
repair("Rules.Difficulty", (level, before) => old(level, before) / 2)
repair("rules.offers", (most, names, rarity, isOpen) =>
  [...old(most, names, rarity, isOpen), { name: `${most} ${rarity} ${isOpen}`, price: 7, rarity: "veryRare" }])
repair("Rules.Sum", (event, a, b, c, f, bytes, r) => event + a.price + b.price + c.price + f + bytes.length + r.length + 1000)
repair("Rules.Start", () => { old(); old() })
