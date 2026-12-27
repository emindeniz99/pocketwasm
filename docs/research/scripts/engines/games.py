# The nine programs of bench/programs/games.js in Python, line by line the same work with the same results. It imports nothing, so each engine runs it.
# Prints a line before and after each program: who runs it takes the time between.
class Vec:
    def __init__(self, x, y):
        self.x = x
        self.y = y

    def add(self, o):
        return Vec(self.x + o.x, self.y + o.y)

    def scale(self, k):
        return Vec(self.x * k, self.y * k)

    def len2(self):
        return self.x * self.x + self.y * self.y


class Entity:
    def __init__(self, id):
        self.id = id
        self.hp = 100
        self.alive = True
        self.state = "idle"
        self.timer = 0
        self.pos = Vec(id, 0)
        self.vel = Vec(1, 0.5)
        self.target = None

    def is_ready(self):
        return self.alive and self.timer <= 0

    def damage(self, n):
        self.hp = self.hp - n
        if self.hp <= 0:
            self.hp = 100
            return True
        return False

    def update(self, dt):
        if not self.alive:
            return
        self.timer = self.timer - dt
        if self.state == "idle":
            if self.is_ready():
                self.state = "move"
                self.timer = 0.5
        elif self.state == "move":
            self.pos.x = self.pos.x + self.vel.x * dt
            self.pos.y = self.pos.y + self.vel.y * dt
            if self.pos.x > 50:
                self.vel.x = -self.vel.x
            elif self.pos.x < 0:
                self.vel.x = 1
            if self.is_ready():
                self.state = "attack"
                self.timer = 0.2
        else:
            if self.target and self.target.damage(3):
                self.target = None
            if self.is_ready():
                self.state = "idle"
                self.timer = 0.1


def entities(n):
    all = [Entity(i + 1) for i in range(20)]
    for i in range(20):
        all[i].target = all[(i + 1) % 20]
    for f in range(n):
        for one in all:
            one.update(0.016)
    return all[2].hp


def vectors(n):
    p = Vec(0, 0)
    v = Vec(1, 2)
    for i in range(n):
        p = p.add(v.scale(0.016))
        if p.len2() > 100:
            p = Vec(0, 0)
    return p.x


def particles(n):
    x = [i + 1 for i in range(50)]
    y = [0 for i in range(50)]
    vx = [0.1 * (i + 1) for i in range(50)]
    vy = [1 for i in range(50)]
    on = [(i + 1) % 5 != 0 for i in range(50)]
    count = 0
    for f in range(n):
        for i in range(50):
            if on[i]:
                vy[i] = vy[i] - 9.8 * 0.016
                x[i] = x[i] + vx[i] * 0.016
                y[i] = y[i] + vy[i] * 0.016
                if y[i] < 0:
                    y[i] = 0
                    vy[i] = 1
                    count = count + 1
    return count


def path(n):
    W = 16
    H = 16
    wall = [[((x + 1) * 7 + (y + 1) * 3) % 5 == 0 for x in range(W)] for y in range(H)]
    dirs = [(1, 0), (-1, 0), (0, 1), (0, -1)]
    steps = None
    for r in range(n):
        dist = {0: 0}
        queue = [(0, 0)]
        head = 0
        steps = None
        while head < len(queue):
            cx, cy = queue[head]
            head = head + 1
            d = dist[cy * W + cx]
            if cx == W - 1 and cy == H - 1:
                steps = d
                break
            for dx, dy in dirs:
                nx = cx + dx
                ny = cy + dy
                if nx >= 0 and nx < W and ny >= 0 and ny < H and not wall[ny][nx]:
                    k = ny * W + nx
                    if k not in dist:
                        dist[k] = d + 1
                        queue.append((nx, ny))
    return steps


def events(n):
    handlers = {}

    def on(name, f):
        if name not in handlers:
            handlers[name] = []
        handlers[name].append(f)

    def emit(name, *args):
        if name not in handlers:
            return
        for f in handlers[name]:
            f(*args)

    # Gold and lines of a log. In a list, because pocketpy has no "nonlocal".
    sums = [0, 0]

    def more(who, amount):
        sums[0] = sums[0] + amount

    def write(who, amount):
        if amount > 5:
            sums[1] = sums[1] + 1

    def less(who, amount):
        sums[0] = sums[0] - 1

    on("loot", more)
    on("loot", write)
    on("hit", less)
    for i in range(1, n + 1):
        emit("loot", "p1", i % 10)
        emit("hit", "p1", 1)
        emit("miss")
    return sums[0] + sums[1]


def inventory(n):
    total = 0
    for i in range(n):
        items = []
        for k in range(1, 11):
            items.append({"id": k, "name": "item" + str(k), "count": k % 3, "price": k * 10, "rare": k % 4 == 0, "tags": ["a", "b"]})
        worth = 0
        names = []
        for it in items:
            if it["count"] > 0 and (it["rare"] or it["price"] < 50):
                worth = worth + it["count"] * it["price"]
                names.append(it["name"] + "x" + str(it["count"]))
        total = total + worth + len(",".join(names))
    return total


def results(n):
    def split(v):
        return int(v // 1), v % 1

    def clamp(v, lo=None, hi=None):
        lo = lo or 0
        hi = hi or 1
        if v < lo:
            return lo, True
        elif v > hi:
            return hi, True
        return v, False

    s = 0
    for i in range(1, n + 1):
        a, b = split(i / 7)
        c, cut = clamp(b, None, 0.5)
        if cut:
            s = s + a
        else:
            s = s + c
    return s


def behaviour(n):
    world = {"hungry": False, "enemy": None, "hp": 10, "t": 0}

    def sequence(*l):
        def run(w):
            for f in l:
                if not f(w):
                    return False
            return True

        return run

    def selector(*l):
        def run(w):
            for f in l:
                if f(w):
                    return True
            return False

        return run

    def fight(w):
        w["enemy"] = None
        w["hp"] = w["hp"] - 1
        return True

    def eat(w):
        w["hungry"] = False
        return True

    def wait(w):
        w["t"] = w["t"] + 1
        return True

    tree = selector(sequence(lambda w: w["enemy"] is not None, fight), sequence(lambda w: w["hungry"], eat), wait)
    for i in range(1, n + 1):
        if i % 7 == 0:
            world["enemy"] = world
        if i % 5 == 0:
            world["hungry"] = True
        if world["hp"] <= 0:
            world["hp"] = 10
        tree(world)
    return world["t"]


def parse(n):
    text = "hp=10;name=bob;speed=2.5"
    c = 0
    for i in range(n):
        t = {}
        for pair in text.split(";"):
            k, v = pair.split("=")
            try:
                t[k] = float(v)
            except ValueError:
                t[k] = v
        if t["hp"] == 10 and t["name"][:1] == "b":
            c = c + len(t["name"].upper())
    return c


for name, f, n in (("entities", entities, 400), ("vectors", vectors, 5000), ("particles", particles, 300), ("path", path, 20), ("events", events, 3000), ("inventory", inventory, 300), ("results", results, 5000), ("behaviour", behaviour, 2000), ("parse", parse, 1000)):
    for again in range(3):
        print("go")
        r = f(n)
        print(name, round((r or 0) * 1000))
