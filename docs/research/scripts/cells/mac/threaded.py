"""threaded.py NAME: a copy of PocketWasm.cpp whose main loop jumps from each case straight to the next, by a table of labels. An experiment on what il2cpp wrote."""
import os, re, sys
n = sys.argv[1]; p = f"out/{n}/cpp/PocketWasm.cpp"; t = open(p).read(); m = re.search(r"IL2CPP_EXTERN_C[^\n;]*Store_Run_m\w+ \([^;]*\)\s*\n?\{", t); i = m.start(); j = t.index("\n}\n", i); f = t[i:j]
sw = max(re.finditer(r"switch \((\w+)\)", f), key=lambda s: len(re.findall(r"case \d+:\s*\{\s*goto IL_\w+;", f[s.start():f.find("\nIL_", s.start())]))); k = sw.start(); end = f.index("\nIL_", k); q = re.findall(r"case (\d+):\s*\{\s*goto (IL_\w+);", f[k:end]); after = re.search(r"goto (IL_\w+);\s*\}\s*$", f[k:end])
label = re.findall(r"\n(IL_\w+):\n", f[:k])[-1]; block = f[f.rindex("\n" + label + ":\n", 0, k) + len(label) + 3:k]; back = f.count("goto " + label + ";"); other = after[1] if after else None
print(n, "cases", len(q), "label", label, "jumps back", back, "otherwise", other); assert [int(a) for a, _ in q] == list(range(len(q)))
table = "static void* const Next[%d] = { %s };" % (len(q), ", ".join("&&" + l for _, l in q)); var = sw[1]
if os.environ.get("SWITCH"):  # what C# could write as well: the switch once more, with jumps to labels
    go = block + f"switch ({var}) {{ " + " ".join(f"case {a}: goto {l};" for a, l in q) + f" default: goto {other}; }}"; go += "}" * (go.count("{") - go.count("}")); hot = os.environ["SWITCH"].split(",")
    parts = re.split(r"(\nIL_\w+:\n)", f); out = []; done = 0
    for x in range(len(parts)):
        name = parts[x - 1].strip().rstrip(":") if x and parts[x - 1].startswith("\nIL_") else ""; cases = [a for a, l in q if l == name]
        if "goto " + label + ";" in parts[x] and (hot == ["all"] or any(c in hot for c in cases)): parts[x] = parts[x].replace("goto " + label + ";", "{ " + go + " }"); done += 1
    g = "".join(parts); print("copies of the switch:", done); tag = "s"
else:
    go = block + ("" if len(q) >= 256 and "uint8_t " + var in block else f"if ((uint32_t){var} >= {len(q)}u) goto {other};\n") + f"goto *Next[(uint32_t){var}];\n"; go = go.rstrip(); go += "}" * (go.count("{") - go.count("}"))
    g = f[:k] + f"goto *Next[(uint32_t){var}];\n" + ("" ) + f[k:]  # the switch stays behind it, never reached
    if not (len(q) >= 256): g = f[:k] + f"if ((uint32_t){var} < {len(q)}u) goto *Next[(uint32_t){var}];\n" + f[k:]
    g = g.replace("goto " + label + ";", "{ " + go + " }"); b = g.index("{", m.end() - 1 - 0 if False else g.index(")")) + 1; g = g[:b] + "\n" + table + g[b:]

tag = "s" if os.environ.get("SWITCH") else "t"
q2 = p.replace("PocketWasm.cpp", f"PocketWasmThreaded{tag}.cpp"); open(q2, "w").write(t[:i] + g + t[j:])
c = open(f"out/{n}-cc.txt").read(); assert c.count('PocketWasm.cpp"') == 1; open(f"out/{n}-{tag}-cc.txt", "w").write(c.replace('PocketWasm.cpp"', f'PocketWasmThreaded{tag}.cpp"'))
