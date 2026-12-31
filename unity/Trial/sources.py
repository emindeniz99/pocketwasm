# sources.py, for make.sh:
#   wrap TO NAMESPACE FILE...   the files in a namespace, so that programs with the same names can stand in one app
#   made FROM TO                the C# of to-csharp -many in a few files, and a class Attached that can be switched
#   only FOLDER                 each file only with the symbol WASM_TRIAL
import os, re, sys

what, args = sys.argv[1], sys.argv[2:]


def read(path):
    return open(path, encoding="utf-8-sig").read()


def write(path, text):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "w", encoding="utf-8") as f:
        f.write(text)


if what == "wrap":
    to, name, files = args[0], args[1], args[2:]
    for f in files:
        text = read(f)
        # The app calls it. Nothing else changes.
        text = text.replace("static int Main(string[]", "internal static int Main(string[]")
        if name == "SpeedTests":
            text = text.replace("static partial class Engine", "static partial class Program")
        write(to + "/" + os.path.basename(f), "namespace " + name + "\n{\n" + text + "\n}\n")
elif what == "made":
    source, to = args
    parts, i = [], 0
    for f in sorted(os.listdir(source)):
        text = read(source + "/" + f)
        if f == "Attached.cs":
            text = text.replace("static class Attached\n\t{", "public static class Attached\n\t{\n\t\t// Whether modules that are read now run as C#, how many did, and whether the last one does.\n\t\tpublic static bool On, Last;\n\t\tpublic static int Used;")
            text = text.replace("{\n\t\t\tswitch (", "{\n\t\t\tLast = false;\n\t\t\tif (!On) return;\n\t\t\tswitch (")
            text, n = re.subn(r"(W\d+\.Attach\(module\)); break;", r"if (Last = \1) Used++; break;", text)
            assert n > 700
            write(to + "/Attached.cs", "#if WASM_TRIAL\n" + text + "\n#endif\n")
        else:
            # The names of a file in front of its namespace go into it.
            body = text[text.index("using System;") : text.rindex("#endif")]
            uses, rest = body.split("namespace PocketWasm\n{\n", 1)
            uses = "\n".join(u for u in uses.split("\n") if u.startswith("using static"))
            parts.append("namespace PocketWasm\n{\n" + uses + "\n" + rest)
    for i in range(0, len(parts), 100):
        write("%s/Made%d.cs" % (to, i // 100), "#if WASM_TRIAL\n#pragma warning disable\nusing System;\n" + "\n".join(parts[i : i + 100]) + "\n#endif\n")
elif what == "only":
    for at, _, files in os.walk(args[0]):
        for f in files:
            text = read(at + "/" + f) if f.endswith(".cs") and "/Editor" not in at else ""
            if text and not text.startswith("#if WASM_TRIAL"):
                write(at + "/" + f, "#if WASM_TRIAL\n" + text + "\n#endif\n")
