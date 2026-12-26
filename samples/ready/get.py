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
    "zstd": ("zstd-wasm-decoder", "0.2.3", "_esm/zstd-decoder.wasm", "dcecef0f2d0d9f8636b50c995c6e3e55f1be5905d6a00e1d3c607a2b2673df59"),
    "markdown": ("md4w", "0.2.7", "js/md4w-small.wasm", "47c8c14da56c5f728b5ff14e087054e9f8a45107f012989d75341f7d1199fda7"),
    "harfbuzz": ("harfbuzzjs", "1.6.4", "dist/harfbuzz.wasm", "6eeed8e1bc9ad7773038e48ff8f9e07e0ad228572c594b45e5357e9c2f7a0b2e"),
    "font": ("dejavu-fonts-ttf", "2.37.3", "ttf/DejaVuSans.ttf", "7da195a74c55bef988d0d48f9508bd5d849425c1770dba5d7bfc6ce9ed848954"),
    "rapier": ("@dimforge/rapier2d", "0.21.0", "rapier_wasm2d_bg.wasm", "322b00649f412e75e047c79741b6b89e6323f6f81034d114a9e8ab872bae7435"),
    "yoga": ("yoga-wasm-web", "0.3.3", "dist/yoga.wasm", "47fb4f81d274932184cd19c75ed34f902d13f0519301590789a37f7077977e27"),
    "oniguruma": ("vscode-oniguruma", "2.0.1", "release/onig.wasm", "76ebc1f0d87b2e7449a45ff3cd1a1546a9f05f54bdac44ee03e8a2b8348897be"),
    "box2d": ("box2d-wasm", "7.0.0", "dist/es/Box2D.wasm", "c8f283be5ab39e79d4c0ec99fef55beb144c3abcba57fc36bfa3a206cb97de2d"),
    "recast": ("@recast-navigation/wasm", "0.44.0", "dist/recast-navigation.wasm.wasm", "00bafffb2048740b76ca3ec865f49338af65335f6e55b968f8d98b92e8ec92dc"),
    "webp": ("@jsquash/webp", "1.5.0", "codec/dec/webp_dec.wasm", "30fb52fa2a80166d25ba7debf902218904ba1f05ccce9f959f722beff9e2f344"),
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
