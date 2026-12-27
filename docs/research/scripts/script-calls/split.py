# split.py WITHOUT WITH [more]: two folders that il2cpp of bench/common.sh made with KEEP=1, a game without scripts and the same with them. Where the machine code between them belongs, by what it is for, and the growth of each section of the metadata, raw and zipped.
# The zipped size of a whole program wavers by about 1 KB, because all code behind a change moves: judge a change below that by the raw bytes.
import collections, os, re, struct, subprocess, sys, zlib

PARTS = [  # the first that fits; a star: the game of parts.sh never calls it
    ("answers that come later", r"Await|Packed_Later|GuestHost_(Wait|Update|Remove|Leave|Add|Tasks|get_Tasks|set_Tasks|ForgetTasks|get_IsWaiting|get_Questions)|Waiting|Store_get_Is"),
    ("the code of the class with ten members", r"^Game_|<>c__DisplayClass\d+_\d_<global|_IGuest_Call|U3CU3Ec_|GuestLists"),
    ("records, enums and names*", r"GuestEnum|Packed_(Case|GiveCase|Key|Place|Fields|GiveFields|Record|Skip)$"),
    ("objects as handles", r"GuestHost_(Keep|Find|Drop|Full|get_)|ScriptHost_(Send|Drop|NumberOf|Full|get_Places)|Same|Packed_(Object|NotA|Discard)"),
    ("errors and a script that was stopped", r"Packed_(Wrong|Where|Part|Fail|Broken|IsWrong)|WrongValue|ScriptError|GuestFailed|ScriptHost_(Error|Stopped|Ready|Broke|Break|Tell|Rested|Free|get_CanGoBack|Line|add_|remove_)"),
    ("the start", r"ScriptHost_(Give|Know|Beginning|First|Use|Take|AddTo|U3CAddTo|_ctor|__ctor|\.ctor|ctor)|GuestType|GuestHost__ctor"),
    ("values of any kind, for Run and Call", r"Packed_(GiveAny|Any|Status|Number)|FinallyHelper.*GiveAny"),
    ("values, one by one", r"Packed_"),
    ("a call in either direction", r"ScriptHost_"),
]

def symbols(folder):
    r = collections.Counter()
    for line in subprocess.run(["llvm-nm", "-S", "--defined-only", folder + "/app"], capture_output=True, text=True).stdout.split("\n"):
        w = line.split()
        if len(w) >= 4 and w[2] in "tTwWrRdDbB":
            r[w[2].lower(), re.sub(r"_m[0-9A-F]{40}.*", "", " ".join(w[3:]))] += int(w[1], 16)
    return r

def metadata(folder):
    b = open(next(os.path.join(at, f) for at, _, files in os.walk(folder + "/Data") for f in files if f == "global-metadata.dat"), "rb").read()
    names = "texts: places|texts|names|events|properties|methods|defaults of parameters|defaults of fields|values of constants|marshaled|parameters|fields|generic parameters|constraints|generic types|nested types|interfaces|virtual methods|places of interfaces|types|images|assemblies|field references|references|attributes|places of attributes".split("|")
    at = struct.unpack_from("<%di" % (2 * len(names)), b, 8)
    return {n: b[at[2 * i]:at[2 * i] + at[2 * i + 1]] for i, n in enumerate(names)}

a, b = symbols(sys.argv[1]), symbols(sys.argv[2])
size, most = collections.Counter(), collections.defaultdict(list)
for k in set(a) | set(b):
    more = b[k] - a[k]
    if more:
        part = next((name for name, what in PARTS if re.search(what, k[1])), "tables of il2cpp and code of .NET") if k[0] in "tw" else "tables of il2cpp and code of .NET"
        if k[0] != "b": size[part] += more; most[part].append((more, k[1]))
print("| Machine code | raw bytes |\n|---|---:|")
for name, n in size.most_common(): print("| %s | %s |" % (name, format(n, ",")))
print("| together | %s |" % format(sum(size.values()), ","))
if len(sys.argv) > 3:
    for name in size: print(name, sorted(most[name], reverse=True)[:12])
a, b = metadata(sys.argv[1]), metadata(sys.argv[2])
rows = sorted(((len(b[n]) - len(a[n]), len(zlib.compress(b[n], 9)) - len(zlib.compress(a[n], 9)), n) for n in a), reverse=True)
print("\n| Metadata | raw bytes | zipped |\n|---|---:|---:|")
for raw, packed, n in rows:
    if raw > 200: print("| %s | %s | %s |" % (n, format(raw, ","), format(packed, ",")))
print("| together | %s | %s |" % tuple(format(sum(r[i] for r in rows), ",") for i in (0, 1)))
