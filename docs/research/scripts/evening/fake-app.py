import json, os, sys, time
F, app, run = sys.argv[1:4]; D = F + "/data/Documents/"
def alive():
    try: s = json.load(open(F + "/state.json"))
    except Exception: return True
    if str(s.get("run")) != run or s["front"] != "app" or s["locked"] > 0: sys.exit()
    return True
def w(f, t, m="w"): os.makedirs(os.path.dirname(D + f), exist_ok=True); open(D + f, m).write(t)
def r(f): return open(D + f).read() if os.path.exists(D + f) else ""
def rest(t):
    for _ in range(int(t / 0.05)): alive(); time.sleep(0.05); w("trial/alive.txt", str(time.time()))
if app == "promises":
    w("pro/log.txt", "PRO START\n"); rest(1); w("pro/log.txt", "PRO DONE\n", "a"); sys.exit()
if app == "web":
    page = sys.argv[4]; site = page.split("/")[0]; no = page.split("run=")[1].split("&")[0]; rest(0.5)
    if no == "f": w("ended.txt", "PAGE ENDED")
    else: w(f"{site}-ipad{no}.txt", "page " + page + "\nTRIAL END\n", "a")
    sys.exit()
parts = {"whole": "spec use stack-calls-main events"}.get(app, "speed ready-code"); build = "build " + app
st = r("trial/state.txt").split("\n")[:-1]
if not st or st[0] != build or st[-1] == "end": st = [build]; w("trial/state.txt", build + "\n"); w("trial/report.txt", "")
if r("trial/unpacked.txt") != build: rest(0.3); w("trial/files/only.txt", ""); w("trial/unpacked.txt", build)
parts = r("trial/files/only.txt") or parts
for p in parts.split():
    if any(x.startswith("end " + p + " ") for x in st): continue
    began = st.count("begin " + p); st.append("begin " + p); w("trial/state.txt", "begin " + p + "\n", "a"); rest(0.3)
    if p.startswith("stack") and began == 0: sys.exit()
    st.append("end " + p + " right"); w("trial/state.txt", "end " + p + " right\n", "a"); w("trial/report.txt", "-- " + p + ": right\n", "a")
w("trial/state.txt", "end\n", "a"); w("trial/report.txt", "END\n", "a")
