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
    # Lies that aim at one protection each. The numbers after "ask" are those of plugins/components/join/tasks.c.
    ask, index = named['ask'], re.search(r'\(export "task" \(func (\d+)\)', text)[1]; game = re.findall(r'\(export "([<>][^"]*)"', text)
    asks = lambda *of: f'(call {ask} ' + ' '.join(x if str(x).startswith('(') else f'({"i64" if i == 3 else "i32"}.const {x})' for i, x in enumerate(of + (0,) * (5 - len(of)))) + ')'
    aims = lambda name, body: write('task aims ' + name, f'(func $lie (param i32) (local $d i32) {body} (call {index} (local.get 0)))', 'task', index); new = f'(i32.wrap_i64 {asks(6, 0, 6)})'; number = game.index
    if f.stem == 'many':
        # A list in a list in a list, 262,144 deep: 9 bytes, copied again and again.
        copies = '(i32.store8 (i32.const 4096) (i32.const 14)) (i64.store (i32.const 4097) (i64.const 1)) ' + ' '.join(f'(memory.copy (i32.const {4096 + (9 << k)}) (i32.const 4096) (i32.const {9 << k}))' for k in range(18))
        for k in range(1, 4): aims(f'deep {k}', copies + f'(drop {asks(4, k, 0, 4096 | (9 << 18) << 32)})')
        # Texts of 8 MB, calls, and texts of 1 MB for functions that wait, each on a stack of its own, all without end. Each costs the module a few steps.
        big = lambda size: f'(i32.store8 (i32.const 4096) (i32.const 14)) (i64.store (i32.const 4097) (i64.const 1)) (i32.store8 (i32.const 4105) (i32.const 12)) (i64.store (i32.const 4106) (i64.const {size}))'; eats = number('<t:t/h#eat')
        aims('texts', big(8 << 20) + f'(loop $l (drop {asks(7, new, number("<t:t/h#text"), 4096 | (8 << 20) + 18 << 32)}) (br $l))')
        resume = re.search(r'\(import "stacks-1" "resume" \(func \(;(\d+);\)', text)[1]
        aims('waits', big(1 << 20) + f'(if (i32.eqz (local.get 0)) (then (drop {asks(7, new, eats, 4096 | (1 << 20) + 18 << 32)}) (unreachable))) (loop $l (drop (call {resume} (i32.wrap_i64 {asks(0)}))) (br $l))')
        aims('calls', f'(loop $l (drop {new}) (br $l))')
        # A GB of numbers in 9 bytes.
        aims('numbers', f'(i32.store8 (i32.const 4096) (i32.const 74)) (i64.store (i32.const 4097) (i64.const {1 << 27})) (drop {asks(7, new, eats, 4096 | 9 << 32)})')
        # A door that the game made, lent to a slow function of the game, ends.
        door = number('>t:t/h#[resource-drop]door') + 1
        aims('door', f'(local.set $d {new}) (drop {asks(7, "(local.get $d)", number("<t:t/h#make-door"), 0)}) (drop {asks(3, "(local.get $d)")}) (local.set $d (i32.wrap_i64 {asks(6, 0, 2, door)})) (i32.store8 (i32.const 4096) (i32.const 14)) (i64.store (i32.const 4097) (i64.const 1)) (i32.store8 (i32.const 4105) (i32.const 29)) (i32.store (i32.const 4106) (local.get $d)) (i32.store (i32.const 4110) (i32.const {door}))'
            + f'(drop {asks(7, new, number("<t:t/h#slow-open"), 4096 | 18 << 32)}) (drop {asks(8, "(local.get $d)", door)})')
        # An object that C# gave as a result, asked for as one that a call of C# lends.
        aims('loan', f'(local.set $d {new}) (drop {asks(7, "(local.get $d)", number("<t:t/h#make-door"), 0)}) (drop {asks(3, "(local.get $d)")}) (drop {asks(6, 0, 3, door)})')
        # Calls that a module gives up before the game said that it answers later.
        aims('gives up', f'(loop $l (drop {asks(4, new, 2)}) (br_if $l (i32.lt_u (local.tee $d (i32.add (local.get $d) (i32.const 1))) (i32.const 1000000))))')
        # A stream that brings something in the start function, when nothing has a memory yet.
        write('task aims start', f'(func $lie (i32.store8 (i32.const 4096) (i32.const 13)) (drop {asks(4, f"(i32.wrap_i64 {asks(6, 0, 7)})", 0, 4096 | 9 << 32)})) (start $lie)', 'task', index)
    else:
        # A stream that brings 100 bytes whatever C# asked for, when C# lets the module look for the nth time.
        for k in range(1, 7):
            for n in range(3, 6): aims(f'stream {k} {n}', f'(call {index} (local.get 0)) (if (i32.eq (local.get 0) (i32.const 2)) (then (i32.store (i32.const 4000) (i32.add (i32.load (i32.const 4000)) (i32.const 1))) (if (i32.eq (i32.load (i32.const 4000)) (i32.const {n})) (then (i32.store8 (i32.const 4096) (i32.const 66)) (i64.store (i32.const 4097) (i64.const 100)) (drop {asks(4, k, 0, 4096 | 109 << 32)}))))) (return)')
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
        name, use, bad = line.split('\t'); helper = re.sub(r'_(gives|other|calls|gone|does|tells|aims).*', '', name.split('_', 1)[-1]).replace('_', ' ')
        kind = 'a helper with other types' if '_other_' in name and bad.startswith('ArgumentException') else f'{helper}: {bad}'
        kinds.setdefault(kind, []).append(f'{name}, {use}')
names = {line.split(' | ')[0][5:] for line in known.read_text().splitlines() if line.startswith('lies ')}; wrong = 0
for kind, where in sorted(kinds.items()):
    wrong += kind not in names; print('known' if kind in names else 'WRONG', f'lies {kind} ({len(where)} times, such as {where[0]})')
for kind in sorted(names - set(kinds)): wrong += 1; print(f'REPAIRED lies {kind}: take it out of known.txt')
print(len(files), 'modules that lie,', wrong, 'wrong,', len(names & set(kinds)), 'known faults'); sys.exit(wrong > 0)
