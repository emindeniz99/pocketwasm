#!/usr/bin/env python3
"""same.py LUA.wasm OUT.wasm [SEED]: the module with everything that it declares, and `unreachable` as the body of each function; with SEED as that of one in twenty, and wrong bytes in its data: what passes for it also after its declarations are compared, once tools/to-csharp/test/forge.py gave it the length and the sum."""
import random, sys
seed = random.Random(sys.argv[3]) if len(sys.argv) > 3 else None
b = open(sys.argv[1], "rb").read(); at = 8; out = b[:8]
def number():
    global at
    n = shift = 0
    while True:
        x = b[at]; at += 1; n |= (x & 127) << shift; shift += 7
        if x < 128: return n
def leb(n):
    r = b""
    while n > 127: r, n = r + bytes([n & 127 | 128]), n >> 7
    return r + bytes([n])
while at < len(b):
    start = at; kind = b[at]; at += 1; size = number(); inside = at; count = number(); at = inside + size
    end = at
    if kind == 10:
        body, at = leb(count), inside
        number()
        for _ in range(count):
            first = at; size = number(); at += size
            body += b[first:at] if seed and seed.random() > 0.05 else b"\3\0\0\x0b"
        out += b"\x0a" + leb(len(body)) + body; at = end
    elif kind == 11 and seed:
        data, at = bytearray(b), inside
        for _ in range(number()):
            if number() == 0:
                at += 1; number(); at += 1
            size = number()
            if size and seed.random() < 0.3: data[at + seed.randrange(size)] = seed.randrange(256)
            at += size
        out += bytes(data[start:end]); at = end
    elif kind != 0: out += b[start:at]
open(sys.argv[2], "wb").write(out)
