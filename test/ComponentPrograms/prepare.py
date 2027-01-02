#!/usr/bin/env python3
"""prepare.py: makes components of programs for WASI, and prints the folder with list.txt. For each program a line with tabs: its file, a folder that it wants a copy of, the number it ends with, what it prints, its arguments, its variables, what it reads, and perhaps what a client sends to the place that it prints, and what that client gets.
All after the number is Base64 of UTF-8, with a comma between two. The programs: the official tests of WASI preview 1 behind the official adapter, so they use WASI 0.2; the official tests of WASI 0.3,
and some of them without the lines about links; and those of the folder rust, when rustc has the targets
wasm32-wasip2 and wasm32-wasip3.
left-out.txt beside list.txt names the official tests of WASI 0.3 that are not in the list, each with the reason."""
import base64, concurrent.futures, fcntl, hashlib, io, json, os, re, shutil, subprocess, sys, tarfile, urllib.request
from pathlib import Path

ADAPTER = ("52.0.1", "143416c0aa4c5dd1cf3b896b9f3858208a7aa24628854959a845a14646a5d786")
# The branch of the official tests with the programs in it, by commit.
THREE = "3db7f5d1bf71ef31024aa153807e2f243b2e6d24"
here = Path(__file__).resolve().parent
cache = Path(os.environ.get("TESTS", Path.home() / ".cache/pocketwasm-tests"))
# The last number goes up with another choice of programs or another form of list.txt: several copies of this repository can have one cache.
out = cache / f"component-programs-{ADAPTER[0]}-{THREE[:8]}-2"
out.mkdir(parents=True, exist_ok=True)
# Two at the same time: the second one waits, and finds what the first one made.
lock = open(out / "lock", "w")
fcntl.flock(lock, fcntl.LOCK_EX)
run = lambda *a: subprocess.run([str(x) for x in a], check=True, stdout=subprocess.DEVNULL)
code = lambda texts: ",".join(base64.b64encode(t.encode()).decode() for t in texts)
lines, work = [], []

# ---- preview 1 behind the adapter
adapter = out / "wasi_snapshot_preview1.wasm"
if not adapter.exists():
    name = "wasi-preview1-component-adapter-provider"
    got = urllib.request.urlopen(f"https://static.crates.io/crates/{name}/{name}-{ADAPTER[0]}.crate").read()
    if hashlib.sha256(got).hexdigest() != ADAPTER[1]: raise SystemExit("the adapter is another file than the one that this script knows")
    adapter.write_bytes(tarfile.open(fileobj=io.BytesIO(got)).extractfile(f"{name}-{ADAPTER[0]}/artefacts/wasi_snapshot_preview1.command.wasm").read())
one = Path(subprocess.run([sys.executable, here.parent / "Wasi/prepare.py"], check=True, capture_output=True, text=True).stdout.strip())
for line in (one / "list.txt").read_text().splitlines():
    p = line.split("\t")
    to = out / ("1-" + p[0].replace("tests/", "").replace("/testsuite/wasm32-wasip1", "").replace("/", "-"))
    if not to.exists(): work.append(("wasm-tools", "component", "new", one / p[0], "--adapt", adapter, "-o", to))
    lines.append("\t".join([to.name, str(one / p[1]) if p[1] else "", *p[2:], ""]))

# ---- 0.3
git = out / "git"
if not (out / "three").exists():
    git.mkdir(exist_ok=True)
    run("git", "-C", git, "init", "-q")
    run("git", "-C", git, "fetch", "-q", "--depth", "1", "https://github.com/WebAssembly/wasi-testsuite.git", THREE)
    run("git", "-C", git, "checkout", "-q", "FETCH_HEAD")
    shutil.copytree(git / "tests/rust/testsuite/wasm32-wasip3", out / "three")
three = out / "three"
# Why a test of 0.3 is not in the list, by its whole name or the beginning of it. The first line that fits counts, so a new test has one too.
ELSEWHERE = "test/WasiHttp/run.sh runs it"
LEFT_OUT = [("http-fields.", ELSEWHERE), ("http-request.", ELSEWHERE), ("http-response.", ELSEWHERE),
            ("http-service.", "runs nowhere: it is a server, and nothing here calls one"), ("http", "runs nowhere: it is new, and nobody has looked at it")]
left = []
for wasm in sorted(three.glob("*.wasm")):
    why = next((why for start, why in LEFT_OUT if wasm.name.startswith(start)), None)
    if why:
        left.append(f"{wasm.name} {why}")
        continue
    said = json.loads(wasm.with_suffix(".json").read_text()) if wasm.with_suffix(".json").exists() else {}
    start, code_, reads, prints, talk = {}, 0, "", "", []
    for step in said.get("operations", []):
        if step["type"] == "run": start = step
        elif step["type"] == "wait": code_ = step.get("exit_code", 0)
        elif step["type"] == "write": reads += step["payload"]
        elif step["type"] == "read": prints += ("2:" if step["id"] == "stderr" else "") + step["payload"]
        elif step["type"] == "connect" and step["protocol_type"] == "tcp": talk = []
        elif step["type"] in ("send", "recv"): talk.append(step["payload"])
        else: raise SystemExit(f"{wasm}: a kind of test that this script does not know")
    folder = str(three / said["dirs"][0]) if said.get("dirs") else ""
    to = out / ("3-" + wasm.name)
    if not to.exists(): work.append((wasm, to))
    lines.append("\t".join([to.name, folder, str(code_), code([prints]), code([wasm.name] + start.get("args", [])), code([f"{k}={v}" for k, v in start.get("env", {}).items()]), code([reads]), code(talk)]))

# ---- the same tests without what they say about links, which are not there: built from their sources
def without(name, text):
    text = re.sub(r"(?m)^ *//.*\n", "", text)
    text = re.sub(r"(?m)^ *dir\.symlink_at\([^;]*;\n", "", text)
    text = re.sub(r"(?m)^ *assert[^;]*parent\.cleanup[^;]*;\n", "", text)
    text = re.sub(r"(?m)^.*\bln_s\b.*\n", "", text)
    text = re.sub(r"DirectoryEntry \{\s*type_: DescriptorType::SymbolicLink,[^}]*\},?", "", text)
    if "parent.cleanup" in text: raise SystemExit(f"{name}: something about links is left")
    return text
# A new name when this function changes.
crate = out / "nolinks-2"
NAMES = ["mkdir-rmdir", "open-errors", "read-directory", "rename", "stat", "unlink-errors"]
sdk = Path(subprocess.run(["rustc", "--print", "sysroot"], capture_output=True, text=True).stdout.strip() or "/none") if shutil.which("rustc") else Path("/none")
if not (sdk / "lib/rustlib/wasm32-wasip2").exists(): print("left out: the tests of 0.3 without links, because rustc or wasm32-wasip2 is not there", file=sys.stderr)
else:
    made = lambda name: crate / f"target/wasm32-wasip2/release/filesystem-{name}.wasm"
    if not all(made(name).exists() for name in NAMES):
        shutil.copytree(git / "tests/rust/wasm32-wasip3", crate, dirs_exist_ok=True)
        for old in (crate / "src/bin").glob("*.rs"):
            if old.stem.removeprefix("filesystem-") in NAMES: old.write_text(without(old.name, old.read_text()))
        run("cargo", "--config", "build.rustflags=[\"-Awarnings\"]", "build", "-q", "--release", "--locked", "--target", "wasm32-wasip2", "--manifest-path", crate / "Cargo.toml", *[x for name in NAMES for x in ("--bin", f"filesystem-{name}")])
    for name in NAMES:
        to = out / f"3-{crate.name}-{name}.wasm"
        if not to.exists(): work.append((made(name), to))
        lines.append("\t".join([to.name, str(three / "fs-tests.dir"), "0", "", code([to.name]), "", ""]))

def make(job):
    if len(job) > 2: return run(*job)
    # They were built for the last draft of 0.3.0, whose interfaces are those of 0.3.0.
    text = subprocess.run(["wasm-tools", "print", str(job[0])], check=True, capture_output=True).stdout
    subprocess.run(["wasm-tools", "parse", "-", "-o", str(job[1])], input=re.sub(rb"0\.3\.0-rc-2026-03-15", b"0.3.0", text), check=True)

with concurrent.futures.ThreadPoolExecutor(4) as pool: list(pool.map(make, work))

# ---- our own in Rust. Behind // in the first line: its arguments. The file .txt has what it prints and the number, as wasmtime said.
for source in sorted((here / "rust").glob("*.rs")):
    for target in ("wasm32-wasip2", "wasm32-wasip3"):
        if not (sdk / "lib/rustlib" / target).exists():
            print(f"left out: {source.name} for {target}, because rustc or the target is not there", file=sys.stderr)
            continue
        name = f"rust-{source.stem}-{target[-1]}-{hashlib.sha256(source.read_bytes()).hexdigest()[:8]}.wasm"
        if not (out / name).exists(): run("rustc", "--edition", "2021", "-O", "--target", target, source, "-o", out / name)
        want, number = source.with_suffix(".txt").read_text().rsplit("\n", 2)[:2]
        lines.append("\t".join([name, str(three / "fs-tests.dir"), number, code([want + "\n"]), code(["main", "one", "two"]), code(["FOO=bar"]), code(["what it reads\n"])]))
(out / "list.txt").write_text("\n".join(lines) + "\n")
(out / "left-out.txt").write_text("".join(line + "\n" for line in left))
print(out)
