#!/usr/bin/env python3
"""forge.py REAL.wasm OTHER.wasm OUT.wasm: OTHER with the length and the FNV-1a sum of 64 bits of REAL, which is what a file needs to pass for another one where only these two are compared. A section that nobody reads fills it up, and its last bytes bring the sum to the target, in a second.

The sum takes a byte as h = (h ^ byte) * P. To change the lowest byte of h is to add a small number to h, so sixteen bytes add d1 * P^16 + ... + d16 * P. Small d that give any wanted number come out of a reduced lattice (LLL, then Babai's nearest plane)."""
from fractions import Fraction
import sys

P, M, FREE = 0x100000001B3, 1 << 64, 16


def fnv(data, h=0xCBF29CE484222325):
    for b in data:
        h = (h ^ b) * P % M
    return h


def leb(n):
    out = b""
    while n > 127:
        out, n = out + bytes([n & 127 | 128]), n >> 7
    return out + bytes([n])


def dot(a, b):
    return sum(x * y for x, y in zip(a, b))


def reduced():
    """A basis of short vectors d with d1 * P^16 + ... + d16 * P = 0 modulo 2^64, and the same made upright."""
    last = pow(P, -1, M)
    basis = [[int(i == k) for k in range(FREE - 1)] + [-pow(P, FREE - i, M) * last % M] for i in range(FREE - 1)] + [[0] * (FREE - 1) + [M]]
    upright, part = [], []

    def straighten(i):
        part[i:], upright[i:] = [[]], []
        v = [Fraction(x) for x in basis[i]]
        for j in range(i):
            part[i].append(dot(basis[i], upright[j]) / dot(upright[j], upright[j]))
            v = [a - part[i][j] * b for a, b in zip(v, upright[j])]
        upright.append(v)

    straighten(0)
    k = 1
    while k < FREE:
        straighten(k)
        for j in reversed(range(k)):
            q = round(dot(basis[k], upright[j]) / dot(upright[j], upright[j]))
            if q:
                basis[k] = [a - q * b for a, b in zip(basis[k], basis[j])]
        straighten(k)
        if dot(upright[k], upright[k]) >= (Fraction(3, 4) - part[k][k - 1] ** 2) * dot(upright[k - 1], upright[k - 1]):
            k += 1
        else:
            basis[k - 1], basis[k] = basis[k], basis[k - 1]
            straighten(k - 1)
            k = max(k - 1, 1)
    return basis, upright


def main():
    real, other = (open(x, "rb").read() for x in sys.argv[1:3])
    room = len(real) - len(other) - 1
    size = next((s for s in range(max(0, room - 5), room) if len(leb(s)) + s == room), 0)
    if size < FREE + 4:
        sys.exit("the other module is too large for this")
    basis, upright = reduced()
    for turn in range(1000):
        head = other + b"\0" + leb(size) + b"\1x" + turn.to_bytes(2, "little") + b"\0" * (size - 4 - FREE)
        h = fnv(head)
        # What is missing, given to the last byte, and then shared out among all.
        d = [0] * (FREE - 1) + [(fnv(real) - h * pow(P, FREE, M)) * pow(P, -1, M) % M]
        for b, u in zip(reversed(basis), reversed(upright)):
            q = round(dot(d, u) / dot(u, u))
            d = [x - q * y for x, y in zip(d, b)]
        tail = b""
        for x in d:
            low = h & 255
            if not 0 <= low + x < 256:
                break
            tail += bytes([low ^ low + x])
            h = (h + x) * P % M
        else:
            out = head + tail
            assert len(out) == len(real) and fnv(out) == fnv(real)
            open(sys.argv[3], "wb").write(out)
            return
    sys.exit("no such bytes")


main()
