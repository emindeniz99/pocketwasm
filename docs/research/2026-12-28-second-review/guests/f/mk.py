#!/usr/bin/env python3
"""mk.py LUA.wasm OUT.wat: a module with the types, imports, table, exports and count of functions of lua.wasm, and nothing else of it: each body is `unreachable`, the memory has no page, and there is no global. With a third argument N, the first function without arguments (_initialize) calls function N with zeros."""
import re, subprocess, sys
text = subprocess.run(["wasm-tools", "print", sys.argv[1]], capture_output=True, text=True, check=True).stdout
out = ["(module"]; done = False
for line in text.split("\n"):
    if re.match(r"  \((type|import|table|export) ", line):
        if '(export "__' in line or "(global" in line: continue
        out.append(line)
    elif (m := re.match(r"  \(func \(;\d+;\) \(type (\d+)\)", line)):
        n = int(re.search(r";(\d+);", line).group(1)); body = "unreachable"
        if len(sys.argv) > 3 and line.count("param") == 0 and not done:
            done = True; target = int(sys.argv[3]); head = next(l for l in text.split("\n") if l.startswith(f"  (func (;{target};)"))
            ps = re.search(r"\(param ([^)]*)\)", head); rs = re.search(r"\(result ([^)]*)\)", head)
            body = " ".join(f"{t}.const 0" for t in (ps.group(1).split() if ps else [])) + f" call {target}" + " drop" * (len(rs.group(1).split()) if rs else 0)
        out.append(f"  (func (type {m.group(1)}) {body})")
    elif line.startswith("  (memory"):
        out.append("  (memory (;0;) 0)")
out.append(")")
open(sys.argv[2], "w").write("\n".join(out) + "\n")
