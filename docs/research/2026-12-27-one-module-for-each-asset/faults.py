#!/usr/bin/env python3
"""faults.py: plants wrong ways to share a module between copies of an asset, one at a time, in a copy of the project, and says whether unity/Check/Program.cs notices each. Ends with 1 when one gets through. Needs what unity/check.sh needs."""
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile

project = Path(__file__).resolve().parents[3]
sys.path.insert(0, str(project / "tools"))
from find_code import replace  # noqa: E402

FILE, COMPONENT = "unity/Components/WasmFile.cs", "unity/Components/WasmBehaviour.cs"
FAULTS = [  # What, the file, what stands there, what stands there instead, the ticks.
    ("nothing", FILE, "module = new Module(bytes, !isChecked);", "module = new Module(bytes, !isChecked);", ""),
    ("each copy reads the asset again", COMPONENT, "Begin(Asset.Module);\n#endif", "Begin(new Module(Asset.bytes, !Asset.isChecked));\n#endif", ""),
    ("an import leaves the old module", FILE, "module == null || read != bytes", "module == null", ""),
    ("all assets share one module", FILE, "if (module == null || read != bytes) { module = new Module(bytes, !isChecked); read = bytes; } return module;",
     "if (read != bytes) all = all ?? new Module(bytes, !isChecked); read = bytes; return module = all; } } static Module all; byte[] Unused { get { return read;", ""),
    ("assets with the same bytes share one", FILE, "if (module == null || read != bytes) { module = new Module(bytes, !isChecked); read = bytes; } return module;",
     "string key = Convert.ToBase64String(bytes); if (!All.TryGetValue(key, out module)) All[key] = module = new Module(bytes, !isChecked); read = bytes; return module; } } static readonly System.Collections.Generic.Dictionary<string, Module> All = new System.Collections.Generic.Dictionary<string, Module>(); byte[] Unused { get { return read;", ""),
    ("a file that is wrong is kept", FILE, "module = new Module(bytes, !isChecked); read = bytes;", "read = bytes; module = new Module(bytes, !isChecked);", ""),
    ("a Make takes the browser's engine for all copies", COMPONENT, "Make == null ? Asset.Module : new Module(Asset.bytes, !Asset.isChecked)", "Asset.Module", "WASM_BROWSER"),
]


def main():
    bad = 0
    with tempfile.TemporaryDirectory() as folder:
        work = Path(folder) / "project"
        shutil.copytree(project, work, ignore=shutil.ignore_patterns("obj", "bin", "node_modules", "research"))
        modules = Path(folder) / "modules"
        subprocess.run([work / "unity/Check/make.sh", modules], check=True, capture_output=True)
        for i, (what, file, old, new, ticks) in enumerate(FAULTS):
            text = (work / file).read_text()
            (work / file).write_text(replace(text, old, new, once=False))
            out = Path(folder) / str(i)
            (out / "run").mkdir(parents=True)
            subprocess.run([work / "unity/stage.sh", out / "package", out / "package.zip"], check=True, capture_output=True)
            made = subprocess.run(["dotnet", "build", work / "unity/Check", "-c", "Release", "-nologo", "-v", "q", "-clp:NoSummary", "-p:Package=%s" % (out / "package"), "-p:Editor=false", "-p:Ticks=" + ticks, "-p:BaseIntermediateOutputPath=%s/obj/" % out, "-o", out / "bin"], capture_output=True, text=True)
            if made.returncode:
                print("DOES NOT COMPILE  %s: %s" % (what, next((x for x in made.stdout.split("\n") if "error" in x), "")[:200]))
                bad = 1
            else:
                said = subprocess.run(["dotnet", out / "bin/check.dll", out / "package", modules], cwd=out / "run", capture_output=True, text=True, timeout=300)
                noticed = [x[7:] for x in said.stdout.split("\n") if x.startswith("FAILED ")]
                right = bool(noticed) == (i > 0)
                bad |= not right
                print("%-16s  %s%s" % ("right" if i == 0 and right else "noticed" if right else "WRONG", what, ": " + noticed[0] if noticed else ""), flush=True)
            (work / file).write_text(text)
    return bad


sys.exit(main())
