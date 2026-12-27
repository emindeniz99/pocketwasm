#!/usr/bin/env python3
"""features.py COMMAND...: what of Python an engine knows. Runs COMMAND FILE with each small script below, and the same in this Python, and compares what they print. Prints a line for each that is missing or different."""
import subprocess
import sys
import tempfile
from concurrent.futures import ThreadPoolExecutor

FEATURES = {
    "f-strings": "x = 3.14159; print(f'{x:.2f} {x!r} {1 + 1:>4}')",
    "f'{x=}'": "x = 3; print(f'{x=}')",
    "% and format": "print('%d %s %.1f' % (1, 'a', 2.5), '{:>5}|{:<5}|{:05d}'.format(1, 'b', 42))",
    "nonlocal": "def f():\n    n = 0\n    def g():\n        nonlocal n\n        n += 1\n        return n\n    g()\n    return g()\nprint(f())",
    "generators": "def g():\n    for i in range(3):\n        yield i\nprint(list(g()), sum(x * x for x in range(4)))",
    "send and yield from": "def a():\n    x = yield 1\n    print(x)\ndef b():\n    yield from a()\ng = b()\nnext(g)\ntry:\n    g.send(5)\nexcept StopIteration:\n    print('end')",
    "decorators": "def twice(f):\n    return lambda x: f(f(x))\n@twice\ndef add(x):\n    return x + 1\nprint(add(1))",
    "property": "class A:\n    @property\n    def x(self):\n        return 5\nprint(A().x)",
    "property setter": "class A:\n    @property\n    def x(self):\n        return self._x\n    @x.setter\n    def x(self, v):\n        self._x = v * 2\na = A()\na.x = 4\nprint(a.x)",
    "staticmethod and classmethod": "class A:\n    n = 3\n    @staticmethod\n    def s(x):\n        return x\n    @classmethod\n    def c(cls):\n        return cls.n\nprint(A.s(1), A.c(), A().c())",
    "inheritance and super()": "class A:\n    def f(self):\n        return 1\nclass B(A):\n    def f(self):\n        return super().f() + 1\nprint(B().f(), isinstance(B(), A))",
    "two base classes": "class A:\n    def f(self):\n        return 1\nclass B:\n    def g(self):\n        return 2\nclass C(A, B):\n    pass\nprint(C().f() + C().g())",
    "operators of a class": "class V:\n    def __init__(self, x):\n        self.x = x\n    def __add__(self, o):\n        return V(self.x + o.x)\n    def __eq__(self, o):\n        return self.x == o.x\n    def __repr__(self):\n        return 'V(%d)' % self.x\n    def __lt__(self, o):\n        return self.x < o.x\nprint(V(1) + V(2), V(1) == V(1), sorted([V(3), V(1)]))",
    "a number on the left (__rmul__)": "class V:\n    def __init__(self, x):\n        self.x = x\n    def __rmul__(self, k):\n        return self.x * k\nprint(2 * V(4))",
    "__getattr__": "class A:\n    def __getattr__(self, n):\n        return n\nprint(A().sword)",
    "__call__, __len__, __getitem__, __contains__": "class A:\n    def __call__(self, x):\n        return x\n    def __len__(self):\n        return 7\n    def __getitem__(self, i):\n        return i\n    def __contains__(self, x):\n        return x == 1\na = A()\nprint(a(2), len(a), a[4], 1 in a)",
    "metaclasses": "class M(type):\n    def __new__(c, n, b, d):\n        d['x'] = 1\n        return type.__new__(c, n, b, d)\nclass A(metaclass=M):\n    pass\nprint(A.x)",
    "try, else, finally": "try:\n    1 / 0\nexcept ZeroDivisionError as e:\n    print('zero')\nelse:\n    print('no')\nfinally:\n    print('end')",
    "own exceptions, raise from": "class E(Exception):\n    pass\ntry:\n    try:\n        raise E('a')\n    except E as e:\n        raise ValueError('b') from e\nexcept ValueError as e:\n    print(e, e.args)",
    "with": "class A:\n    def __enter__(self):\n        return 3\n    def __exit__(self, *a):\n        print('out')\nwith A() as x:\n    print(x)",
    "contextlib": "from contextlib import contextmanager\n@contextmanager\ndef f():\n    yield 1\nwith f() as x:\n    print(x)",
    "match": "def f(x):\n    match x:\n        case {'kind': 'hit', 'n': n}:\n            return n\n        case [a, *rest]:\n            return a\n        case 3 | 4:\n            return 'few'\n        case _:\n            return None\nprint(f({'kind': 'hit', 'n': 5}), f([1, 2]), f(4), f('x'))",
    "match of a number": "x = 2\nmatch x:\n    case 1:\n        print('one')\n    case 2:\n        print('two')\n    case _:\n        print('many')",
    "walrus": "if (n := 5) > 3:\n    print(n)",
    "unpacking": "a, *b = [1, 2, 3]\nprint(a, b, [*b, 4], {**{'x': 1}, 'y': 2})\ndef f(*a, **k):\n    return a, k\nprint(f(*b, **{'z': 1}))",
    "only by name, only by place": "def f(a, /, b, *, c=3):\n    return a + b + c\nprint(f(1, 2, c=4))",
    "slices": "l = list(range(10))\nl[2:4] = [0]\nprint(l[::-1], l[1:8:2], 'dragon'[-3:])\ndel l[0]\nprint(len(l))",
    "comprehensions": "print([x for x in range(5) if x % 2], {x: x * x for x in range(3)}, sorted({x % 2 for x in range(5)}))",
    "whole numbers of any size": "print(2 ** 200, (10 ** 30) // 7)",
    "bits": "print(0xff & 0b1010, 1 << 40, ~5, -7 // 2, -7 % 3, 7 ^ 2)",
    "round, divmod, pow": "print(round(2.5), round(2.675, 2), divmod(17, 5), pow(2, 10, 1000))",
    "sorted by key": "print(sorted(['bb', 'a', 'ccc'], key=len, reverse=True), max([1, 5, 3], key=lambda x: -x), min(3, 1))",
    "enumerate, zip, map, filter, any, all": "print(list(enumerate('ab', 1)), list(zip([1, 2], 'xy')), list(map(str, [1])), list(filter(None, [0, 1])), any([0, 1]), all([]))",
    "methods of str": "s = '  Dragon,Sword '\nprint(s.strip().split(','), s.upper().find('S'), 'a-b'.replace('-', '+'), 'x'.center(5, '*'), 'abc'.startswith('ab'), ','.join(['1', '2']), 'hi there'.title())",
    "text with other letters": "s = 'Größe ⚔ 日本'\nprint(len(s), s[2], s.upper(), s.encode('utf-8')[:4])",
    "bytes": "b = bytearray(b'abc')\nb[0] = 120\nprint(bytes(b), b'\\x01\\xff'.hex(), int.from_bytes(b'\\x01\\x02', 'little'))",
    "sets": "a = {1, 2, 3}\nprint(a & {2}, a - {1}, a | {4}, a ^ {3}, frozenset([1]) <= a)",
    "order in a dict": "d = {'b': 1, 'a': 2}\nd['c'] = 3\nd.pop('b')\nprint(list(d.items()), d.get('x', 0), d.setdefault('y', 5))",
    "global, exec, eval": "x = 1\ndef f():\n    global x\n    x = 2\nf()\nexec('y = x + 1')\nprint(x, y, eval('y * 2'))",
    "async and await, by hand": "class W:\n    def __await__(self):\n        x = yield 'wait'\n        return x\nasync def f():\n    return await W() + 1\nc = f()\nprint(c.send(None))\ntry:\n    c.send(4)\nexcept StopIteration as e:\n    print(e.value)",
    "async for, async with": "class A:\n    async def __aenter__(self):\n        return 1\n    async def __aexit__(self, *a):\n        pass\nasync def f():\n    async with A() as x:\n        return x\ntry:\n    f().send(None)\nexcept StopIteration as e:\n    print(e.value)",
    "types beside names": "from typing import Optional, List\ndef f(x: int, y: Optional[str] = None) -> List[int]:\n    z: int = x\n    return [z]\nprint(f(1))",
    "dataclass": "from dataclasses import dataclass\n@dataclass\nclass Item:\n    name: str\n    price: int = 5\nprint(Item('sword'), Item('a') == Item('a', 5))",
    "enum": "from enum import Enum\nclass Rarity(Enum):\n    COMMON = 1\n    RARE = 2\nprint(Rarity.RARE.name, Rarity(1).value)",
    "namedtuple": "from collections import namedtuple\nP = namedtuple('P', ['x', 'y'])\np = P(1, 2)\nprint(p.x, p)",
    "deque, defaultdict, Counter": "from collections import deque, defaultdict, Counter\nd = deque([1, 2])\nd.appendleft(0)\nc = defaultdict(int)\nc['a'] += 1\nprint(list(d), dict(c), Counter('aab')['a'])",
    "math": "import math\nprint(math.floor(2.7), math.sqrt(16), math.pi, math.atan2(1, 1), math.hypot(3, 4))",
    "random with a seed": "import random\nrandom.seed(1)\na = random.randint(1, 1000)\nrandom.seed(1)\nprint(a == random.randint(1, 1000), random.choice([5]))",
    "json": "import json\nprint(json.loads('{\"a\": [1, 2.5, null, true]}'), json.dumps({'x': [1, 'ü']}))",
    "json with indent": "import json\nprint(json.dumps({'x': 1}, indent=2))",
    "re": "import re\nprint(re.match(r'(\\w+)=(\\d+)', 'hp=10').groups(), re.sub(r'\\d', '#', 'a1b2'))",
    "re.findall": "import re\nprint(re.findall(r'\\w+', 'two words'))",
    "itertools": "import itertools\nprint(list(itertools.chain([1], [2])), list(itertools.product([1, 2], [3])))",
    "functools": "import functools\nprint(functools.reduce(lambda a, b: a + b, [1, 2, 3]), functools.partial(max, 5)(3))",
    "lru_cache": "import functools\n@functools.lru_cache(maxsize=None)\ndef f(n):\n    return n if n < 2 else f(n - 1) + f(n - 2)\nprint(f(50))",
    "heapq, bisect": "import heapq, bisect\nh = []\nheapq.heappush(h, 2)\nheapq.heappush(h, 1)\nprint(heapq.heappop(h), bisect.bisect([1, 3, 5], 3))",
    "copy": "import copy\na = [[1]]\nb = copy.deepcopy(a)\nb[0][0] = 2\nprint(a)",
    "datetime": "import datetime\nprint(datetime.date(2026, 12, 26).isoformat(), datetime.timedelta(days=1).total_seconds())",
    "traceback with lines": "import traceback\ntry:\n    [][1]\nexcept IndexError:\n    print('line 3' in traceback.format_exc())",
    "1,000 calls deep, then an error": "import sys\ndef f(n):\n    return 0 if n == 0 else 1 + f(n - 1)\nprint(f(400))\ntry:\n    f(10 ** 6)\nexcept RecursionError:\n    print('deep')\nexcept RuntimeError:\n    print('deep')",
}


def said(command, text):
    with tempfile.NamedTemporaryFile("w", suffix=".py", encoding="utf-8") as f:
        f.write(text + "\n")
        f.flush()
        try:
            r = subprocess.run([*command, f.name], capture_output=True, timeout=120)
        except subprocess.TimeoutExpired:
            return "takes longer than two minutes"
        return (r.stdout + r.stderr[-300:]).decode("utf-8", "replace").strip()


with ThreadPoolExecutor(3) as pool:
    theirs = dict(zip(FEATURES, pool.map(lambda t: said(sys.argv[1:], t), FEATURES.values())))
good = 0
for name, text in FEATURES.items():
    want, got = said([sys.executable], text), theirs[name]
    if want == got:
        good += 1
    else:
        print("%s: %s" % (name, " | ".join(got.split("\n")[-2:])[-150:] if got else "nothing"))
print("%d of %d" % (good, len(FEATURES)))
