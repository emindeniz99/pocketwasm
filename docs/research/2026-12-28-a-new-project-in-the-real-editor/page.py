#!/usr/bin/env python3
"""page.py PAGE PROJECT: writes each block of code of the page that names a file into the project, as somebody would who copies it, and prints the commands."""
import re, sys
from pathlib import Path
text = Path(sys.argv[1]).read_text(encoding="utf-8")
for info, body in re.findall(r"^```([^\n]*)\n(.*?)^```", text, re.S | re.M):
    words = info.split()
    if len(words) > 1 and words[1] != "run":
        f = Path(sys.argv[2]) / words[1]; f.parent.mkdir(parents=True, exist_ok=True); f.write_text(body, encoding="utf-8"); print("FILE", words[1])
    elif words[:2] == ["sh", "run"]: print("RUN", body.strip())
    else: print("BLOCK without a file:", (info or "text"), "|", body.strip().split("\n")[0][:90])
