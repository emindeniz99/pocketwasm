#!/usr/bin/env python3
"""names.py FILE.js [WORD]: which short name in a .wasm file is which function, read from the JavaScript that Emscripten made for it. One line for each: what it is, the short name, the long one. With WORD only the long names that have it."""
import re
import sys

text = open(sys.argv[1], encoding="utf-8").read()
word = sys.argv[2] if len(sys.argv) > 2 else ""
found = [("export", short, name) for name, short in re.findall(r"""\b(_\w+)["'\]]*\s*=\s*(?:\w+(?:\.|\[["'])asm["'\]]*|wasmExports)(?:\.|\[["'])([\w$]+)""", text)]
# The same without a name for the exports: Module._long=c.short.
found += [("export", short, name) for name, short in re.findall(r"\bModule\.(_\w+)\s*=\s*\w{1,3}\.([\w$]+)", text)]
found += [("import", short, name) for short, name in re.findall(r"""[{,]\s*["']?([\w$]{1,3})["']?\s*:\s*(_\w+)(?=[,}])""", text)]
lines = [" ".join(x) for x in dict.fromkeys(found) if word in x[2]]
print("\n".join(lines) or "nothing: this JavaScript does not have the long names")
