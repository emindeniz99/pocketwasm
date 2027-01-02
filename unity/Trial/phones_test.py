#!/usr/bin/env python3
"""phones_test.py: phones.py and run.sh with a Mac, a Moto, an iPad, a simulator and five versions of Unity that are none: small programs in front of the path that answer as adb, xcrun, xcodebuild and Unity do. Ten seconds. What it cannot say is whether the real ones still answer so."""
import json
import os
from pathlib import Path
import re
import subprocess
import sys
import tempfile

HERE = Path(__file__).resolve().parent

# Each of these programs is this text. What the phones hold lies in FAKE, one folder for each.
FAKE = r'''#!/usr/bin/env python3
import json, os, re, shutil, sys
from pathlib import Path
fake, name, a = Path(os.environ["FAKE"]), Path(sys.argv[0]).name, sys.argv[1:]
with open(fake / "calls.txt", "a") as f: f.write(name + " " + " ".join(a) + "\n")
after = lambda word: a[a.index(word) + 1]

def report(version, where):
    lines = ["%s, Unity %s" % (where, version), "== spec", "-- spec: right, 1.0 s", "== known-faults"]
    wrong = 0
    if where == "moto" and version == "6000.3.31f1":
        lines += ["WRONG fault localhost: gone, NEWS: known.txt expects it here, \"Android\". 1 addresses", "fault round: there, as known. 1", "-- known-faults: WRONG, 2 s"]; wrong = 1
    else:
        lines += ["fault localhost: gone, as known. 1", "fault round: there, as known. 1", "-- known-faults: right, 2 s"]
    lines += ["by hand: no-scene", "known faults: 1 there, 1 gone, %d news" % wrong]
    if where == "ipad" and version == "6000.7.1f1":
        lines += ["== files", "WRONG the app ended in the middle of this part"]; wrong += 1
    return "\n".join(lines + ["END: %d parts right, %d wrong" % (2 - wrong % 2, wrong)]) + "\n"

def start(where):
    """The first start on the Moto ends in the middle, as the part files does."""
    at = fake / where / "trial"; at.mkdir(parents=True, exist_ok=True)
    starts = int((at / "starts").read_text()) + 1 if (at / "starts").exists() else 1
    (at / "starts").write_text(str(starts)); version = (fake / where / "version").read_text()
    (at / "report.txt").write_text(report(version, where)); (at / "alive.txt").write_text(str(starts))
    (at / "state.txt").write_text("build x\n" + ("begin files\n" if where == "moto" and starts == 1 else "end\n"))

def install(where, app):
    shutil.rmtree(fake / where, ignore_errors=True); (fake / where).mkdir(); app = Path(app)
    (fake / where / "version").write_text((app / "version" if app.is_dir() else app).read_text())

if name == "Unity":
    version = Path(sys.argv[0]).parts[-5]; project, log = Path(after("-projectPath")), Path(after("-logFile"))
    assert (project / "ProjectSettings/ProjectVersion.txt").read_text() == "m_EditorVersion: " + version + "\n"
    if version == "2022.3.62f3" and after("-buildTarget") == "Android":
        log.write_text("Assets/X.cs(1,1): error CS0103: no such name\n"); sys.exit(1)
    log.write_text("TRIAL BUILD Succeeded, 60 MB\n")
    if after("-executeMethod") == "TrialBuild.Android": (project / "trial.apk").write_text(version)
    else:
        to = project / {"TrialBuild.Ios": "trial-ios", "TrialBuild.Simulator": "trial-simulator"}[after("-executeMethod")]; (to / "Unity-iPhone.xcodeproj").mkdir(parents=True)
        (to / "version").write_text(version); (to / "Info.plist").write_text("UIApplicationSceneManifest" if version[0] == "6" else "")
elif name == "xcodebuild":
    assert "DEVELOPMENT_TEAM=ABCDE12345" in a or after("-sdk") == "iphonesimulator"
    app = Path(after("-derivedDataPath")) / "Build/Products" / ("Release-" + after("-sdk")) / "WasmTrial.app"; app.mkdir(parents=True, exist_ok=True)
    shutil.copy(Path(after("-project")).parent / "version", app)
elif name == "curl": print(json.dumps({"results": [{"version": {"6000.3": "6000.3.32f1", "2021.3": "2021.3.45f2"}.get(a[-1].rsplit("=", 1)[1], "6000.9.1f1")}]}))
elif name == "adb":
    if a == ["devices"]: print("List of devices attached\nSERIAL1\tdevice\nSERIAL2\tunauthorized\n")
    else:
        assert a[:2] == ["-s", "SERIAL1"]; a = a[2:]
        if a[:3] == ["shell", "getprop", "ro.product.model"]: print("moto g play")
        elif a[:2] == ["shell", "getprop"]: print("14")
        elif a[0] == "install": install("moto", a[-1])
        elif a[:3] == ["shell", "cmd", "package"]: print("x\ncom.example.wasmtrial/.Player")
        elif a[:3] == ["shell", "am", "start"]: start("moto")
        elif a[:2] == ["shell", "pidof"]: print("" if "begin" in (fake / "moto/trial/state.txt").read_text() else "77")
        elif a[:2] == ["shell", "cat"]: print((fake / "moto/trial" / Path(a[2]).name).read_text())
        elif a[:2] == ["shell", "ls"]: print("report.txt")
        elif a[0] == "pull": shutil.copy(fake / "moto/trial" / Path(a[1]).name, a[2])
elif name == "security": print("" if "NOBODY" in os.environ else "a certificate")
elif name == "openssl": print("subject=UID = X, CN = Apple Development, OU = ABCDE12345, O = Somebody")
elif name == "xcrun":
    if "--show-sdk-version" in a: print("27.2")
    elif a[:3] == ["devicectl", "list", "devices"]:
        one = lambda kind, name, udid, state, reality="physical": {"hardwareProperties": {"deviceType": kind, "marketingName": name, "udid": udid, "reality": reality}, "deviceProperties": {"osVersionNumber": "27.2.1"}, "connectionProperties": {"pairingState": "paired", "tunnelState": state}}
        Path(after("--json-output")).write_text(json.dumps({"result": {"devices": [one("iPad", "iPad Pro", "UDID1", "connected"), one("iPhone", "iPhone 14 Pro", "UDID2", "unavailable"), one("appleWatch", "Watch", "UDID3", "connected"), one("iPhone", "iPhone of another project", "SIM9", "disconnected", "simulated")]}}))
    elif a[:3] == ["devicectl", "device", "install"]: install("ipad", a[-1])
    elif a[:3] == ["devicectl", "device", "process"]: start("ipad")
    elif a[:3] == ["devicectl", "device", "copy"]:
        try: shutil.copy(fake / "ipad" / after("--source").split("/", 1)[1], after("--destination"))
        except FileNotFoundError: sys.exit(1)
    elif a[:2] == ["simctl", "list"]:
        made = (fake / "made").exists()
        print(json.dumps({"devices": {"com.apple.CoreSimulator.SimRuntime.iOS-27-2": [{"name": "wasm-trial", "udid": "SIM1", "isAvailable": True}] if made else []},
            "runtimes": [{"name": "iOS " + v, "version": v, "identifier": "runtime-" + v, "isAvailable": True, "supportedDeviceTypes": [{"name": "iPhone 17", "identifier": "iPhone-17"}, {"name": "iPad", "identifier": "iPad"}]} for v in ("27.2", "26.10")]}))
    elif a[:2] == ["simctl", "create"]: assert a[2:] == ["wasm-trial", "iPhone-17", "runtime-27.2"]; (fake / "made").touch(); print("SIM1")
    elif a[:2] == ["simctl", "install"]: install("simulator", a[-1])
    elif a[:2] == ["simctl", "launch"]: start("simulator")
    elif a[:2] == ["simctl", "get_app_container"]: (fake / "simulator/Documents").mkdir(exist_ok=True); (fake / "simulator/Documents/trial").exists() or (fake / "simulator/Documents/trial").symlink_to(fake / "simulator/trial"); print(fake / "simulator")
'''

bad = 0


def check(what, isRight, came=""):
    global bad
    print(("right: " if isRight else "WRONG: ") + what + ("" if isRight else "\n" + came))
    bad |= not isRight


with tempfile.TemporaryDirectory() as folder:
    out = Path(folder)
    (out / "bin").mkdir()
    (out / "fake").mkdir()
    for name in ("adb", "xcrun", "xcodebuild", "curl", "security", "openssl"):
        (out / "bin" / name).write_text(FAKE)
        (out / "bin" / name).chmod(0o755)
    for version, modules in (("2021.3.45f2", "AndroidPlayer iOSSupport"), ("2022.3.62f3", "AndroidPlayer iOSSupport"), ("6000.3.9f1", "AndroidPlayer"), ("6000.3.31f1", "AndroidPlayer iOSSupport"), ("6000.7.1f1", "iOSSupport")):
        unity = out / "unities" / version / "Unity.app/Contents/MacOS/Unity"
        unity.parent.mkdir(parents=True)
        unity.write_text(FAKE)
        unity.chmod(0o755)
        for module in modules.split():
            (out / "unities" / version / "PlaybackEngines" / module).mkdir(parents=True)
    project = out / "project"
    (project / "Assets/Trial").mkdir(parents=True)
    (project / "Assets/Trial/defines.txt").write_text("WASM_TRIAL")
    env = {**os.environ, "PATH": str(out / "bin") + os.pathsep + os.environ["PATH"], "FAKE": str(out / "fake"), "UNITIES": str(out / "unities"), "PLACE": str(out / "place"), "PAUSE": "0", "PROJECT": str(project)}
    env.pop("TEAM", None)

    def phones(*words, **more):
        r = subprocess.run([sys.executable, str(HERE / "phones.py"), *words], env={k: v for k, v in {**env, **more}.items() if v is not None}, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, universal_newlines=True, timeout=120)
        return r.returncode, r.stdout

    calls = lambda: (out / "fake/calls.txt").read_text() if (out / "fake/calls.txt").exists() else ""

    code, said = phones("look")
    check("look names the newest of each line", "Unity:   2021.3.45f2, 2022.3.62f3, 6000.3.31f1, 6000.7.1f1" in said, said)
    check("and the devices", "devices: moto g play (Android 14), iPad Pro (iOS 27.2.1), Simulator (iOS 27.2)" in said, said)
    for what, text in (("a newer version", "6000.3.32f1 is out: unity install 6000.3.32f1"), ("a line without Unity", "MISSING  no Unity of 6000.0: "), ("a phone that is locked", 'an Android phone says "unauthorized"'), ("a phone that is not here", "iPhone 14 Pro is known here and not at the cable"), ("a module", "Unity 6000.7.1f1 has no module for Android: unity install-modules --editor-version 6000.7.1f1 -m android"), ("the simulator of an old line", "Unity 2021.3.45f2 makes an app for Intel")):
        check("look says " + what, text in said, said)
    check("but no simulator of somebody else", "another project" not in said, said)
    code, said = phones("look", DEVICES="ipad, sim1")
    check("DEVICES chooses", "devices: iPad Pro (iOS 27.2.1), Simulator (iOS 27.2)\n         not these, for DEVICES names others: moto g play" in said, said)
    check("look does nothing", code == 0 and "Unity -batchmode" not in calls() and "create" not in calls())

    code, said = phones("dry", PROJECT=None)
    check("dry says the project", re.search(r"would do: ONLY='' TINY='' \S*/make.sh \S*/place/project", said), said)
    check("each build", len(re.findall(r"would do: UNITY=\S+ ONLY_BUILD=1 \S*/run.sh (android|ios|simulator) ", said)) == 10, said)
    check("and each run", len(re.findall(r"would do: (?:SERIAL=SERIAL1|DEVICE=UDID1 TEAM=ABCDE12345|DEVICE=NEW) \S*/run.sh ", said)) == 10, said)
    check("dry does nothing", "Unity -batchmode" not in calls() and not (out / "place").exists())
    code, said = phones("dry", "known", "ios", "6000.3", "6000.3.9f1", PROJECT=None)
    check("words choose", "ONLY=known-faults TINY=1" in said and "1 builds and 1 runs" in said and "6000.3.9f1 has no module for iOS" in said, said)
    check("a word that is none is no run", phones("phones")[0] == 2)

    code, said = phones()
    rows = {tuple(c.strip() for c in row.strip("|").split("|"))[:2]: [c.strip() for c in row.strip("|").split("|")][2:] for row in said.splitlines() if row.startswith("| ")}
    check("the table has each of both", len(rows) == 11, said)
    check("right is right", rows.get(("6000.3.31f1", "iPad Pro")) == ["iOS 27.2.1", "2", "0", "1: round", "none"] and rows.get(("6000.3.31f1", "Simulator")) == ["iOS 27.2", "2", "0", "1: round", "none"], said)
    check("news is news", rows.get(("6000.3.31f1", "moto g play")) == ["Android 14", "1", "1: known-faults", "1: round", "localhost is gone"] and "  WRONG fault localhost: gone, NEWS" in said, said)
    check("a part that ended the app is named", rows.get(("6000.7.1f1", "iPad Pro"), [""] * 3)[2] == "1: files", said)
    check("an app that ends itself is started again", calls().count("adb -s SERIAL1 shell am start") == 4, calls())
    check("a build that fails does not stop the others", "Unity did not build it" in rows.get(("2022.3.62f3", "moto g play"), [""])[-1], said)
    check("an old line without a scene says so at once", "NO SCENE" in rows.get(("2022.3.62f3", "iPad Pro"), [""])[-1], said)
    check("and the end is wrong", code == 1)

    before = calls().count("Unity -batchmode")
    code, said = phones("6000.3", "ios")
    check("a second run builds nothing", calls().count("Unity -batchmode") == before and "it is there" in said, said)
    check("all right ends with 0", code == 0, said)
    (project / "Assets/Trial/defines.txt").write_text("another")
    code, said = phones("table", "6000.3", "ios")
    check("a report of an older project is none", code == 1 and "its report is of an older project" in said, said)
    code, said = phones("dry", NOBODY="1")
    check("no team, no iPad", "no team to sign" in said and "UDID1" not in said and "SERIAL1" in said, said)
sys.exit(bad)
