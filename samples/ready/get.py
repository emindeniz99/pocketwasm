#!/usr/bin/env python3
"""get.py NAME...: brings ready modules from npm into ~/.cache/csharp-wasm-core-tests/ready, once, and prints where each is. The list below has the version and the SHA-256 of each file."""
import hashlib
import io
import os
import sys
import tarfile
import urllib.request

FILES = {
    "sqlite": ("@sqlite.org/sqlite-wasm", "3.55.0-build1", "dist/sqlite3.wasm", "179b9ead9276152427a51ff88a9e670fb35a13ff432713f9fdf0a4788ecdb3b5"),
}

folder = os.path.join(os.environ.get("TESTS", os.path.expanduser("~/.cache/csharp-wasm-core-tests")), "ready")
os.makedirs(folder, exist_ok=True)
for name in sys.argv[1:]:
    package, version, file, sum_ = FILES[name]
    to = os.path.join(folder, "%s-%s%s" % (name, version, os.path.splitext(file)[1]))
    if not os.path.exists(to):
        url = "https://registry.npmjs.org/%s/-/%s-%s.tgz" % (package, package.split("/")[-1], version)
        with urllib.request.urlopen(url) as r, tarfile.open(fileobj=io.BytesIO(r.read())) as t:
            data = t.extractfile("package/" + file).read()
        if hashlib.sha256(data).hexdigest() != sum_:
            sys.exit("%s of %s %s is another file than the one that this script knows: %s" % (file, package, version, hashlib.sha256(data).hexdigest()))
        # Whole or not at all, also when two run at the same time.
        with open("%s.%d" % (to, os.getpid()), "wb") as f:
            f.write(data)
        os.replace("%s.%d" % (to, os.getpid()), to)
    print(to)
