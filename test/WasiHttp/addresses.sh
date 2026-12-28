#!/usr/bin/env bash
# addresses.sh PROGRAM FOLDER [COUNT]: what WasiHttp.cs lets out has the same server for each parser that a game may have: .NET, the C# of UnityWebRequest when bench/unity.sh brought it, curl, a browser (Node has the same rules, https://url.spec.whatwg.org), and Java, whose network Android has. A parser may refuse an address. PROGRAM: wasihttp.dll.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; o="$2"; code=0; not=""
dotnet "$1" addresses "$o/addresses.txt" "${3:-5000}" "${UNITY:-${BENCH:-$HOME/.cache/csharp-wasm-core-bench}/unity}" || code=1
# Each parser writes a line for each address: the host and the port, or "refused".
node -e '
  for (const line of require("fs").readFileSync(process.argv[1], "utf8").split("\n").filter(x => x)) {
    try { const u = new URL(line.slice(0, line.lastIndexOf(" "))); console.log(u.username + u.password ? "a user" : u.hostname + " " + (u.port || (u.protocol === "http:" ? 80 : 443))); } catch { console.log("refused"); }
  }' "$o/addresses.txt" > "$o/browser.txt"
if curl -V | head -1 | grep -qE 'curl (8\.[1-9]|[89]\.[0-9]{2}|9)'; then
  # All go to a port of this machine where nobody listens. curl says what it read.
  sed -E 's/ [^ ]*$//; s/\\/\\\\/g; s/"/\\"/g; s/.*/url = "&"/' "$o/addresses.txt" > "$o/curl.cfg"
  curl -s -g --noproxy '*' --connect-to '::127.0.0.1:1' -K "$o/curl.cfg" -w '%{url.host} %{url.port} %{url.user}\n' > "$o/curl.out" || true
  sed -E 's/ $//; s/^ .*/refused/; s/^$/refused/' "$o/curl.out" > "$o/curl.txt"
else not+=" curl, older than 8.1"; fi
if command -v java > /dev/null; then java "$here/Addresses.java" "$o/addresses.txt" > "$o/java.txt"; else not+=" java"; fi
for one in browser curl java; do [ ! -f "$o/$one.txt" ] || python3 -I - "$one" "$o/addresses.txt" "$o/$one.txt" <<'P' || code=1; done
import ipaddress, sys
name, asked, said = sys.argv[1], *(open(f, encoding="utf-8").read().splitlines() for f in sys.argv[2:])
def plain(host):
    try: return str(ipaddress.ip_address(host.strip("[]")))
    except ValueError: return host
wrong = refused = 0
if len(asked) != len(said): sys.exit("WRONG %s: %d answers for %d addresses" % (name, len(said), len(asked)))
for one, got in zip(asked, said):
    how, server = one.split(" ")[1].split("://"); host, port = server, "80" if how == "http" else "443"
    if not server.endswith("]") and ":" in server: host, port = server.rsplit(":", 1)
    if got == "refused": refused += 1
    elif [plain(got.split(" ")[0]), *got.split(" ")[1:]] != [plain(host), port]:
        wrong += 1
        if wrong < 10: print("WRONG %s reads %s as %s" % (name, one, got))
print("addresses for %s: %d tests, %d refused, %d wrong" % (name, len(asked), refused, wrong)); sys.exit(wrong > 0)
P
[ -z "$not" ] || echo "NOT TRIED:$not"
exit $code
