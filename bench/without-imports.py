# without-imports.py IN OUT: turns the functions that a module imports into functions of its own that return 0, so that every engine can load it. From csharp-js-engine.
import sys
b=open(sys.argv[1],'rb').read(); p=8
def u(i):
    r=s=0
    while True:
        x=b[i]; i+=1; r|=(x&127)<<s; s+=7
        if x<128: return r,i
def e(n):
    o=bytearray()
    while True:
        x=n&127; n>>=7
        if n: o.append(x|128)
        else: o.append(x); return bytes(o)
sec=[]
while p<len(b):
    i=b[p]; n,q=u(p+1); sec.append([i,q,q+n]); p=q+n
S={s[0]:s for s in sec if s[0]}
types=[]; n,i=u(S[1][1])
for _ in range(n):
    assert b[i]==0x60; c,i=u(i+1); i+=c; c,i=u(i); types.append(b[i:i+c]); i+=c
imp=[]; n,i=u(S[2][1])
for _ in range(n):
    for _ in 'ab': l,i=u(i); i+=l
    assert b[i]==0; t,i=u(i+1); imp.append(t)
const={0x7f:b'\x41\x00',0x7e:b'\x42\x00',0x7d:b'\x43'+bytes(4),0x7c:b'\x44'+bytes(8)}
bodies=b''.join(e(len(x))+x for x in (b'\x00'+b''.join(const[r] for r in types[t])+b'\x0b' for t in imp))
out=bytearray(b[:8])
for i,a,z in sec:
    if i==2 or i==0: continue
    d=b[a:z]
    if i in(3,10):
        n,q=u(a); d=e(n+len(imp))+(b''.join(e(t) for t in imp) if i==3 else bodies)+b[q:z]
    out+=bytes([i])+e(len(d))+d
open(sys.argv[2],'wb').write(out); print(len(imp),'imports became functions,',len(out),'bytes')
