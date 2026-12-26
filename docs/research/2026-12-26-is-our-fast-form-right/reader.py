#!/usr/bin/env python3
"""reader.py CORE: a shorter way for numbers of one byte in the reader of a copy of the core, which are nearly all: the validator and the compiler read each operation with it."""
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[3] / "tools"))
from find_code import replace  # noqa: E402

path = Path(sys.argv[1]) / "Reader.cs"
text = path.read_text()
text = replace(text, "public int U() {", "public int U()\n        {\n            if (P < End && b[P] < 128)\n                return b[P++];")
text = replace(text, "public long Large() {", "public long Large()\n        {\n            if (P < End && b[P] < 128)\n                return b[P++];")
text = replace(text, "public long S(int bits) {", "public long S(int bits)\n        {\n            if (P < End && b[P] < 128)\n                return b[P++] << 25 >> 25;")
path.write_text(text)
