#!/usr/bin/env python3
"""get.py: brings the components of list.txt into the cache and prints the folder. Each has to have the SHA-256 that stands there. Nothing of them is committed. TESTS: the cache."""
import hashlib, io, json, os, sys, tarfile, urllib.request

here = os.path.dirname(os.path.abspath(__file__))
folder = os.path.join(os.environ.get("TESTS", os.path.expanduser("~/.cache/csharp-wasm-core-tests")), "published")
os.makedirs(folder, exist_ok=True)


def read(url, **headers):
    return urllib.request.urlopen(urllib.request.Request(url, headers={"User-Agent": "get.py", **headers}), timeout=120).read()


missing = 0
for line in open(os.path.join(here, "list.txt")):
    if line[0] in "#\n":
        continue
    name, source, digest = [x.strip() for x in line.split("|")[:3]]
    path = os.path.join(folder, digest + ".wasm")
    if not os.path.exists(path):
        try:
            if source.startswith("ghcr.io/"):
                its = source[8:]
                token = json.loads(read("https://ghcr.io/token?service=ghcr.io&scope=repository:%s:pull" % its))["token"]
                data = read("https://ghcr.io/v2/%s/blobs/sha256:%s" % (its, digest), Authorization="Bearer " + token)
            else:
                data = tarfile.open(fileobj=io.BytesIO(read(source))).extractfile("./extension.wasm").read()
        except (OSError, KeyError) as e:
            print("NOT TRIED %s: %s" % (name, e), file=sys.stderr)
            missing += 1
            continue
        assert hashlib.sha256(data).hexdigest() == digest, name + ": another file than the one of list.txt"
        with open(path + ".new", "wb") as f:
            f.write(data)
        os.replace(path + ".new", path)
    link = os.path.join(folder, name + ".wasm")
    if not os.path.lexists(link) or os.readlink(link) != digest + ".wasm":
        if os.path.lexists(link):
            os.remove(link)
        os.symlink(digest + ".wasm", link)
print(folder)
