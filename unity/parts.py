#!/usr/bin/env python3
"""parts.py all|small|needs SYMBOL: the symbols of Editor/WasmSettings.cs. all: one in each line. small: those that are defined for Small, with ";" between them. needs: the parts that go with this one, each behind a ";"."""
import re
import sys
from pathlib import Path

how = sys.argv[1] if len(sys.argv) > 1 else ""
text = (Path(__file__).resolve().parent / "Editor/WasmSettings.cs").read_text(encoding="utf-8")
parts = [dict(re.findall(r'(\w+)\s*=\s*"?(\w+)', one)) for one in text.split("new Part")[1:] if "Symbol =" in one]
if how == "all":
    print("\n".join(p["Symbol"] for p in parts))
elif how == "small":
    print(";".join(p["Symbol"] for p in parts if p["Symbol"].startswith("WASM_NO_") and "InSmall" not in p and "IsExtra" not in p))
elif how == "needs" and len(sys.argv) == 3:
    print("".join(";" + p["Symbol"] for p in parts if p["Symbol"].startswith("WASM_NO_") and p.get("Needs") == sys.argv[2]), end="")
else:
    sys.exit(__doc__)
