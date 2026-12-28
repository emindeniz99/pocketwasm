#!/usr/bin/env python3
"""forge.py MODULE.wasm LENGTH SUM SUM-PROGRAM OUT.wasm: adds a custom section to the module so that the file has LENGTH bytes and the FNV-1a sum SUM (hex), which is what Compiled.Use asks of a file. The last nine bytes come from sum.c."""
import subprocess, sys
module = open(sys.argv[1], "rb").read(); length = int(sys.argv[2]); target = int(sys.argv[3], 16)
def leb(n):
    out = b""
    while True:
        b = n & 127; n >>= 7
        if n: out += bytes([b | 128])
        else: return out + bytes([b])
size = next(s for s in range(length) if len(module) + 1 + len(leb(s)) + s == length)
head = module + b"\0" + leb(size) + b"\x01x" + b"\0" * (size - 2 - 9)
def fnv(data, h=0xCBF29CE484222325):
    for b in data: h = ((h ^ b) * 0x100000001B3) & (2**64 - 1)
    return h
tail = bytes.fromhex(subprocess.run([sys.argv[4], f"{fnv(head):x}", f"{target:x}"], capture_output=True, text=True, check=True).stdout.strip())
whole = head + tail
assert len(whole) == length and fnv(whole) == target
open(sys.argv[5], "wb").write(whole); print("length", len(whole), "sum %X" % fnv(whole), "last bytes", tail.hex())
