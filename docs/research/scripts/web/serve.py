"""web-server.py FOLDER PORT LOGS [HOST]: serves builds, and takes what a page says: POST /log/NAME. The page gets a script that sends each line of its console there."""
import http.server, sys, os, threading
root, port, logs = os.path.realpath(sys.argv[1]), int(sys.argv[2]), sys.argv[3]; host = sys.argv[4] if len(sys.argv) > 4 else "127.0.0.1"
HOOK = b"""<script>(function(){var q=[],busy=false,name=(location.pathname.split('/')[1]||'x')+'-'+(/Chrome/.test(navigator.userAgent)?'chrome':/iPad|Macintosh.*Mobile/.test(navigator.userAgent)||navigator.maxTouchPoints>2?'ipad':'safari')+(new URLSearchParams(location.search).get('run')||'');
function send(){if(busy||!q.length)return;busy=true;var b=q.join('\\n')+'\\n';q=[];fetch('/log/'+name,{method:'POST',body:b}).finally(function(){busy=false;send()})}
function say(k,a){q.push(k+' '+Array.prototype.map.call(a,String).join(' '));send()}
['log','warn','error'].forEach(function(k){var o=console[k];console[k]=function(){say(k,arguments);if(/TRIAL END|NEW END/.test(arguments[0]))on();o.apply(console,arguments)}});
var went=false;function on(){if(went||!/[?&]walk/.test(location.search))return;went=true;setTimeout(function(){location.href='/next'},4000)}addEventListener('error',function(e){say('PAGE ERROR',[e.message]);on()});addEventListener('unhandledrejection',function(e){say('PAGE ERROR',[e.reason&&e.reason.stack||e.reason])});if(/[?&]clock/.test(location.search)){var fs=[],n=0,wk=new Worker(URL.createObjectURL(new Blob(['setInterval(function(){postMessage(0)},16)'])));wk.onmessage=function(){var f=fs;fs=[];f.forEach(function(x){x[1](performance.now())})};window.requestAnimationFrame=function(f){fs.push([++n,f]);return n};window.cancelAnimationFrame=function(i){fs=fs.filter(function(x){return x[0]!=i})};Object.defineProperty(document,'hidden',{get:function(){return false}});say('CLOCK',['a worker'])}var g=WebAssembly.Memory.prototype.grow;WebAssembly.Memory.prototype.grow=function(n){var r;try{r=g.call(this,n)}catch(e){say('HEAP',['NO MORE at',this.buffer.byteLength/1048576|0,'MB, asked for',n*65536/1048576|0]);throw e}say('HEAP',[this.buffer.byteLength/1048576|0,'MB']);return r};window.alert=function(t){say('ALERT',[t]);on()};say('PAGE',[navigator.userAgent,innerWidth+'x'+innerHeight]);})();</script>"""
lock = threading.Lock()
S = "skip-use6.skip-use7."; ONLY = "skip-spec.skip-spec-slices.skip-spec-compiled.skip-wasi-0.1.skip-components.skip-wasi-0.2-and-0.3.skip-http-rules.skip-config-values-log.skip-use.skip-first-start.skip-second-start.skip-events.skip-frames.skip-speed.skip-stack-calls-main."
STEPS = ["trial5-checks/?walk&" + S, "trial5-checks/?run=b&walk&" + ONLY, "trial5-full/?walk&" + S, "trial5-full/?run=b&walk&" + ONLY, "trial5-checks/?run=c&walk&skip-components.skip-use." , "samples/?walk&cmp=orbit", "samples/?run=2&walk&cmp=event"]
if port == 8178: STEPS = []  # this port leaves the order to somebody else
if port == 8179:
    # Safari has less stack than Chrome: what goes deep comes in pages of its own
    C = "skip-spec-compiled."; STEPS = ["trial5-checks/?run=d&walk&clock&" + C + S + "skip-stack-calls-main.skip-stack-compiled-main.", "trial5-checks/?run=e&walk&clock&" + ONLY.replace("skip-stack-calls-main.", ""), "trial5-full/?run=d&walk&clock&" + C + S + "skip-stack-calls-main.skip-stack-compiled-main."]
at = {}; seen = {}
class H(http.server.SimpleHTTPRequestHandler):
    extensions_map = {**http.server.SimpleHTTPRequestHandler.extensions_map, ".wasm": "application/wasm", ".data": "application/octet-stream", ".js": "text/javascript"}
    def __init__(self, *a, **k): super().__init__(*a, directory=root, **k)
    def log_message(self, *a): pass
    def end_headers(self): self.send_header("Cache-Control", "no-store"); super().end_headers()
    def do_POST(self):
        name = "".join(c for c in os.path.basename(self.path) if c.isalnum() or c in "-_"); body = self.rfile.read(min(int(self.headers.get("Content-Length", 0)), 1 << 24))
        with lock, open(os.path.join(logs, name + ".txt"), "ab") as f: f.write(body)
        self.send_response(204); self.end_headers()
    def do_GET(self):
        path = self.path.split("?")[0]; who = self.client_address[0]
        if path in ("/walk", "/next"):
            with lock: at[who] = 0 if path == "/walk" else at.get(who, 0) + 1; k = at[who]
            if path == "/walk": seen.clear()
            self.send_response(302 if k < len(STEPS) else 200)
            if k < len(STEPS): self.send_header("Location", "/" + STEPS[k]); self.send_header("Content-Length", "0"); self.end_headers(); return
            b = b"<title>Done</title><h1>Done. This tab can be closed.</h1>"; self.send_header("Content-Type", "text/html"); self.send_header("Content-Length", str(len(b))); self.end_headers(); self.wfile.write(b); open(os.path.join(logs, "done-" + ("ipad" if who != "127.0.0.1" else "mac")), "w").close(); return
        if "walk" in self.path and path.endswith("/"):
            # a page that comes again died: go on
            with lock: again = seen.get((who, self.path), 0); seen[(who, self.path)] = again + 1
            if again: open(os.path.join(logs, "died.txt"), "a").write(self.path + "\n"); self.send_response(302); self.send_header("Location", "/next"); self.send_header("Content-Length", "0"); self.end_headers(); return
        if path.endswith("/") and os.path.exists(root + path + "index.html") and os.path.realpath(root + path).startswith(root):
            b = open(root + path + "index.html", "rb").read().replace(b"<head>", b"<head>" + HOOK, 1); self.send_response(200); self.send_header("Content-Type", "text/html; charset=utf-8"); self.send_header("Content-Length", str(len(b))); self.end_headers(); self.wfile.write(b); return
        super().do_GET()
os.makedirs(logs, exist_ok=True); http.server.ThreadingHTTPServer((host, port), H).serve_forever()
