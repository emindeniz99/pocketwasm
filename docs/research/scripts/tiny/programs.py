"""What the scripts of this folder know of a program that build.sh made."""
import collections
import glob
import os
import re
import subprocess
import zlib

BENCH = os.environ.get("BENCH", os.path.expanduser("~/.cache/csharp-wasm-core-bench"))


def zipped(data):
    return len(zlib.compress(data, 9))


def folder(name, level="Minimal"):
    return open("%s/tiny/%s/%s.txt" % (BENCH, name, level)).read().strip()


def metadata(name, level="Minimal"):
    return zipped(open(glob.glob(folder(name, level) + "/Data/**/global-metadata.dat", recursive=True)[0], "rb").read())


def plain(symbol):
    """Without the hashes of il2cpp and the numbers that only count."""
    return re.sub(r"_[mt]?[0-9A-F]{40}", "", re.sub(r"Unresolved\w*Call_\d+", "Unresolved", symbol))


def functions(name, level="Minimal"):
    """{function: bytes of machine code}"""
    r = collections.Counter()
    for line in subprocess.run(["llvm-nm", "-S", "--defined-only", folder(name, level) + "/app"], check=True, capture_output=True, text=True).stdout.splitlines():
        p = line.split()
        if len(p) == 4 and p[2] in "tTwW":
            r[plain(p[3])] += int(p[1], 16)
    return r


def objects(name, level="Minimal"):
    """The machine code of our own C# before the linker, its exception tables, and how many addresses the linker fills in."""
    code, tables, addresses = b"", b"", 0
    for o in sorted(glob.glob(folder(name, level) + "/obj/generated/WasmCore*.o")):
        data = open(o, "rb").read()
        sections = subprocess.run(["llvm-readelf", "-SW", o], check=True, capture_output=True, text=True).stdout
        for m in re.finditer(r"\]\s+(\S+)\s+(PROGBITS|RELA)\s+\S+\s+([0-9a-f]+)\s+([0-9a-f]+)\s+[0-9a-f]+\s+(\S*)", sections):
            title, at, size = m[1], int(m[3], 16), int(m[4], 16)
            if m[2] == "RELA":
                addresses += size // 24 if "il2cpp" in title or ".text" in title else 0
            elif "X" in m[5]:
                code += data[at:at + size]
            elif "gcc_except" in title:
                tables += data[at:at + size]
    return code, tables, addresses
