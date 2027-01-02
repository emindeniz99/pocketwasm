#!/usr/bin/env python3
"""phones.py [WORD...]: the trial on all that is here, with one command: each line of Unity that is installed on this Mac, and each of them on the Android phone at the cable, the iPad or iPhone, and a simulator. It asks nothing while it runs. At the end stands one table: the version and the device, what was right and wrong, and the faults of known.txt that are there, and those that are news.

Words, in any order. Without one of a kind, all of it:
  look                            says what is here and what is missing and how to get it, and ends. All others say it first too
  dry                             prints what it would do, and does none of it
  known                           only the faults of others, in a small app: minutes for each build, and a minute for each device
  project build run table         only these steps
  android ios simulator           only these devices
  6000.3 7000.0 6000.7.1f1        only these lines or versions of Unity. Of a line the newest one that is here

  project   unity/Trial/make.sh, once for each state of the repository. It needs what ../../CONTRIBUTING.md names
  build     Unity's part, once for each version and kind of device, as long as the project stays the same
  run       run.sh on each device, one after the other, for Unity's own adb cuts the connection when it builds beside it
  table     of the reports that are there, also those of an earlier day with the same project

Ends with 1 when something is wrong, is news, or did not run. All of it lies in ~/wasm-trial/phones, or in the folder that PLACE names: some GB for each version and device. Nothing of it may go into git or to others.
DEVICES: parts of names or ids with a comma between, and only devices that have one of them: DEVICES="iPad,moto" leaves the iPhone of the house in peace. APP: the id of the app on an iPad or iPhone, when the team's account cannot take com.example.wasmtrial.
TEAM: the team that signs for an iPad or iPhone; without it, the one of the certificate "Apple Development" of this Mac. MINUTES: how long one run may take, 60 without it. UNITIES: a folder with versions of Unity, beside those of Unity Hub. PROJECT: a folder that make.sh wrote on another computer.
Tried without phones and without Unity: phones_test.py.
"""
import json
import os
from pathlib import Path
import re
import shlex
import shutil
import subprocess
import sys
import tempfile
import time

HERE = Path(__file__).resolve().parent
ROOT = HERE.parent.parent
# What the package is for: docs/decisions.md. Another line that is installed, such as a beta, runs too.
LINES = ["2021.3", "2022.3", "6000.0", "6000.3", "6000.6", "6000.7"]
STEPS, KINDS = ["project", "build", "run", "table"], ["android", "ios", "simulator"]
PLACE = Path(os.environ.get("PLACE", Path.home() / "wasm-trial/phones"))
missing = []


def says(*command, seconds=60):
    """What a program prints, or "" when it is not there or fails."""
    try:
        return subprocess.run(command, stdout=subprocess.PIPE, stderr=subprocess.DEVNULL, stdin=subprocess.DEVNULL, timeout=seconds, universal_newlines=True).stdout
    except (OSError, subprocess.TimeoutExpired):
        return ""


def number(version):
    """6000.7.1f1 as numbers that can be compared: a, b, f and p are in the order of the alphabet."""
    return [int(x) if x.isdigit() else ord(x) for x in re.findall(r"\d+|[abfp]", version)]


def line_of(version):
    return ".".join(version.split(".")[:2])


# ---- what is here


def unities():
    """The installed versions: {version: the folder of the editor}."""
    folders = [Path("/Applications/Unity/Hub/Editor")]
    try:
        other = json.loads((Path.home() / "Library/Application Support/UnityHub/secondaryInstallPath.json").read_text())
        folders += [Path(other)] if other else []
    except (OSError, ValueError, TypeError):
        pass
    if os.environ.get("UNITIES"):
        folders = [Path(os.environ["UNITIES"])]
    return {one.name: one for folder in folders if folder.is_dir() for one in folder.iterdir() if re.fullmatch(r"\d+\.\d+\.\d+[abfp]\d+", one.name) and program(one).exists()}


def program(editor):
    return editor / "Unity.app/Contents/MacOS/Unity"


def chosen(installed, words):
    """Of each line its newest version, or what the words name."""
    versions = [w for w in words if re.fullmatch(r"\d+\.\d+(\.\d+[abfp]\d+)?", w)]
    r = {}
    for version in sorted(installed, key=number):
        if not versions or version in versions or line_of(version) in versions:
            r[version if version in versions else line_of(version)] = version
    for w in versions:
        if w not in r:
            missing.append("Unity %s is not installed: %s" % (w, install(w if w.count(".") == 2 else newest(w))))
    for line in LINES:
        if not versions and line not in r:
            missing.append("no Unity of %s: %s" % (line, install(newest(line))))
    return sorted(set(r.values()), key=number)


def install(version):
    return "unity install %s -m android ios --cm" % (version or "VERSION")


def newest(line):
    """The newest version of a line in Unity's own list, which needs no key. None without a network."""
    text = says("curl", "-fsSm", "15", "https://services.api.unity.com/unity/editor/release/v1/releases?limit=1&order=RELEASE_DATE_DESC&version=" + line)
    try:
        return json.loads(text)["results"][0]["version"]
    except (ValueError, LookupError):
        return None


def phones(editors):
    """What is at the cable: a list of {kind, name, system, id}."""
    r = []
    for one in sorted(editors, key=lambda e: number(e.name), reverse=True):
        # Unity brings one, so nobody has to install it. The newest, for an older adb ends the server of a newer one, and with it each connection over the network.
        tools = one / "PlaybackEngines/AndroidPlayer/SDK/platform-tools"
        if not shutil.which("adb") and (tools / "adb").exists():
            os.environ["PATH"] += os.pathsep + str(tools)
    for row in says("adb", "devices").splitlines()[1:]:
        serial, _, state = row.partition("\t")
        if state == "device":
            ask = lambda what: says("adb", "-s", serial, "shell", "getprop", what).strip()
            r.append({"kind": "android", "name": ask("ro.product.model") or "Android", "system": "Android " + ask("ro.build.version.release"), "id": serial})
        elif state:
            missing.append("an Android phone says \"%s\": unlock it and allow USB debugging" % state.strip())
    with tempfile.TemporaryDirectory() as folder:
        file = Path(folder) / "devices.json"
        says("xcrun", "devicectl", "list", "devices", "--json-output", str(file))
        try:
            devices = json.loads(file.read_text())["result"]["devices"]
        except (OSError, ValueError, LookupError):
            devices = []
    for one in devices:
        hard, soft, link = one.get("hardwareProperties", {}), one.get("deviceProperties", {}), one.get("connectionProperties", {})
        # Xcode 27 lists the simulators here too, those of other projects with them.
        if hard.get("deviceType") not in ("iPhone", "iPad") or hard.get("reality") == "simulated" or link.get("pairingState") != "paired":
            continue
        if link.get("tunnelState") == "unavailable":
            missing.append("%s is known here and not at the cable, or locked" % hard.get("marketingName", "an iPhone or iPad"))
        elif soft.get("developerModeStatus", "enabled") != "enabled":
            missing.append("%s needs the developer mode: Settings > Privacy & Security" % hard.get("marketingName"))
        else:
            r.append({"kind": "ios", "name": hard.get("marketingName", hard["deviceType"]), "system": "iOS " + soft.get("osVersionNumber", ""), "id": hard["udid"]})
    return r


def simulator():
    """The simulator of this trial. Its own, so that it is in nobody's way. id None: it has to be made first."""
    try:
        all_ = json.loads(says("xcrun", "simctl", "list", "-j"))
    except ValueError:
        return None
    for runtime, devices in all_.get("devices", {}).items():
        for one in devices:
            if one["name"] == "wasm-trial" and one.get("isAvailable"):
                return {"kind": "simulator", "name": "Simulator", "system": runtime.rsplit(".", 1)[-1].replace("iOS-", "iOS ").replace("-", "."), "id": one["udid"]}
    runtimes = [r for r in all_.get("runtimes", []) if r.get("platform", "iOS") == "iOS" and r.get("isAvailable") and "iOS" in r["name"]]
    if not runtimes:
        return None
    last = max(runtimes, key=lambda r: [int(x) for x in re.findall(r"\d+", r["version"])])
    types = [t["identifier"] for t in last["supportedDeviceTypes"] if "iPhone" in t["name"]]
    return {"kind": "simulator", "name": "Simulator", "system": last["name"], "id": None, "make": [types[-1], last["identifier"]]}


def team():
    """Of the certificate with which Xcode signs for a phone."""
    if os.environ.get("TEAM"):
        return os.environ["TEAM"]
    certificate = says("security", "find-certificate", "-c", "Apple Development", "-p").strip()
    if not certificate:
        return None
    about = subprocess.run(["openssl", "x509", "-noout", "-subject"], input=certificate, stdout=subprocess.PIPE, stderr=subprocess.DEVNULL, universal_newlines=True).stdout
    found = re.search(r"OU ?= ?(\w{10})", about)
    return found and found[1]


def look(words):
    installed = unities()
    kinds = [k for k in KINDS if k in words] or KINDS
    versions = chosen(installed, words)
    devices = [d for d in phones(installed.values()) if d["kind"] in kinds]
    only = [w.strip().lower() for w in os.environ.get("DEVICES", "").split(",") if w.strip()]
    left = [d for d in devices if only and not any(w in (d["name"] + " " + d["id"]).lower() for w in only)]
    devices = [d for d in devices if d not in left]
    if "simulator" in kinds:
        one = simulator()
        devices += [one] if one else []
    for kind, how in (("android", "no Android phone: put it at the cable, and allow USB debugging in its developer options"), ("ios", "no iPad or iPhone: put it at the cable, unlock it and trust this Mac. Xcode has to know it"), ("simulator", "no simulator: Xcode, and in its settings below Components a platform iOS")):
        if kind in kinds and not any(d["kind"] == kind for d in devices):
            missing.append(how)
    signs = team() if any(d["kind"] == "ios" for d in devices) else ""
    if signs is None:
        missing.append("no team to sign for an iPad or iPhone: sign in to Xcode below Settings > Accounts, or name it with TEAM=")
        devices = [d for d in devices if d["kind"] != "ios"]
    pairs = []
    for version in versions:
        for device in devices:
            module = {"android": "AndroidPlayer"}.get(device["kind"], "iOSSupport")
            # Beside the app on a Mac.
            if not (installed[version] / "PlaybackEngines" / module).is_dir():
                text = "Unity %s has no module for %s: unity install-modules --editor-version %s -m %s --cm" % (version, "Android" if module == "AndroidPlayer" else "iOS", version, "android" if module == "AndroidPlayer" else "ios")
                missing.extend([text] if text not in missing else [])
            elif device["kind"] == "simulator" and number(version) < number("2022.3"):
                missing.append("Unity %s makes an app for Intel for the simulator, which a Mac with a chip of Apple does not run: a device alone can say it" % version)
            else:
                pairs.append((version, device))
    print("Unity:   " + (", ".join(versions) or "none"))
    for version in versions:
        last = newest(line_of(version))
        if last and number(last) > number(version):
            print("         %s is out: %s" % (last, install(last)))
    print("devices: " + (", ".join("%s (%s)" % (d["name"], d["system"]) for d in devices) or "none"))
    if left:
        print("         not these, for DEVICES names others: " + ", ".join(d["name"] for d in left))
    for one in missing:
        print("MISSING  " + one)
    if any("unity install" in one for one in missing) and not shutil.which("unity"):
        print("         unity is Unity's own program for that: brew install --cask unity-cli. Or the window of Unity Hub")
    return installed, pairs, signs


# ---- the steps


def run(command, env=None, dry=False, log=None):
    """True when it ends with 0. What it prints goes to the log, and its last line to the screen."""
    shown = " ".join("%s=%s" % (k, shlex.quote(v)) for k, v in (env or {}).items())
    shown = (shown + " " if shown else "") + " ".join(shlex.quote(str(c)) for c in command)
    if dry:
        print("  would do: " + shown)
        return True
    began = time.time()
    log.parent.mkdir(parents=True, exist_ok=True)
    with open(log, "w") as f:
        code = subprocess.run([str(c) for c in command], stdout=f, stderr=subprocess.STDOUT, stdin=subprocess.DEVNULL, env={**os.environ, **(env or {})}).returncode
    last = (log.read_text(errors="replace").strip().splitlines() or [""])[-1]
    print("  %s after %d minutes: %s%s" % ("done" if code == 0 else "ENDS WITH %d" % code, (time.time() - began) / 60, last[:200], "" if code == 0 else "\n  all of it: %s" % log), flush=True)
    return code == 0


def state(only):
    """What the project was made of."""
    commit = says("git", "-C", str(ROOT), "log", "-1", "--format=%H").strip()
    changes = says("git", "-C", str(ROOT), "diff", "HEAD") + says("git", "-C", str(ROOT), "status", "--porcelain")
    import zlib
    return ("%s %08x %s %s" % (commit, zlib.crc32(changes.encode()), only, os.environ.get("APP", ""))).strip()


def written(file, text=None):
    if text is not None:
        file.parent.mkdir(parents=True, exist_ok=True)
        file.write_text(text)
    return file.read_text() if file.exists() else ""


def folder_of(version, kind):
    return PLACE / ("%s-%s" % (version, kind))


def report_of(version, device):
    return PLACE / "reports" / ("%s on %s %s" % (version, device["name"], device["system"])).replace("/", "-")


def table(pairs, now):
    """One row for each version and device, and below it each line that is news or wrong."""
    rows, details, bad = [], [], False
    for version, device in pairs:
        report = report_of(version, device)
        title = "%s, %s (%s)" % (version, device["name"], device["system"])
        text = written(report / "report.txt")
        end = re.search(r"^END: (\d+) parts right, (\d+) wrong", text, re.M)
        if not end or written(report / "made-of") != now:
            why = written(report / "why.txt").strip() or ("its report is of an older project" if text and end else "it did not run")
            rows.append([version, device["name"], device["system"], "-", "-", "-", why])
            bad = True
            continue
        wrong = re.findall(r"^-- (\S+): WRONG", text, re.M)
        # A part that ended the app has no such line.
        wrong += [name for name in re.findall(r"^== (\S+)$", text, re.M) if not re.search(r"^-- %s: " % re.escape(name), text, re.M)]
        faults = re.findall(r"^(?:WRONG )?fault (\S+): (there|gone)(, NEWS)?", text, re.M)
        news = ["%s %s" % (name, "came" if what == "there" else "is gone") for name, what, isNew in faults if isNew]
        there = [name for name, what, _ in faults if what == "there"]
        rows.append([version, device["name"], device["system"], end[1], end[2] + (": " + ", ".join(wrong) if wrong else ""), ("%d: %s" % (len(there), ", ".join(there))) if faults else "not looked for", ", ".join(news) or "none"])
        lines = re.findall(r"^WRONG .*(?:\n  .*)*", text, re.M)
        details += ["", title] + ["  " + one.replace("\n", "\n  ")[:600] for one in lines] if lines else []
        bad |= end[2] != "0"
    print("\n| Unity | Device | System | Right | Wrong | Faults of others that are there | News |\n|---|---|---|---:|---|---|---|")
    for row in rows:
        print("| %s |" % " | ".join(row))
    print("\n".join(details))
    if any(row[-1] not in ("none", "-") and row[3] != "-" for row in rows):
        print("\nNews belongs into unity/Trial/known.txt: its first lines say how.")
    return bad


def main():
    words = sys.argv[1:]
    known = STEPS + KINDS + ["look", "dry", "known"]
    if any(w in ("-h", "-help", "--help", "help") for w in words) or any(w not in known and not re.fullmatch(r"\d+\.\d+(\.\d+[abfp]\d+)?", w) for w in words):
        print(__doc__)
        sys.exit(0 if words[0].strip("-") in ("h", "help") else 2)
    installed, pairs, signs = look(words)
    if "look" in words:
        sys.exit(0)
    steps, dry, only = [s for s in STEPS if s in words] or STEPS, "dry" in words, "known-faults" if "known" in words else ""
    now = state(only) if not os.environ.get("PROJECT") else "made elsewhere " + written(Path(os.environ["PROJECT"]) / "Assets/Trial/defines.txt") + str(os.path.getmtime(os.environ["PROJECT"]))
    builds = sorted({(version, device["kind"]) for version, device in pairs}, key=lambda b: (number(b[0]), b[1]))
    print("%d builds and %d runs" % (len(builds), len(pairs)), flush=True)
    project = Path(os.environ.get("PROJECT", PLACE / "project"))

    if "project" in steps and not os.environ.get("PROJECT") and pairs:
        print("\nproject" + (": it is there" if written(PLACE / "project-of") == now else ""), flush=True)
        if written(PLACE / "project-of") != now:
            if not dry:
                shutil.rmtree(project, ignore_errors=True)
                PLACE.mkdir(parents=True, exist_ok=True)
            if not run([HERE / "make.sh", project], {"ONLY": only, "TINY": "1" if only else ""}, dry, PLACE / "project.log"):
                sys.exit("without a project nothing runs. Without these tools, make it on another computer, and name its folder with PROJECT=")
            if not dry:
                written(PLACE / "project-of", now)

    failed = {}
    for version, kind in builds if "build" in steps else []:
        to = folder_of(version, kind)
        isThere = written(to / "made-of") == now
        print("\nbuild %s for %s" % (version, kind) + (": it is there" if isThere else ""), flush=True)
        if isThere:
            continue
        # Its folder Library stays, so the next build is a short one.
        ok = run(["rsync", "-a", "--delete", "--exclude=/Library", "--exclude=/ProjectSettings/ProjectVersion.txt", str(project) + "/", str(to) + "/"], dry=dry, log=PLACE / "copy.log")
        ok = ok and run([HERE / "run.sh", kind, to, PLACE / "builds" / to.name], {"UNITY": str(program(installed[version])), "ONLY_BUILD": "1"}, dry, PLACE / "builds" / (to.name + ".log"))
        if not ok:
            failed[version, kind] = "Unity did not build it: builds/%s" % to.name
        elif not dry:
            written(to / "made-of", now)

    for version, device in pairs if "run" in steps else []:
        report, folder = report_of(version, device), folder_of(version, device["kind"])
        print("\nrun %s on %s" % (version, device["name"]), flush=True)
        if not dry:
            shutil.rmtree(report, ignore_errors=True)
            report.mkdir(parents=True)
            written(report / "made-of", now)
        why = failed.get((version, device["kind"])) or ("" if dry or written(folder / "made-of") == now else "there is no build of this project")
        if not why and device["kind"] == "simulator":
            if device["id"] is None:
                if dry:
                    run(["xcrun", "simctl", "create", "wasm-trial", *device["make"]], dry=True)
                device["id"] = "NEW" if dry else says("xcrun", "simctl", "create", "wasm-trial", *device["make"]).strip()
            run(["xcrun", "simctl", "bootstatus", device["id"], "-b"], dry=dry, log=report / "boot.log")
        if not why:
            env = {"SERIAL": device["id"]} if device["kind"] == "android" else {"DEVICE": device["id"], **({"TEAM": signs} if device["kind"] == "ios" else {})}
            if not run([HERE / "run.sh", device["kind"], folder, report], env, dry, report / "run.log") and not re.search(r"^END: ", written(report / "report.txt"), re.M):
                why = (written(report / "run.log").strip().splitlines() or ["it did not run"])[-1][:400]
        if why:
            print("  not run: " + why)
            written(report / "why.txt", why) if not dry else None

    if "table" in steps and not dry:
        sys.exit(1 if table(pairs, now) or not pairs else 0)
    sys.exit(1 if failed or not pairs else 0)


main()
