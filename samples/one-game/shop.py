# The same idea as shop.js and shop.lua.
for offer in game.offers():
    try:
        game.pay(offer.price)
        game.log(f"bought {offer.name} ({offer.rarity}), {game.gold} gold left")
    except GameError as e:
        game.log(f"no {offer.name}: {e}")


# "await" works outside of a function too, but editors do not know that.
async def heal():
    hero = game.find("Ada")
    if hero:
        button = await game.ask(f"{hero.name} has {hero.hp} points. Heal?", ["yes", "no"])
        if button == 0:
            game.log(f"{hero.name} has {hero.heal(50)} points now")


create_task(heal())
