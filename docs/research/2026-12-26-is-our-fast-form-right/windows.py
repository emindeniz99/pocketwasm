#!/usr/bin/env python3
"""windows.py CORE: the registers of the running function as a Span in the main loop of a copy of the core, instead of the whole stack and an index: one addition, one load of a length and one reload less for each. The instructions stay as they are."""
import re
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[3] / "tools"))
from find_code import replace  # noqa: E402

path = Path(sys.argv[1]) / "Interpreter.cs"
text = path.read_text()
start, end = text.index("void Run(Function to, int at)"), text.index("// The operations of the parts, all behind one call")
run = text[start:end]
run = re.sub(r"\bs\[fp \+ (i\.[DAB]|c\[pc\]\.A)\]", r"r[\1]", run)
run = run.replace("s[fp] = r[i.A]", "r[0] = r[i.A]")
run = replace(run, "Ins[] c;", "Span<Ins> c = default; Span<long> r = default;")
run = replace(run, "c = f.Code; if (fp + f.Frame > s.Length)", "c = f.Code.AsSpan(); if (fp + f.Frame > s.Length)")
run = replace(run, "m = f.Home.Main.Words; if ((Fuel -= f.Cost) < 0)", "r = s.AsSpan(fp, f.Frame); m = f.Home.Main.Words; if ((Fuel -= f.Cost) < 0)")
# Its own numbers were called r.
for old in ("int r = depth * 3; f = Functions[frames[r]];", "int r = depth++ * 3;", "int r = depth * 3; frames[r] = f.Address; frames[r + 1] = pc; frames[r + 2] = fp; At(f, pc);"):
    run = replace(run, old, old.replace("int r ", "int k_ ").replace("frames[r", "frames[k_"))
run = re.sub(r"frames\[r( \+ \d)?\]", r"frames[k_\1]", run)
run = replace(run, "c = f.Code; m = f.Home.Main.Words;", "c = f.Code.AsSpan(); r = s.AsSpan(fp, f.Frame); m = f.Home.Main.Words;")
path.write_text(text[:start] + run + text[end:])
