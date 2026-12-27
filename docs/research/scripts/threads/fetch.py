"""fetch.py: downloads the 83 npm packages of published.txt, says for each .wasm file what it needs beyond WebAssembly 3.0 (needs.txt), and keeps those that need the proposal for threads. Needs wasm-tools."""
import concurrent.futures as f, io, os, subprocess, sys, tarfile, tempfile, urllib.request
from pathlib import Path
N = Path(os.environ.get("CACHE", Path.home() / ".cache/npm-threads"))
T = "wasm-tools"

def takes(features, file): return subprocess.run([T,"validate","--features="+features,file],capture_output=True).returncode==0
def one(p):
    name, version = p.rsplit("@",1); out=[]
    url="https://registry.npmjs.org/%s/-/%s-%s.tgz"%(name,name.split("/")[-1],version)
    for k in range(4):
        try: data=urllib.request.urlopen(url,timeout=300).read(); break
        except Exception as e: err=e
    else: return ["FAILED %s %s"%(p,err)]
    with tarfile.open(fileobj=io.BytesIO(data)) as t:
        for m in t:
            if not m.isfile() or not m.name.endswith(".wasm") or m.size==0: continue
            b=t.extractfile(m).read()
            with tempfile.NamedTemporaryFile(suffix=".wasm") as x:
                x.write(b); x.flush()
                need = "nothing" if takes("wasm3,-threads",x.name) else "threads" if takes("wasm3,threads",x.name) else "old" if takes("wasm3,-threads,legacy-exceptions",x.name) else "threads+old" if takes("wasm3,threads,legacy-exceptions",x.name) else "else"
            if need!="nothing" and need!="old":
                to=N/"files"/(p.replace("/","_")+"_"+m.name.replace("/","_")); to.write_bytes(b); 
            out.append("%s\t%s\t%s\t%d"%(need,p,m.name,m.size))
    return out
(N / "files").mkdir(parents=True, exist_ok=True)
with f.ThreadPoolExecutor(3) as pool, open(N/"needs.txt","w") as w:
    for r in pool.map(one,(Path(__file__).resolve().parent / "published.txt").read_text().split()):
        for l in r: w.write(l+"\n"); w.flush()
