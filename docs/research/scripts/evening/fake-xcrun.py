#!/usr/bin/env python3
# A fake devicectl for the test of evening/run.sh: it locks itself now and then, refuses some starts, and plays the three apps.
import json, os, random, shutil, subprocess, sys, time
F = os.path.dirname(os.path.dirname(os.path.abspath(__file__))); a = sys.argv[1:]; S = F + "/state.json"
def load(): return json.load(open(S)) if os.path.exists(S) else {"calls": 0, "locked": 60, "front": "", "app": "", "idle": 0}
s = load(); s["calls"] += 1; n = s["calls"]
def log(x): open(F + "/calls.txt", "a").write(f"{n} {x}\n")
def save(): json.dump(s, open(S + ".new", "w")); os.replace(S + ".new", S)
def end(code=0): save(); sys.exit(code)
if n in (400, 1500, 2600): s["locked"] = 40; s["front"] = ""; log("LOCKS")
if s["locked"] > 0:
    s["locked"] -= 1
    if s["locked"] == 0: log("UNLOCKED")
is_locked = s["locked"] > 0
def value(k): return a[a.index(k) + 1]
if "lockState" in a: print("passcodeRequired: " + ("true" if is_locked else "false")); end()
if "uninstall" in a: s["app"] = ""; s["front"] = ""; shutil.rmtree(F + "/data", ignore_errors=True); end()
if "install" in a: s["app"] = os.path.basename(a[-1])[:-4]; os.makedirs(F + "/data/Documents", exist_ok=True); log("install " + s["app"]); end()
if "copy" in a:
    away, to = value("--source"), value("--destination")
    if "from" in a: away = F + "/data/" + away
    else: to = F + "/data/" + to
    if not os.path.isfile(away): end(1)
    shutil.copy(away, to); end()
if "launch" in a:
    if is_locked: log("launch refused, locked"); end(1)
    if "awake.app" in a: s["front"] = "awake"; end()
    if random.random() < 0.15: log("launch fails"); end(1)
    s["front"] = "app"; s["run"] = n; log("launch " + s["app"] + " " + " ".join(a[a.index("test.app") + 1:])[:60]); save()
    subprocess.Popen([sys.executable, F + "/app.py", F, s["app"], str(n)] + a[a.index("test.app") + 1:], stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, start_new_session=True); sys.exit(0)
end(1)
