#!/usr/bin/env python3
"""server.py FOLDER PORT: the small server of the test. It gives the files of FOLDER, writes each request into FOLDER/requests.txt and each report, sent to /failed, into FOLDER/failed.txt."""
import http.server
import sys
import time
from pathlib import Path

root = Path(sys.argv[1]).resolve()


class One(http.server.BaseHTTPRequestHandler):
    def note(self, code, size):
        with open(root / "requests.txt", "a") as f:
            f.write(f"{time.strftime('%H:%M:%S')} {self.command} {self.path} {code} {size}\n")

    def do_GET(self):
        file = (root / self.path.lstrip("/")).resolve()
        is_there = root in file.parents and file.is_file()
        body = file.read_bytes() if is_there else b"not here"
        self.send_response(200 if is_there else 404)
        self.send_header("Content-Length", str(len(body)))
        self.end_headers()
        self.wfile.write(body)
        self.note(200 if is_there else 404, len(body))

    def do_POST(self):
        body = self.rfile.read(min(int(self.headers.get("Content-Length", 0)), 100000))
        with open(root / "failed.txt", "ab") as f:
            f.write(body + b"\n")
        self.send_response(204)
        self.end_headers()
        self.note(204, len(body))

    def log_message(self, *a):
        pass


http.server.ThreadingHTTPServer(("0.0.0.0", int(sys.argv[2])), One).serve_forever()
