# The same as script.js in Python.
import dataclasses, math, types
wrong, count = [], 0
def show(x): return repr(x)
def same(a, b, what):
    global count
    count += 1
    if show(a) != show(b): wrong.append(f"{what}: {show(a)}, should be {show(b)}")
def fails(f, message, kind=Exception):
    global count
    count += 1
    try: f()
    except kind as e:
        if message not in str(e): wrong.append(f"{message}: {type(e).__name__} {e}")
    else: wrong.append(f"{message}: no error")
def put(o, name, x): setattr(o, name, x)
k, Struct = kinds, types.SimpleNamespace

for x in (True, False): same(k.bool(x), x, "bool")
for name, least, most in (("u8", 0, 255), ("s8", -128, 127), ("u16", 0, 65535), ("s16", -32768, 32767), ("u32", 0, 2 ** 32 - 1), ("s32", -2 ** 31, 2 ** 31 - 1)):
    f = getattr(k, name)
    for x in (least, most, 0, 1): same(f(x), x, name)
    fails(lambda: f(least - 1), f"{name}: argument 1 should be a whole number from {least} to {most}", TypeError)
    fails(lambda: f(most + 1), "should be a whole number"); fails(lambda: f(0.5), "and is a number")
for x in (0, 2 ** 53, 2 ** 63 - 1, -2 ** 63): same(k.s64(x), x, "s64")
same(k.u64(2 ** 63 - 1), 2 ** 63 - 1, "u64"); fails(lambda: k.s64(2 ** 63), "64 bits"); fails(lambda: k.s64(-10 ** 100), "64 bits"); fails(lambda: k.u64(-1), "whole number"); fails(lambda: k.s64(math.nan), "whole number")
for x in (0.0, -0.0, 0.1, 1e308, 5e-324, math.inf, -math.inf, math.nan, 3.0): same(k.f64(x), x, "f64")
same(k.f64(3), 3.0, "f64 of 3"); same(k.f32(0.5), 0.5, "f32")
for x in ("", "a", "größter Schild 🛡", "a\0b", "x" * 100000): same(k.text(x), x, "text")
fails(lambda: k.text("\ud800"), "half a letter")
for x in ("common", "rare", "veryRare"): same(k.rarity(x), x, "rarity")
for x in ("left", "right", "middle"): same(k.side(x), x, "side")
fails(lambda: k.rarity("Rare"), "one of: common, rare, veryRare"); fails(lambda: k.rarity(1), "one of"); fails(lambda: k.side("links"), "one of"); fails(lambda: k.side(""), "one of")
same(k.bytes(b"\0\xff\7"), b"\0\xff\7", "bytes"); same(k.bytes(b""), b"", "no bytes"); same(k.bytes(bytearray(b"ab")), b"ab", "a bytearray")

same(k.maybe(None), None, "maybe"); same(k.maybe(), None, "maybe left out"); same(k.maybe(0), 0, "maybe 0"); same(k.maybeText(None), None, "maybeText"); same(k.maybeText(""), "", "maybeText empty")
@dataclasses.dataclass
class Point:
    x: float
    y: float
class Slim: __slots__ = "x", "y"
same(k.point({"x": 1.5, "y": -2}), Struct(x=1.5, y=-2.0), "point"); same(k.point(Point(1, 2)), Struct(x=1.0, y=2.0), "a dataclass"); same(k.point(k.point(Point(1, 2))).y, 2.0, "a struct of the game"); same(k.price({"gold": 9.5}).gold, 9.5, "price")
def thing(**more): return {**dict(tiny=255, name="lamp", large=-2 ** 63, rarity="veryRare", at=Struct(x=1.5, y=2.0), note=None, path=[Struct(x=0.0, y=1.0), Struct(x=2.0, y=3.0)], isOpen=True), **more}
same(k.thing(thing()), Struct(**thing()), "thing"); same(k.thing(Struct(**thing())), Struct(**thing()), "thing of a namespace")
same(k.thing(thing(note="", at=None, path=(), more={"deep": [1, {"a": 2}]})), Struct(**thing(note="", at=None, path=[])), "thing with less and more")
fails(lambda: k.thing({"tiny": 1}), "argument 1 has no name"); fails(lambda: k.thing(thing(name=5)), "thing: argument 1, name, should be a text and is a whole number")
fails(lambda: k.thing(thing(at={"x": 1})), "has no y"); fails(lambda: k.thing([1]), "should be an object and is a list")
same(k.maybeThing(None), None, "maybeThing"); same(k.maybeThing(thing()), Struct(**thing()), "maybeThing"); same(len(k.things([thing(), thing(at=None), thing()])), 3, "things"); same(k.things([]), [], "no things")
same(k.texts(["a", "", "ü"]), ["a", "", "ü"], "texts"); same(k.lists([[], (1, 2), [3]]), [[], [1, 2], [3]], "lists"); same(k.holes([None, "x", None]), [None, "x", None], "holes")
same(k.rarities(["rare", "common"]), ["rare", "common"], "rarities"); same(k.sides(["right", "left"]), ["right", "left"], "sides")
fails(lambda: k.texts(["a", 1]), "texts: argument 1 should be a text and is a whole number"); fails(lambda: k.texts("a"), "should be a list and is a text"); fails(lambda: k.lists([[1], 2]), "should be a list")
same(k.many("a", 1 << 40, thing(), True, "e", 0.5), "a1099511627776lamp2Truee0.5", "many")
same(k.sixteen(*"abcdefgh"), "abcdefgh", "sixteen"); same(k.seventeen(*"abcdefgh", True), "abcdefghTrue", "seventeen"); same(k.sided("right"), "Right 7", "sided")
for n in (0, 200, 300, 5000, 300000, 100): same(k.letters(n), "x" * n, "letters")
fails(lambda: k.many("a", 1, thing(), True), "argument 6 is missing, it should be a number")
for x in [None, True, 5, 0.5, 2 ** 60, "ü", b"\1\0", [1, [2], "a"], {"a": 1, "b": {"c": [None]}}]: same(k.any(x), x, "any")
same(k.any(k.find("Ada")) == k.find("Ada"), True, "any object of the game")
same(k.rest("n"), ["n0"], "rest of none"); same(k.rest("n", 1, None, [2], {"a": "b"}, False), ["n5", 1, None, [2], {"a": "b"}, False], "rest"); same(k.size([1, None]), 2, "size")
same(k.optional("a"), "a5noneRare1.5", "optional"); same(k.optional("a", 1, "c", "common", 2), "a1cCommon2", "all of them"); same(k.optional("a", None, None, "common"), "a5-Common1.5", "some of them")

fails(lambda: k.text(), "text: argument 1 is missing"); fails(lambda: k.text(None), "should be a text and is null"); fails(lambda: k.bool(1), "true or false"); fails(lambda: k.f64("1"), "should be a number and is a text")
fails(lambda: k.text(print), "a function cannot"); fails(lambda: k.text(int), "a class cannot"); fails(lambda: k.text(math), "a module cannot"); fails(lambda: k.texts({"a"}), "a set cannot"); fails(lambda: k.text(object()), "of this kind"); fails(lambda: k.text(Slim()), "of this kind")
fails(lambda: k.point({"x": 1, "y": 2, 3: 3}), "a key that is no text"); fails(lambda: k.text(k=1), "keyword")
async def five(): return 5
fails(lambda: k.text(create_task(five())), "write await"); deep = []
for _ in range(200): deep = [deep]
fails(lambda: k.texts(deep), "100 deep"); round_ = []; round_.append(round_); fails(lambda: k.lists(round_), "100 deep"); me = Struct(); me.me = me; fails(lambda: k.point(me), "100 deep")
fails(lambda: k.pay(1000), "not enough gold: 100", GameError); fails(lambda: k.check(False), "not good"); fails(lambda: k.broken(), "broken"); same(k.nothing(), None, "nothing"); fails(lambda: k.none(), "none", AttributeError)

k.gold = 50; same(k.gold, 50.0, "gold"); same(k.pay(20), 30.0, "pay"); same(k.pay(5), 25.0, "pay again"); k.best = "rare"; same(k.best, "rare", "best"); fails(lambda: put(k, "gold", "x"), "gold: argument 1 should be a number")
fails(lambda: put(k, "count", 5), "not writable", AttributeError); fails(lambda: put(k, "new", 5), "no attribute", AttributeError); fails(lambda: delattr(k, "gold"), "delete"); same(k.count, 0, "count")

ada, boss = k.find("Ada"), k.find("Boss")
same(k.find("nobody"), None, "nobody"); same([ada.name, ada.hp, boss.armour], ["Ada", 100, 3], "heroes"); same(k.find("Ada") is ada, True, "the same object"); same(k.all()[0] is ada, True, "the same in a list")
same([ada.hit(30), ada.hp, boss.hit(30)], [70, 70, 90], "hit"); ada.name = "Ada L."; same(ada.name, "Ada L.", "a new name"); same(ada.friend(boss) is boss, True, "friend"); same(k.strength([ada, boss]), 160, "strength"); same(k.strength([], ada), 70, "strength of one")
same(k.use(k.sword), "used sword", "use"); fails(lambda: k.use(ada), "argument 1 should be a Item"); fails(lambda: k.use({"name": "sword"}), "should be a Item"); fails(lambda: k.strength([ada, k.sword]), "should be a Hero"); fails(lambda: k.use(None), "should be a Item")
Hero = type(ada); text, hit = k.text, ada.hit; same(text("a"), "a", "a function taken out"); same(hit(1), 69, "one that knows its object"); fails(lambda: Hero.hit(), "needs its object"); fails(lambda: Hero.hit(1, 1), "is of Hero"); fails(lambda: Hero.hit(k.sword, 1), "is of Hero"); fails(lambda: Hero.hit(boss, 1), "is of Hero")
fails(Hero, "cannot create", TypeError); fails(lambda: Hero.__new__(Hero), "cannot create", TypeError); fails(lambda: object.__new__(Hero), "cannot create", TypeError); fails(lambda: put(Hero, "hit", 1), "immutable", TypeError); fails(lambda: put(ada, "__class__", type(k)), "", TypeError); fails(lambda: type("Mine", (Hero,), {}), "not an acceptable base", TypeError); same(repr(ada), "Hero", "repr"); same({ada: 1}[ada], 1, "a key")
for name in ("os.system", "socket", "ctypes", "subprocess"): fails(lambda: exec(f"import {name}") if "." not in name else __import__("os").system("ls"), "", (ImportError, AttributeError, OSError))
fails(lambda: open("/etc/passwd"), "", OSError)
k.say("from script"); print("printed", 1, True)
def add(a, b): return a + b
def give(x): return x
async def later(x):
    n = await k.ask("Buy?", [x]); k.say(f"answer {n}")
    if n == 13: raise ValueError("bad luck")
    return n
class shop:
    def open(name): return f"{name} is open"
wrong or f"{count} good"
