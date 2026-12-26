import os, random, struct, subprocess, sys
# tocsharp-gen.py OUT N SEED: N modules whose export, import, name-section and custom-section names look like C# and shell.
out = sys.argv[1]; n = int(sys.argv[2]); seed = int(sys.argv[3]); os.makedirs(out, exist_ok=True)
random.seed(seed)
SENT = ['"; System.Diagnostics.Process.Start("sh"); //', '`rm -rf /`', '}} class Evil{{static Evil(){{', '\\u0000\\u0007', 'a".Replace(', '#region x', '/*', '*/', '\n#error pwned', 'typeof(', 'namespace N{', 'Compiled', 'Attach', 'using System;', '{name}', '"+"']
def nm():
    parts = []
    for _ in range(random.randint(1, 4)):
        parts.append(random.choice(SENT) if random.random() < 0.7 else ''.join(chr(random.randint(33,126)) for _ in range(random.randint(0,5))))
    return ''.join(parts)
def esc(s):  # wat string: bytes as \XX, keep it a valid name
    b = s.encode('utf-8', 'surrogatepass')
    return ''.join(f'\\{x:02x}' for x in b)
def leb(x):
    r = b''
    while True:
        b = x & 0x7f; x >>= 7
        if x: r += bytes([b | 0x80])
        else: return r + bytes([b])
def custom(name, body):
    nameb = leb(len(name)) + name
    payload = nameb + body
    return b'\x00' + leb(len(payload)) + payload
made = 0
for i in range(n):
    exports = [nm() for _ in range(random.randint(1, 3))]
    imod, inm = nm(), nm()
    wat = '(module\n'
    wat += f'(import "{esc(imod)}" "{esc(inm)}" (func $im (param i32)))\n'
    wat += '(func $f (result i32) (i32.const 1))\n'
    for e in exports:
        wat += f'(func (export "{esc(e)}") (result i32) (call $im (i32.const 0)) (call $f))\n'
    wat += ')\n'
    watf = f'{out}/m{i}.wat'; open(watf, 'w').write(wat)
    r = subprocess.run(['wasm-tools', 'parse', watf, '-o', f'{out}/m{i}.wasm'], capture_output=True, text=True)
    if r.returncode:
        continue
    b = open(f'{out}/m{i}.wasm', 'rb').read()
    # a "name" custom section with exotic function names, and a junk custom section whose own name is hostile
    namesec = b'\x01' + leb(len(leb(1) + leb(0) + leb(len(esc(nm()).encode()))))  # rough; keep it simple below
    # subsection 1 = function names: count, then (idx, name)
    fn = nm().encode('utf-8','surrogatepass')
    sub = leb(1) + leb(0) + leb(len(fn)) + fn
    namebody = b'\x01' + leb(len(sub)) + sub
    b += custom(b'name', namebody)
    b += custom(nm().encode('utf-8','surrogatepass'), nm().encode('utf-8','surrogatepass'))
    open(f'{out}/m{i}.wasm', 'wb').write(b)
    made += 1
print(made)
