#!/usr/bin/env python3
"""plant.py FILES...: plants one fault after another in a copy of csharp/ and looks whether test/values notices. FILES are its arguments: values.wasm evil.wasm waits.wasm [scriptc.wasm]. Ends with 1 when a fault stays unseen."""
import os, re, shutil, subprocess, sys, tempfile
from concurrent.futures import ThreadPoolExecutor
here = os.path.dirname(os.path.abspath(__file__)); scripts = os.path.dirname(here); core = os.path.abspath(os.path.join(scripts, '../../src/PocketWasm'))
sys.path.insert(0, os.path.join(scripts, '..')); from find_code import find, replace
# file, text, what stands there with the fault
# Not here, because .NET does not show it: the minus of -0 in ScriptcScript, which only Unity's class library loses.
faults = [
    ('Script.cs', 'if (r == Undefined || Unhandled == null) throw e;', ''),
    ('Script.cs', 'one.Due < next.Due', 'one.Due > next.Due'),
    ('Script.cs', 'one.Due <= end', 'one.Due < end'),
    ('Script.cs', '{ timers.RemoveAt(i); break; }', '{ break; }'),
    ('Script.cs', '''error = e.Message;
				refused = name;
				Work += 5000 + error.Length;
				return Undefined;''', '''error = e.Message;
				refused = name;
				Work += 5000 + error.Length;
				return null;'''),
    ('Script.cs', 'Work += 5000 + error.Length;', ''),
    ('Script.cs', 'script.Steps += most - Math.Max(0, Math.Min(most, store.Fuel));', ''),
    ('Script.cs', 'given.Fuel - (script.Steps - begun)', 'given.Fuel'),
    ('Script.cs', ', script.MostSteps - script.Steps)', ', long.MaxValue)'),
    ('Script.cs', 'if (store.IsBusy) return f.Call(arguments);', ''),
    ('Script.cs', 'script.Steps += Math.Max(0, x.Steps - before);', ''),
    ('Script.cs', 'this.limits = new Limits', 'this.limits = limits; new Limits'),
    ('Script.cs', 'else if (!game.ContainsKey(function))', 'else if (false)'),
    ('Script.cs', 'else thrown = thrown ?? e;', 'else throw e;'),
    ('Script.cs', 'if (Unhandled != null) Unhandled(e); else thrown', 'thrown'),
    ('Script.cs', ' && Steps - steps < MaxSteps', ''),
    ('Script.cs', '((uint)Guid.NewGuid().GetHashCode() & 0xFFFFFFF)', '1'),
    ('Script.cs', 'l > 1L << 53 || ', ''),
    ('JzScript.cs', 'b ? True : False', 'b ? False : True'),
    ('JzScript.cs', 's.Length <= 6;', 's.Length <= 7;'),
    ('JzScript.cs', 'small = s[i] < 128', 'small = s[i] < 256'),
    ('JzScript.cs', '(byte)(s[i] >> 8)', '0'),
    ('JzScript.cs', '(details >> 10) & 7', '(details >> 10) & 3'),
    ('JzScript.cs', '(details & Part) != 0 ? details & 0x1FFF : Get(at - 4)', 'Get(at - 4)'),
    ('JzScript.cs', 'double.IsNaN(d) ? Box : Bits.Of(d)', 'double.IsNaN(d) ? Null : Bits.Of(d)'),
    ('JzScript.cs', '(details & View) != 0;', '(details & View) == 1;'),
    ('JzScript.cs', 'Put(at - 8, b.Length);', 'Put(at - 8, 0);'),
    ('JzScript.cs', '(details & Kind) == Byte', 'true'),
    ('JzScript.cs', 'if ((uint)length > 1 << 29) throw', 'if (false) throw'),
    ('JzScript.cs', 'if (compact == null ||', 'if (true ||'),
    ('JzScript.cs', '			IsBroken |= !ended;\n#if !WASM_NO_PAUSE', '\n#if !WASM_NO_PAUSE'),
    ('JzScript.cs', 'finally { depth--; IsBroken |= !ended; }', 'finally { depth--; }'),
    ('JzScript.cs', '{ c.Spend(Way); return 0; }', '{ throw new WasmTrap(TrapKind.Trap, name); }'),
    ('Script.cs', '			started = true;\n', ''),
    ('JzScript.cs', 'catch (Exception e) when (!(e is WasmTrap)) { ended = true; throw; }', ''),
    ('JzScript.cs', 'if (arguments.Length > count) throw', 'if (false) throw'),
    ('Script.cs', 'if (one != Asked) return;', ''),
    ('Script.cs', 'if (failed != null) Settled(', 'if (false) Settled('),
    ('JzScript.cs', 'if (depth == 1 && stands != null) return;', ''),
    ('JzScript.cs', 'x = drain.Begin(); promises = true;', 'return r;'),
    ('Script.cs', 'x.Stop(); throw Enough();', 'return false;'),
    ('JzScript.cs', 'wasm.Spend(steps);', ''),
    ('JzScript.cs', ': r is byte[] bytes ? bytes.Length', ''),
    ('JzScript.cs', 'MayWait && depth == 1 && begun', 'MayWait && begun'),
    ('JzScript.cs', 'MayWait && depth == 1 && begun', 'MayWait && depth == 1'),
    ('Script.cs', 'if (r == Asked) return r; Asked = asked;', 'if (r == Asked) return r;'),
    ('Script.cs', '''				Asked = asked;
#endif
				error''', '''#endif
				error'''),
    ('ScriptcScript.cs', 'r * 65536', 'r * 65535'),
    ('ScriptcScript.cs', 'if (r == Undefined) return -1;', 'if (r == Undefined) return 0;'),
    ('ScriptcScript.cs', "case 'T': return true;", "case 'T': return false;"),
    ('ScriptcScript.cs', 'IsBroken = !ended;', ''),
    ('ScriptcScript.cs', 'for (int i = 0; i <= count; i++) free.Call(a[2 * i]);', ''),
]
work = tempfile.mkdtemp(); env = dict(os.environ, DOTNET_NOLOGO='1', DOTNET_CLI_TELEMETRY_OPTOUT='1')
def attempt(i):
    folder = os.path.join(work, str(i)); shutil.copytree(os.path.join(scripts, 'csharp'), os.path.join(folder, 'csharp')); os.makedirs(os.path.join(folder, 'values'))
    shutil.copy(os.path.join(here, 'values/Program.cs'), os.path.join(folder, 'values'))
    project = open(os.path.join(here, 'values/values.csproj')).read().replace('../../../../src/PocketWasm', core).replace('../../csharp', '../csharp')
    open(os.path.join(folder, 'values/values.csproj'), 'w').write(project)
    if i >= 0:
        name, old, new = faults[i]; path = os.path.join(folder, 'csharp', name); text = open(path).read()
        if len(find(text, old)) != 1: return f'the code of the fault stands there {len(find(text, old))} times'
        open(path, 'w').write(replace(text, old, new))
    r = subprocess.run(['dotnet', 'build', os.path.join(folder, 'values'), '-c', 'Release', '-v', 'q', '-clp:NoSummary', '-o', os.path.join(folder, 'out')], capture_output=True, text=True, env=env)
    if r.returncode: return 'does not build: ' + ''.join(re.findall('error .*', r.stdout)[:1])
    try: r = subprocess.run(['dotnet', os.path.join(folder, 'out/values.dll')] + [os.path.abspath(f) for f in sys.argv[1:]], capture_output=True, text=True, timeout=120)
    except subprocess.TimeoutExpired: return 'seen'
    return 'seen' if r.returncode else 'NOT SEEN'
if attempt(-1) != 'NOT SEEN': sys.exit('the tests fail without a fault')
with ThreadPoolExecutor(int(os.environ.get('JOBS', '3'))) as pool: results = list(pool.map(attempt, range(len(faults))))
shutil.rmtree(work)
for (name, old, new), r in zip(faults, results):
    if r != 'seen': print(f'{r}: {name}: {old} -> {new}')
print(f'{results.count("seen")} of {len(faults)} faults seen'); sys.exit(results.count('seen') != len(faults))
