#!/usr/bin/env python3
"""pages.py [WORD]: runs what the pages show, as somebody who copies it. Exit 1 when a page is wrong. WORD: only one walk: readme, net, text, sockets, rust, components, lower, unity or scripts. Two minutes. own: only the page that writes a component in four languages, with all of them.

How a page says what to do with a block:
  ```rust hello/plugin.rs   a file, written into the folder of the page
  ```sh run                 runs in that folder, with WASM for this project. The ```text block behind it is what comes out last
  ```sh run server          runs on beside the others until the page ends
  ```sh run client          waits until the server answers
  ```sh run big             needs tools of some 1.5 GB: only "pages.py own" runs it, with the tools of test/Published/made
  ```csharp                 a piece of code: Cases.cs has "//@ PAGE: its beginning" where it stands, and compiles it, or plays it
All others are in not-run.txt, with a reason. A block that is in none of these is a mistake, and so is a line there that fits no block.
"""
import json
import os
import re
import shutil
import signal
import subprocess
import sys
import tempfile
import time

import project

here = os.path.dirname(os.path.abspath(__file__))
root = os.path.dirname(os.path.dirname(here))
os.chdir(root)
# Who copies a line of a page has no such folder: test/check.sh.
os.environ.pop("WASM_OBJ", None)
cache = os.environ.get("TESTS", os.path.expanduser("~/.cache/pocketwasm-tests"))
os.makedirs(cache, exist_ok=True)
out = tempfile.mkdtemp(prefix="pages.", dir=cache)
only = sys.argv[1] if len(sys.argv) > 1 else ""
good, bad = [], []


def tell(what, problem=None):
    (good if problem is None else bad).append(what)
    if problem is not None:
        print(f"WRONG {what}: {problem}")


def blocks(page):
    """(line, language, words, text) of each block. The text has no indent of a list."""
    all, now = [], None
    for number, line in enumerate(open(page, encoding="utf-8").read().split("\n"), 1):
        fence = re.match(r"^( *)```(.*)$", line)
        if fence and now is None:
            words = fence[2].split()
            now = (number, words[0] if words else "", words[1:], [], len(fence[1]))
        elif fence:
            all.append((now[0], now[1], now[2], "\n".join(now[3]) + "\n"))
            now = None
        elif now is not None:
            now[3].append(line[now[4]:])
    return all


pages = subprocess.run(
    ["git", "ls-files", "--cached", "--others", "--exclude-standard", "README.md", "docs/*.md", "unity/*.md", "plugins/*README.md", "tools/*README.md", "tools/scripts/docs/*.md", "samples/*.md", ":!docs/research", ":!tools/scripts/docs/research", ":!tools/scripts/test"],
    check=True, capture_output=True, text=True).stdout.split()
found = {page: blocks(page) for page in sorted(pages)}
taken = set()


def sample(page, start):
    fits = [b for b in found.get(page, []) if start in b[3]]
    if len(fits) != 1:
        tell(f"{page}: {start}", f"{len(fits)} blocks have this")
        return ""
    taken.add((page, fits[0][0]))
    return fits[0][3]


def run(command, **more):
    return subprocess.run(command, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True, env={**os.environ, "WASM": root, "DOTNET_NOLOGO": "1", "DOTNET_CLI_TELEMETRY_OPTOUT": "1"}, **more)


def walk(page, folder):
    """Writes the files of a page and runs its commands, in their order."""
    all, server, said, now = found[page], None, [], folder
    for i, (line, language, words, text) in enumerate(all):
        if not words:
            continue
        taken.add((page, line))
        if words[1:] == ["big"] and only != "own":
            continue
        if words[0] != "run":
            place = os.path.join(folder, words[0])
            os.makedirs(os.path.dirname(place) or ".", exist_ok=True)
            open(place, "w", encoding="utf-8").write(text)
            continue
        if words[1:] == ["server"]:
            log = open(os.path.join(folder, "server.txt"), "w")
            server = subprocess.Popen(["bash", "-ec", text], cwd=now, stdout=log, stderr=log, env={**os.environ, "WASM": root}, start_new_session=True)
            continue
        until = time.time() + (120 if words[1:] == ["client"] else 0)
        while True:
            r = run(["bash", "-ec", f"trap 'pwd > {folder}/now.txt' EXIT\n" + (re.sub(r"^(curl .*)$", r"\1; echo", text, flags=re.M) if words[1:] else text)], cwd=now, timeout=600)
            if r.returncode == 0 or time.time() > until:
                break
            time.sleep(1)
        # The next command stands where this one ended.
        now = open(os.path.join(folder, "now.txt")).read().strip()
        want = next((b[3] for b in all[i + 1:i + 2] if b[1] == "text"), None)
        if want is not None:
            taken.add((page, all[i + 1][0]))
        if r.returncode:
            tell(f"{page}:{line}", f"ends with {r.returncode}: {r.stdout[-1500:]}")
        elif want is not None and not r.stdout.strip().endswith(want.strip()):
            tell(f"{page}:{line}", f"says {r.stdout[-500:]!r}, and the page {want!r}")
        else:
            tell(f"{page}:{line}")
        said.append(r.stdout)
    if server:
        os.killpg(server.pid, signal.SIGTERM)
        server.wait()
    return said


def place(name):
    folder = os.path.join(out, name)
    os.makedirs(folder)
    return folder


if not os.path.isdir("tools/scripts/node_modules/jz"):
    subprocess.run(["pnpm", "--dir", "tools/scripts", "install", "--frozen-lockfile"], check=True, stdout=subprocess.DEVNULL)
if only in "readme":
    folder = place("readme")
    # The clone that the page asks for is this project.
    os.symlink(root, os.path.join(folder, re.search(r"git clone \S+/(\S+)", sample("docs/README.md", "git clone"))[1]))
    # MSBuild takes the files of a build by the real path for old ones when it builds through the link, and deletes them.
    for one in ("bin", "obj"):
        shutil.rmtree(f"samples/try/{one}", ignore_errors=True)
    walk("docs/README.md", folder)
if only in "net":
    walk("docs/net.md", place("net"))
if only in "text":
    folder = place("text")
    walk("docs/scripts.md", folder)
    # These pages go on where that one ended.
    walk("docs/new-version.md", folder)
    walk("docs/several-players.md", folder)
if only in "sockets":
    walk("docs/sockets.md", place("sockets"))
if only in "rust":
    walk("docs/rust-plugin.md", place("rust"))
if only in "components":
    folder = place("components")
    walk("docs/write-component.md", folder)
    walk("docs/components.md", folder)
    # The plugin that reads news, with the crate of test/WasiHttp and against its server.
    news = os.path.join(folder, "news")
    shutil.copytree("test/WasiHttp/programs/rust", news, ignore=shutil.ignore_patterns("pieces.rs"))
    text = open(f"{news}/Cargo.toml").read()
    open(f"{news}/Cargo.toml", "w").write(re.sub(r"(?s)\[\[bin\]\].*?\n\n", "", text))
    open(f"{news}/src/main.rs", "w", encoding="utf-8").write(sample("docs/components.md", "use wstd::http::{Client"))
    open(f"{news}/want.txt", "w").write("Ada 340\nGrace 290\nAlan 15\n")
    for command in (["cargo", "build", "-q", "--release", "--locked", "--target", "wasm32-wasip2", "--manifest-path", f"{news}/Cargo.toml", "--target-dir", f"{news}/target"],
                    ["dotnet", "run", "--project", "test/WasiHttp", "-c", "Release", "--artifacts-path", f"{news}/dotnet", "--", "run", "real", f"{news}/target/wasm32-wasip2/release/asks.wasm", f"{news}/want.txt", "plugins/components/made/wasi2http.wasm"]):
        r = run(command)
        if r.returncode:
            break
    tell("docs/components.md: a plugin that reads news", None if r.returncode == 0 else r.stdout[-1500:])
    key = re.search(r"base64: (\S+)", "".join(walk("docs/publish-component.md", folder)))
    open(os.path.join(folder, "public.txt"), "w").write(key[1] if key else "")
if only == "own":
    tools = os.path.join(cache, "languages/tools")
    subprocess.run(["bash", "-euc", ". plugins/guests/tools.sh"], check=True)  # brings them
    subprocess.run(["test/Published/made/make.sh", os.path.join(out, "tools"), "c"], check=True, stdout=subprocess.DEVNULL)
    os.environ["PATH"] += ":" + os.path.join(tools, "wit-bindgen", sorted(os.listdir(os.path.join(tools, "wit-bindgen")))[-1])
    os.environ["WASI_SDK"] = os.path.join(tools, "wasi-sdk", sorted(os.listdir(os.path.join(tools, "wasi-sdk")))[-1])
    walk("docs/write-component.md", place("own"))
if only in "lower":
    walk("tools/lower/README.md", place("lower"))
if only in "unity":
    # The first page has the beginning of this one.
    lesson = open("unity/first-script.md", encoding="utf-8").read()
    for start in ('[Guest("shop")]', "shop.log("):
        others = [line for line in sample("README.md", start).split("\n") if line not in lesson]
        tell(f"README.md: {start}", f"unity/first-script.md has other lines: {others}" if others else None)
    folder = place("unity/MyGame")
    package = os.path.join(folder, "Packages/com.emindeniz99.pocketwasm")
    r = run(["node", "unity/stage.mjs", package])
    tell("unity/stage.mjs", None if r.returncode == 0 else r.stdout[-800:])
    os.makedirs(os.path.join(folder, "Assets"))
    said = [walk("unity/%s.md" % page, folder) for page in ("first-plugin", "server", "first-script", "settings")]
    key = re.search(r"base64: (\S+)", "".join(said[1]))
    open(os.path.join(folder, "key.txt"), "w").write(key[1] if key else "")
    # The same pages and the samples, each in a new project with the ticks that it names.
    for what, problem in project.play(folder):
        tell(what, problem)

if not only:
    unity = os.path.join(out, "unity/MyGame")
    # Cases.cs with the text of the pages in it. #line: an error names the line of the page.
    folder = place("cases")
    live = next(b for b in found["tools/scripts/docs/programmer.md"] if b[2] == ["LiveEvent.cs"])
    taken.add(("tools/scripts/docs/programmer.md", live[0]))
    open(os.path.join(folder, "LiveEvent.cs"), "w").write(live[3])
    lines = []
    for number, line in enumerate(open(os.path.join(here, "Cases.cs"), encoding="utf-8").read().split("\n"), 1):
        mark = re.match(r"^\s*//@ (\S+): (.*)$", line)
        if not mark:
            lines.append(line)
            continue
        text = sample(mark[1], mark[2])
        at = next((b[0] for b in found.get(mark[1], []) if b[3] == text), 0)
        # A file of its own begins with using, which has its place at the top of Cases.cs.
        lines += [f'#line {at + 1} "{root}/{mark[1]}"', re.sub(r"^using [\w.]+;$", "", text, flags=re.M), f'#line {number + 1} "{here}/Cases.cs"']
    open(os.path.join(folder, "Cases.cs"), "w").write("\n".join(lines))
    if os.path.exists(os.path.join(out, "components/shop.component.wasm")):
        shutil.copy(os.path.join(out, "components/shop.component.wasm"), os.path.join(folder, "shop.wasm"))
    if os.path.exists(os.path.join(out, "components/shop.wasm")):
        shutil.copy(os.path.join(out, "components/shop.wasm"), os.path.join(folder, "published.wasm"))
        shutil.copy(os.path.join(out, "components/public.txt"), folder)
    open(os.path.join(folder, "stacks.c"), "w", encoding="utf-8").write(sample("docs/stacks.md", "int stack_new("))
    for page, start, name in (("docs/script-host.md", "const functions = new Map<", "fire.ts"), ("docs/script-host.md", "local functions, last = {}, 0", "fire.lua"), ("docs/several-players.md", "const board:", "board.ts")):
        open(os.path.join(folder, name), "w", encoding="utf-8").write(sample(page, start))
        # As the pages say it: a server sends the script without its types.
        if name.endswith(".ts"):
            plain = subprocess.run(["node", "-p", "require('module').stripTypeScriptTypes(require('fs').readFileSync(process.argv[1], 'utf8'))", os.path.join(folder, name)], check=True, capture_output=True, text=True).stdout
            open(os.path.join(folder, name[:-2] + "js"), "w", encoding="utf-8").write(plain)
    shutil.copy("plugins/guests/engines/quickjs.wasm", folder)
    shutil.copy("plugins/files/files.wasm", folder)
    made = [
        ["rustc", "-C", "opt-level=s", "-C", "strip=symbols", "--target", "wasm32-wasip1", "-o", f"{folder}/scores.wasm", "samples/files/scores.rs"],
        ["plugins/wasi/build.sh", f"{folder}/wasi.wasm"],
        ["rustc", "-C", "opt-level=s", "-C", "strip=symbols", "--target", "wasm32-wasip1", "-o", f"{folder}/plain.wasm", "test/Pages/later.rs"],
        ["plugins/languages/alone/build.sh", f"{folder}/alone"],
        ["node", f"{folder}/alone/alone.mjs", f"{folder}/plain.wasm", f"{folder}/program.wasm"],
        ["node", "--no-warnings", "tools/scripts/build.mjs", "samples/scripts/offer.ts", "-o", f"{folder}/offer.wasm"],
        ["clang", "--target=wasm32", "-O1", "-ffreestanding", "-nostdlib", "-Wl,--no-entry", "test/Pages/plugin.c", "-o", f"{folder}/plugin.wasm"],
        ["clang", "--target=wasm32", "-O1", "-DLATER", "-ffreestanding", "-nostdlib", "-Wl,--no-entry", "test/Pages/plugin.c", "-o", f"{folder}/later.wasm"],
        ["clang", "--target=wasm32", "-O1", "-DGUEST", "-ffreestanding", "-nostdlib", "-Wl,--no-entry", "test/Pages/plugin.c", "-o", f"{folder}/guest.wasm"],
        ["dotnet", "build", "src/PocketWasm.Guests/Generator", "-c", "Release", "-v", "q", "-nologo", "-o", f"{folder}/generator"],
        ["plugins/guests/build.sh", "lua", f"{folder}/lua.wasm"],
        ["clang", "--target=wasm32", "-O1", "-nostdlib", "-Wl,--no-entry", f"{folder}/stacks.c", "-o", f"{folder}/stacks.wasm"],
        ["dotnet", "build", "tools/to-csharp", "-c", "Release", "-v", "q", "-nologo", "-o", f"{folder}/to-csharp"],
        ["dotnet", f"{folder}/to-csharp/to-csharp.dll", f"{folder}/plugin.wasm", f"{folder}/Quick.cs", "-class", "Quick"],
        ["dotnet", "build", "test/Pages/Pages.csproj", "-c", "Release", "-v", "q", "-nologo", "-clp:NoSummary", f"-p:Cases={folder}", f"-p:Walk={unity}", f"-p:BaseIntermediateOutputPath={folder}/obj/", "-o", f"{folder}/bin"],
    ]
    for command in made:
        r = run(command)
        if r.returncode:
            tell(" ".join(command)[:120], "\n".join(sorted(set(re.findall(r".*error.*", r.stdout)))[:20]) or r.stdout[-1500:])
            break
    else:
        r = run(["dotnet", f"{folder}/bin/pages.dll", folder, unity], cwd=folder, timeout=120)
        for line in r.stdout.split("\n"):
            if line.startswith("ok "):
                tell(line[3:])
            elif line:
                print(line)
        if r.returncode:
            tell("Cases.cs", f"ends with {r.returncode}")

# What an author writes in TypeScript.
if only in "scripts":
    folder = place("scripts")
    shutil.copy("samples/scripts/game.d.ts", folder)
    for page, start in [("tools/scripts/docs/programmer.md", 'import { askNow')]:
        open(os.path.join(folder, "event.ts"), "w").write(sample(page, start))
        json.dump({"game": {"saved": None, "giveReward": True, "askNow": 0}, "tests": [{"steps": [{"call": "start", "game": [["giveReward", "gift", [{"kind": "gem", "count": 5}]], ["save", "taken"]]}]}]}, open(os.path.join(folder, "event.test.json"), "w"))
        r = run(["node", "--no-warnings", "tools/scripts/check.mjs", os.path.join(folder, "event.ts")], timeout=300)
        tell(f"{page}: {start}", None if r.returncode == 0 else r.stdout[-800:])

if not only:
    # The rule in each language: the lines stand in a file that test/Rule plays.
    bare = lambda text: "\n".join(line.strip() for line in text.strip().split("\n"))
    rules = {name.split(".")[-1]: bare(open(f"site/src/rule/{name}", encoding="utf-8").read()) for name in os.listdir("site/src/rule")}
    for line, language, words, text in found["docs/languages.md"]:
        if not words and bare(text) in rules.get({"csharp": "cs", "rust": "rs", "kotlin": "kt"}.get(language, language), ""):
            taken.add(("docs/languages.md", line))
    reasons = {}
    for line in open(os.path.join(here, "not-run.txt"), encoding="utf-8"):
        if line.strip() and not line.startswith("#"):
            page, start, why = line.rstrip("\n").split(" | ")
            sample(page, start)
            reasons[page, start] = why
    for page, all in found.items():
        for line, language, words, text in all:
            if (page, line) not in taken:
                tell(f"{page}:{line}", f"nobody runs this ```{language}, and not-run.txt does not say why: {text.split(chr(10))[0]}")
    print(f"not run: {len(reasons)} blocks, test/Pages/not-run.txt says why")
    # The sentences that say how large something is: the same as docs/sizes.md, or listed in sizes.txt.
    r = run([sys.executable, "tools/sizes.py", "words", "check"])
    tell("the sizes in the pages", None if r.returncode == 0 else r.stdout)
print(f"pages: {len(good)} right, {len(bad)} wrong")
# 300 to 600 MB. When something is wrong they stay, to look at.
if not bad:
    shutil.rmtree(out)
sys.exit(1 if bad else 0)
