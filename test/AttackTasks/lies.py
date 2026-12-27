#!/usr/bin/env python3
"""lies.py FOLDER OUT SEED KNOWN PROGRAM...: out of each converted module in FOLDER, modules whose helper functions lie to the C# of the game: one is gone, has other types, gives any number, calls what only the converter's own code should call, or tells C# values that are none. PROGRAM uses each one as a game would. Nothing but a WasmTrap may come out."""
import concurrent.futures, pathlib, random, re, shutil, subprocess, sys
folder, out, seed, known, program = pathlib.Path(sys.argv[1]), pathlib.Path(sys.argv[2]), int(sys.argv[3]), pathlib.Path(sys.argv[4]), sys.argv[5:]; out.mkdir(parents=True, exist_ok=True); random.seed(seed)
numbers = [0, 1, 2, -1, -2, 15, 16, 17, 31, 0x7FFFFFF1, 0x7FFFFFFF, -0x80000000, 0x20000000, 0x100000]
def calls(imports, n):
    text = []
    for _ in range(n):
        name, takes, gives = random.choice(imports)
        # The first number of "ask" says what: most of them are what C# has.
        text += [f'{t}.const {random.choice(range(-1, 10)) if i == 0 and len(takes) == 5 else random.choice(numbers + [1, 2, 3, 4, 1048576])}' for i, t in enumerate(takes)] + [f'call {name}'] + ['drop'] * gives
    return '\n'.join(text)
def value(depth=0):
    """A value as game.c writes it, or something near."""
    kind = random.choice([0, 1, 5, 7, 9, 10, 11, 12, 12, 13, 14, 14, 20, 20, 24, 25, 26, 28, 29, 64, 65, 66, 69, 72, 73, 74, 75, 99, 200, 255]); x, more = random.getrandbits(8), b''
    if kind == 12: more = random.randbytes(x := random.randrange(20))
    if kind == 14: x = random.randrange(4); more = b''.join(value(depth + 1) for _ in range(x)) if depth < 150 else b''
    if kind == 20: more = value(200) + value(depth + 1)
    if 24 <= kind < 30: x = random.randrange(5) | random.randrange(4) << 32
    if kind > 64: x = random.randrange(5); more = random.randbytes(x * random.choice([1, 2, 4, 8]))
    if random.randrange(8) == 0: x = random.choice([-1, 1 << 31, 1 << 40, -1 << 63, 1000, x + 1])
    return bytes([kind]) + (x & (1 << 64) - 1).to_bytes(8, 'little') + more
def tells(ask, first):
    """Code that writes such values and tells them to calls and streams, or gives them to a function of the game."""
    text = []
    for _ in range(random.randrange(1, 6)):
        b = value(); b = random.choice([b, b'\x0e' + (1).to_bytes(8, 'little') * 1 + b, (b'\x0e' + (1).to_bytes(8, 'little')) * 300 + b])[:4000]; b += b'\0' * (-len(b) % 8)
        text += [f'i32.const {4096 + i} i64.const {int.from_bytes(b[i:i + 8], "little")} i64.store' for i in range(0, len(b), 8)]
        size = random.choice([len(b)] * 6 + [0, 5, 1 << 31, 1 << 26])
        text.append(f'i32.const 4 i32.const {random.randrange(first, first + 3)} i32.const {random.choice([0, 0, 0, 1, 2, 3, 4])} i64.const {4096 | size << 32} i32.const 0 call {ask} drop')
        # A new call of a function of the game, with these bytes as its arguments.
        if random.randrange(3) == 0: text.append(f'i32.const 7 (i32.wrap_i64 (call {ask} (i32.const 6) (i32.const 0) (i32.const 6) (i64.const 0) (i32.const 0))) i32.const {random.randrange(4)} i64.const {4096 | size << 32} i32.const 0 call {ask} drop')
    return '\n'.join(text)
for f in (folder / f'{name}.wasm' for name in ('many', 'pair', 'cross')):
    text = subprocess.run(['wasm-tools', 'print', f], capture_output=True, text=True, check=True).stdout
    kinds = {n: rest for n, rest in re.findall(r'\(func \(;(\d+);\) \(type \d+\)([^\n]*)', text)}
    shape = lambda i: (re.findall(r'\(param ([^)]*)\)', kinds[i]), re.findall(r'\(result ([^)]*)\)', kinds[i]))
    imports = [(n, ' '.join(shape(n)[0]).split(), len(shape(n)[1])) for n in re.findall(r'\(import "component" "[^"]*" \(func \(;(\d+);\)', text)]
    end = text.rstrip().rindex(')'); named = dict(re.findall(r'\(import "component" "([^"]*)" \(func \(;(\d+);\)', text))
    def write(name, new, export, index):
        lie = text[:end] + new + ')'
        lie = lie.replace(f'(export "{export}" (func {index}))', '' if not new else f'(export "{export}" ({"global" if "(global" in new else "func"} $lie))', 1)
        p = out / f'{f.stem} {name}.wasm'.replace(' ', '_')
        r = subprocess.run(['wasm-tools', 'parse', '-', '-o', p], input=lie, capture_output=True, text=True)
        if r.returncode: sys.exit(name + r.stderr[:300])
    write('names', ' '.join(f'(export "{n}" (memory 0))' for n in ('', '<', '>', '<a@1.b#c', '<@#', '#@0.0.', '@0.', 'x@1.2.3#y-z')), 'none', 0)
    for export, index in re.findall(r'\(export "((?:task|stream|handle|cabi|realloc)[^"]*)" \(func (\d+)\)', text):
        takes, gives = shape(index); head = f'(func $lie {"(param " + " ".join(takes) + ")" if takes else ""} {"(result " + gives[0] + ")" if gives else ""} '
        write(export + ' gone', '', export, index)
        for i, other in enumerate(['(func $lie)', '(func $lie (param f64 f64 f64 f64 f64) (result i32) i32.const 1)', '(global $lie i32 i32.const 1)']): write(f'{export} other {i}', other, export, index)
        if gives:
            for k in numbers: write(f'{export} gives {k}', head + f'{gives[0]}.const {k})', export, index)
            if gives[0] == 'i64':
                for k in range(6): write(f'{export} gives both {k}', head + f'i64.const {random.getrandbits(64) - (1 << 63)})', export, index)
        else: write(export + ' does nothing', head + ')', export, index)
        if imports:
            for k in range(12): write(f'{export} calls {k}', head + calls(imports, random.randrange(1, 6)) + '\n' + (f'{gives[0]}.const {random.choice(numbers)}' if gives else '') + (f'\ncall {index}' if not gives and not takes and k % 2 else '') + ')', export, index)
    for name, k in ((name, k) for name in ('task',) for k in range(300)):
        index = re.search(rf'\(export "{name}" \(func (\d+)\)', text)[1]
        write(f'{name} tells {k}', f"(func $lie (param i32) {tells(named['ask'], random.randrange(1, 4))} local.get 0 call {index})", name, index)
    if f.stem == 'many':
        # A list in a list in a list, 65,536 deep: 9 bytes, copied again and again.
        ask, index = named['ask'], re.search(r'\(export "task" \(func (\d+)\)', text)[1]; copies = ' '.join(f'(memory.copy (i32.const {4096 + (9 << k)}) (i32.const 4096) (i32.const {9 << k}))' for k in range(16))
        for k in range(1, 4): write(f'task tells deep {k}', f'(func $lie (param i32) (i32.store8 (i32.const 4096) (i32.const 14)) (i64.store (i32.const 4097) (i64.const 1)) {copies} (drop (call {ask} (i32.const 4) (i32.const {k}) (i32.const 0) (i64.const {4096 | (9 << 16) << 32}) (i32.const 0))) (call {index} (local.get 0)))', 'task', index)
files = sorted(out.glob('*.wasm'), key=lambda f: f.name); parts = [out / f'part{i}' for i in range(4)]
for i, part in enumerate(parts):
    part.mkdir()
    for f in files[i::4]: shutil.move(f, part / f.name)
def run(part):
    lines, at, all_ = [], 0, sorted(f.name for f in part.iterdir())
    while at < len(all_):
        r = subprocess.Popen([*program, 'lies', part, str(at)], stdout=subprocess.PIPE, stderr=subprocess.PIPE, text=True); stuck = False
        for line in r.stdout:
            lines.append(line.rstrip('\n')); stuck = line.endswith('never ends\n')
            # An IL2CPP program does not end by itself while a thread of it is in such a loop.
            if stuck: r.kill(); break
        why = r.stderr.read()[:200]
        if not stuck:
            if r.wait(): lines.append(f'part\tall\tthe process ends: {why}')
            break
        at = all_.index(lines[-1].split('\t')[0] + '.wasm') + 1
    return lines
kinds = {}
with concurrent.futures.ThreadPoolExecutor(4) as pool:
    for line in sum(pool.map(run, parts), []):
        name, use, bad = line.split('\t'); helper = re.sub(r'_(gives|other|calls|gone|does|tells).*', '', name.split('_', 1)[-1]).replace('_', ' ')
        kind = 'a helper with other types' if '_other_' in name and bad.startswith('ArgumentException') else f'{helper}: {bad}'
        kinds.setdefault(kind, []).append(f'{name}, {use}')
names = {line.split(' | ')[0][5:] for line in known.read_text().splitlines() if line.startswith('lies ')}; wrong = 0
for kind, where in sorted(kinds.items()):
    wrong += kind not in names; print('known' if kind in names else 'WRONG', f'lies {kind} ({len(where)} times, such as {where[0]})')
for kind in sorted(names - set(kinds)): wrong += 1; print(f'REPAIRED lies {kind}: take it out of known.txt')
print(len(files), 'modules that lie,', wrong, 'wrong,', len(names & set(kinds)), 'known faults'); sys.exit(wrong > 0)
