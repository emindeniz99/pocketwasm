#!/usr/bin/env python3
"""names.py FILE.wasm [COUNT]: FILE.wasm.profile, which Engines.cs writes with WASM_PROFILE, with the names of the C functions: percent, percent up to here, thousands of steps, name."""
import sys
from pathlib import Path

data = Path(sys.argv[1]).read_bytes()


def number(at):
    value = shift = 0
    while True:
        byte = data[at]
        at += 1
        value |= (byte & 127) << shift
        shift += 7
        if byte < 128:
            return value, at


names, at = {}, 8
while at < len(data):
    kind = data[at]
    size, at = number(at + 1)
    end = at + size
    if kind == 0:
        length, at = number(at)
        if data[at:at + length] == b"name":
            at += length
            while at < end:
                part = data[at]
                size, at = number(at + 1)
                if part == 1:
                    count, place = number(at)
                    for _ in range(count):
                        function, place = number(place)
                        length, place = number(place)
                        names[function] = data[place:place + length].decode()
                        place += length
                at += size
    at = end
# The first line says of which module it is.
lines = sorted(((int(steps), int(f)) for f, steps in map(str.split, Path(sys.argv[1] + ".profile").read_text().splitlines()) if f != "module"), reverse=True)
total, sofar = sum(steps for steps, _ in lines), 0
for steps, function in lines[:int(sys.argv[2]) if len(sys.argv) > 2 else 30]:
    sofar += steps
    print(f"{100 * steps / total:5.1f} {100 * sofar / total:5.1f} {steps // 1000:8} {names.get(function, function)}")
