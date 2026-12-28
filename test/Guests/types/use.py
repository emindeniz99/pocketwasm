# What pyright says of kinds.pyi. A line with "wrong" at its end has to be wrong, and no other one.
import dataclasses

point = kinds.point({"x": 1, "y": 2})
kinds.thing({"tiny": 1, "name": "lamp", "large": 1 << 60, "rarity": "rare", "path": [point, {"x": 1, "y": 2}], "isOpen": True})
for one in kinds.things([]):
    print(len(one.name) + one.tiny, one.path[0].x)
kinds.best = "veryRare"
kinds.gold += 1
print(kinds.any({"a": 1}), kinds.rest("a")[0].x, kinds.any(None), kinds.rest("a"), kinds.rest("a", 1, None, "b"), kinds.size([1, "a"]))
print(kinds.s64(5) + 1, kinds.maybe(), kinds.maybe(None), kinds.optional("a"), kinds.optional("a", 1, None, "common"))
print(kinds.strength([kinds.make("Ada")]), len(kinds.bytes(b"abc")))


@dataclasses.dataclass
class Place:
    x: float
    y: float


kinds.point(Place(1, 2))
if hero := kinds.find("Ada"):
    hero.hit(5)


async def buy(text: str) -> int:
    try:
        button = await kinds.ask(text, ["yes", "no"])
        return 0 if button is None else button + 1
    except GameError as e:
        print(e)
        return 0


async def both():
    a, b = create_task(buy("a")), create_task(buy("b"))
    await kinds.later()
    print(await a + await b)
    kinds.later()  # wrong
    await kinds.pay(5)  # wrong


create_task(both())
kinds.u8("1")  # wrong
kinds.rest(1)  # wrong
kinds.rarity("Rare")  # wrong
kinds.thing({"tiny": 1})  # wrong
kinds.find("Ada").hit(5)  # wrong
kinds.use(kinds.make("Ada"))  # wrong
kinds.make("Ada").hp = 5  # wrong
kinds.text(x="a")  # wrong
kinds.hidden()  # wrong
kinds.text()  # wrong
