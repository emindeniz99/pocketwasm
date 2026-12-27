# Files as programs in Python use them, for CPython 3.15.3 (brettcannon/cpython-wasi-build): see by-hand.sh.
import os, json, shutil, zipfile, pickle, tempfile
os.makedirs("a/b/c/d", exist_ok=True)
for i in range(60):
    with open(f"a/b/f{i}.json", "w", encoding="utf8") as f: json.dump({"i": i, "t": "ß" * i * 50}, f)
assert sorted(os.listdir("a/b")) == sorted([f"f{i}.json" for i in range(60)] + ["c"])
assert all(json.load(open(f"a/b/f{i}.json", encoding="utf8"))["i"] == i for i in range(60))
with zipfile.ZipFile("all.zip", "w", zipfile.ZIP_STORED) as z:
    for i in range(60): z.write(f"a/b/f{i}.json")
with zipfile.ZipFile("all.zip") as z: assert z.testzip() is None and len(z.namelist()) == 60
shutil.copytree("a", "copy"); shutil.rmtree("a"); assert not os.path.exists("a")
os.replace("copy/b/f1.json", "copy/b/f2.json"); assert json.load(open("copy/b/f2.json", encoding="utf8"))["i"] == 1
f = open("x", "w+b"); f.write(b"1" * 10000); os.unlink("x"); f.seek(0); assert f.read() == b"1" * 10000; f.close()
a, b = open("log", "ab", 0), open("log", "ab", 0)
for i in range(100): (a if i % 2 else b).write(b"%03d\n" % i)
a.close(); b.close(); assert open("log").read() == "".join("%03d\n" % i for i in range(100))
f = open("t", "wb"); f.write(b"abc" * 5000); f.truncate(100); f.seek(20000); f.write(b"z"); f.close(); d = open("t", "rb").read(); assert len(d) == 20001 and d[100:20000] == bytes(19900)
n = 0
for root, folders, files in os.walk("."): n += len(files)
os.utime("t", (5, 6)); assert os.stat("t").st_mtime == 6
for what in (lambda: os.symlink("t", "l"), lambda: os.link("t", "h")):
    try: what(); print("a link works")
    except OSError as e: pass
print("good", n)
