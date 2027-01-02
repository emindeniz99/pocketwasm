# files.py WORK CACHE MODULES PROJECT COMMIT TO, or files.py later SERVER WORK COMMIT TO, for make.sh, or files.py faults WORK COMMIT TO, for test.sh: only what the part known-faults reads: all files that the tests of the app read, in one: a line "LENGTH NAME" and the bytes, for each. Also what the events begin with.
import json, os, re, subprocess, sys

*_, commit, to = sys.argv[1:]
pack = open(to + "/Assets/StreamingAssets/trial.pack", "wb")
count = 0


def add(name, data):
    global count
    if isinstance(data, str):
        data = data.encode()
    pack.write(b"%d %s\n" % (len(data), name.encode()) + data)
    count += 1


def read(path):
    with open(path, "rb") as f:
        return f.read()


def folder(path, name):
    for at, _, files in os.walk(path, followlinks=True):
        for f in sorted(files):
            add(name + "/" + os.path.relpath(at + "/" + f, path), read(at + "/" + f))


def faults(work):
    add("faults/known.txt", read(os.environ.get("KNOWN") or os.path.dirname(os.path.abspath(__file__)) + "/known.txt"))
    for one in ("aes.pfx", "3des.pfx"):
        add("faults/" + one, read(work + "/" + one))


if sys.argv[1] in ("later", "faults"):
    if sys.argv[1] == "later":
        folder(sys.argv[2], "later")
    faults(sys.argv[-3])
    add("about.txt", "engine " + commit + ", with Tiny")
    add("only.txt", "known-faults" if sys.argv[1] == "faults" else os.environ.get("ONLY", ""))
    sys.exit()
work, cache, modules, project = sys.argv[1:5]


def small(path):
    # Debug information is most of these programs.
    return subprocess.run(["wasm-tools", "strip", "-a", path], check=True, stdout=subprocess.PIPE).stdout


def arguments(test):
    return open(work + "/" + test).read().split()


test = project + "/test/"
# The official tests, with those of the proposals beside them under names of their own. make.sh turns the same modules into C#.
os.mkdir(work + "/compile")
for version, front in (("3.0", ""), ("wide-arithmetic", "wide-arithmetic_"), ("custom-page-sizes", "pages_"), ("compact-import-section", "compact-imports_")):
    tests = cache + "/tests-" + version
    for f in sorted(os.listdir(tests)):
        if not f.endswith(".txt"):
            continue
        add("spec/tests-3.0/" + front + f, read(tests + "/" + f))
        if os.path.isdir(tests + "/" + f[:-4]):
            folder(tests + "/" + f[:-4], "spec/tests-3.0/" + front + f[:-4])
            os.symlink(tests + "/" + f[:-4], work + "/compile/" + front + f[:-4])
os.mkdir(work + "/compile/trial-stack")
with open(work + "/compile/trial-stack/stack.wasm", "wb") as f:
    f.write(read(work + "/stack.wasm"))
add("spec/known.txt", read(test + "Spec/known.txt"))

components = open(work + "/Components").read().split()[-1]
folder(components, "components")
folder(components + "-own", "components-own")
add("components-known.txt", read(test + "Components/known.txt"))


def programs(name, tests):
    # A line of list.txt: the program, the folder that it begins with, and more. That folder can be anywhere.
    lines, starts = [], {}
    for line in open(tests + "/list.txt"):
        p = line.rstrip("\n").split("\t")
        if p[1]:
            start = os.path.join(tests, p[1])
            if start not in starts:
                starts[start] = "start%d/%s" % (len(starts), os.path.basename(start.rstrip("/")))
                folder(start, name + "/" + starts[start])
            p[1] = starts[start]
        lines.append("\t".join(p) + "\n")
        add(name + "/" + p[0], small(tests + "/" + p[0]))
    add(name + "/list.txt", "".join(lines))


a = arguments("Wasi")
programs("wasi", a[0])
add("plugins/wasi.wasm", read(a[1]))
add("plugins/files.wasm", read(a[3]))
add("plugins/files.cut", read(a[3][:-5] + ".cut"))
add("wasi-known.txt", read(test + "Wasi/known.txt"))
a = arguments("ComponentPrograms")
programs("programs", a[0])
for one, path in zip(("wasi2", "wasi3", "tests"), a[1:]):
    add("plugins/" + one + ".wasm", read(path))
add("programs-known.txt", read(test + "ComponentPrograms/known.txt"))
(a,) = arguments("Sockets")
add("sockets/door.wasm", read(a + "/door.wasm"))
add("sockets/talks.wasm", small(a + "/talks.wasm"))
add("sockets/talks.txt", read(test + "Sockets/programs/talks.txt"))
add("plugins/sockets3.wasm", read(a + "/sockets3.wasm"))
(a,) = arguments("WasiHttp")
for one in ("http-fields", "http-request", "http-response", "asks2", "asks3", "pieces2", "pieces3"):
    add("http/" + one + ".wasm", small(a + "/" + one + ".wasm"))
for one in ("wasi2http", "http3"):
    add("plugins/" + one + ".wasm", read(a + "/" + one + ".wasm"))
add("http/nothing.txt", "")
(a,) = arguments("ComponentConverter")
add("plugins/join.wasm", read(a + "/join.wasm"))
folder(a + "/values", "converter/values")
for one in ("shop-component", "go", "c"):
    if os.path.exists(a + "/" + one + ".wasm"):
        add("converter/" + one + ".wasm", small(a + "/" + one + ".wasm"))
add("http/late.wasm", read(work + "/late.wasm"))
for one in ("asks", "pieces"):
    add("http/" + one + ".txt", read(test + "WasiHttp/programs/rust/" + one + ".txt"))
a = arguments("WasiMore")
for one, path in zip(("keeps.wasm", "keeps.txt", "limits.wasm", "limits.txt", "hoards.wasm"), a[1:]):
    add("more/" + one, read(path))
folder(a[6], "more/lies")
folder(arguments("Use")[0], "use")

for one in ("plain", "quickjs-alone", "jz-fib", "jz-loop", "jz-objects", "jz-text", "jz-event"):
    if os.path.exists(modules + "/" + one + ".wasm"):
        add("speed/" + one + ".wasm", read(modules + "/" + one + ".wasm"))
add("speed/games.js", read(project + "/bench/programs/games.js"))
add("speed/stack.wasm", read(work + "/stack.wasm"))
engines = project + "/docs/research/scripts/engines/"
for one in ("quickjs", "lua"):
    add("engines/" + one + ".wasm", read(work + "/guests-" + one + ".wasm"))
if os.path.exists(work + "/python/python.wasm"):
    add("engines/python.wasm", read(work + "/python/python.wasm"))
add("engines/games.js", b"const GAMES = " + read(project + "/bench/programs/games.js") + read(engines + "driver.js"))
for one in ("games.lua", "games.py"):
    add("engines/" + one, read(engines + one))
add("starts/quickjs-alone.wasm", read(modules + "/quickjs-alone.wasm"))
add("starts/hunt.wasm", read(to + "/Assets/Resources/trial/hunt.wasm"))
faults(work)
add("about.txt", "engine " + commit)
add("only.txt", os.environ.get("ONLY", ""))

# What the panel writes beside a module, with the settings that each event begins with.
templates = project + "/samples/scripts/templates/"
for event in ("offer", "daily", "wheel", "questions", "hunt"):
    schema = json.load(open(templates + event + ".schema.json", encoding="utf-8"))
    if event == "hunt":
        add("starts/hunt.json", json.dumps({k: v["default"] for k, v in schema["properties"].items()}, ensure_ascii=False))
    imports = re.search(r"import \{([^}]*)\} from \"game\"", open(templates + event + ".ts", encoding="utf-8").read())[1]
    about = {
        "name": event,
        "begins": "",
        "ends": "",
        "start": json.dumps({k: v["default"] for k, v in schema["properties"].items()}, ensure_ascii=False),
        "startIs": "json",
        "functions": [f.strip() for f in imports.split(",") if not f.strip().startswith("type ")],
    }
    with open(to + "/Assets/Resources/trial/" + event + "-about.json", "w", encoding="utf-8") as f:
        json.dump(about, f, ensure_ascii=False, separators=(",", ":"))
pack.close()
