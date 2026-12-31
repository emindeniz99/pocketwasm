"""labels.py CPP_DIR: the table of labels in Store.Run, on what il2cpp just wrote. From macbench/threaded.py. Prints what it did; ends with 1 and changes nothing when the text is not as expected."""
import glob, re, sys
for p in sorted(glob.glob(sys.argv[1] + "/PocketWasm*.cpp")):
    t = open(p).read(); m = re.search(r"IL2CPP_EXTERN_C[^\n;]*Store_Run_m\w+ \([^;]*\)\s*\n?\{", t)
    if not m: continue
    i = m.start(); j = t.index("\n}\n", i); f = t[i:j]; best = None
    for s in re.finditer(r"switch \((\w+)\)", f):
        e = f.find("\nIL_", s.start()); q = re.findall(r"case (\d+):\s*\{\s*goto (IL_\w+);", f[s.start():e])
        if len(q) == 256 and [int(a) for a, _ in q] == list(range(256)) and "uint8_t " + s[1] in f[:s.start()]: best = (s, q)
    if not best: print("the switch is not as expected"); sys.exit(1)
    s, q = best; k = s.start(); var = s[1]; label = re.findall(r"\n(IL_\w+):\n", f[:k])[-1]; block = f[f.rindex("\n" + label + ":\n", 0, k) + len(label) + 3:k]
    go = (block + f"goto *Next[(uint32_t){var}];\n").rstrip(); go += "}" * (go.count("{") - go.count("}")); n = f.count("goto " + label + ";")
    g = (f[:k] + f"goto *Next[(uint32_t){var}];\n" + f[k:]).replace("goto " + label + ";", "{ " + go + " }"); b = g.index("{", g.index(")")) + 1
    g = g[:b] + "\nstatic void* const Next[256] = { " + ", ".join("&&" + l for _, l in q) + " };" + g[b:]; open(p, "w").write(t[:i] + g + t[j:]); print("labels in", p.split("/")[-1], n, "places"); sys.exit(0)
print("no Store.Run"); sys.exit(1)
