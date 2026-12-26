#!/usr/bin/env python3
"""web.py DATA CPP OUT RUNTIME [new]: the C++ that il2cpp wrote for WebGL, and libil2cpp, with Unity's own emscripten. OUT/app.js and OUT/app.wasm are the program, without Unity's engine and without its loader.

DATA: Unity's Editor/Data with PlaybackEngines/WebGLSupport (web.sh). CPP: what `il2cpp --convert-to-cpp --platform=WebGL` wrote. RUNTIME: the folder for the compiled libil2cpp, which all programs share.
new: exceptions, vectors and conversions of WebAssembly itself, as "Target WebAssembly 2023" of the player settings. Without it exceptions go through JavaScript.
OPT: -O3 or -Oz. The flags come from the names in Unity's build program and from its documentation, not from a log of the editor; so a size here is near that of a game and not the same.
Nothing of DATA, OUT and RUNTIME may be published.
"""
import os
from pathlib import Path
import subprocess
import sys

data, cpp, out, runtime = (Path(p).resolve() for p in sys.argv[1:5])
new = "new" in sys.argv[5:]
il2cpp, web = data / "il2cpp", data / "PlaybackEngines/WebGLSupport"
lib, gc, sdk = il2cpp / "libil2cpp", il2cpp / "external/bdwgc", web / "BuildTools/Emscripten"
cache = runtime.parent / ("emscripten-" + data.name)
cache.mkdir(parents=True, exist_ok=True)
node = subprocess.run(["sh", "-c", "command -v node"], capture_output=True, text=True).stdout.strip()
(cache / "config").write_text("LLVM_ROOT = '%s'\nBINARYEN_ROOT = '%s'\nNODE_JS = '%s'\nCACHE = '%s'\n" % (sdk / "llvm", sdk / "binaryen", node, cache / "cache"))
os.environ["EM_CONFIG"] = str(cache / "config")
os.environ["EMCC_SKIP_SANITY_CHECK"] = "1"

throws = "-fwasm-exceptions -sSUPPORT_LONGJMP=wasm" if new else "-fexceptions"
common = ("-w -fvisibility=hidden " + os.environ.get("OPT", "-O3") + " -fno-strict-overflow -ffunction-sections -fdata-sections -fno-unwind-tables -fno-threadsafe-statics -DNDEBUG -D__STDC_FORMAT_MACROS "
          "-DIL2CPP_ENABLE_WRITE_BARRIERS=0 " + throws + (" -mbulk-memory -mnontrapping-fptoint -msimd128 -msse4.2" if new else ""))
headers = ("-DBASELIB_INLINE_NAMESPACE=il2cpp_baselib -DIL2CPP_MONO_DEBUGGER_DISABLED -DRUNTIME_IL2CPP "
           + " ".join("-I%s" % d for d in (lib / "pch", lib, il2cpp / "external/baselib/Include", il2cpp / "external/baselib/Platforms/WebGL/Include", lib / "os/ClassLibraryPAL/brotli/include")))
flags = {
    # A collector cannot see the variables of WebAssembly, so Unity lets it work between two frames only. Here all is one run.
    "generated": "-DHAVE_BDWGC_GC -DIL2CPP_DISABLE_GC=1 -I%s %s" % (cpp, headers),
    "libil2cpp": "-DGC_NOT_DLL -DIL2CPP_DEFAULT_DATA_DIR_PATH=Data -I%s/include %s" % (gc, headers),
    "gc": "-DGC_NOT_DLL -DHAVE_BOEHM_GC -DDEFAULT_GC_NAME=\\\"BDWGC\\\" -DALL_INTERIOR_POINTERS=1 -DGC_GCJ_SUPPORT=1 -DJAVA_FINALIZATION=1 -DNO_EXECUTE_PERMISSION=1 "
          "-DGC_NO_THREADS_DISCOVERY=1 -DIGNORE_DYNAMIC_LOADING=1 -DGC_DONT_REGISTER_MAIN_STATIC_DATA=1 -DGC_VERSION_MAJOR=7 -DGC_VERSION_MINOR=7 -DGC_VERSION_MICRO=0 -I%s/libatomic_ops/src -I%s/include" % (gc, gc),
    "zlib": "",
}
sources = {"libil2cpp": sorted(f for s in ("*.cpp", "*.c") for f in lib.rglob(s) if "pch" not in f.parts), "gc": [gc / "extra/gc.c"], "zlib": sorted((il2cpp / "external/zlib").glob("*.c"))}
baselib = web / "Variations" / ("nondevelopment_wasm23" if new else "nondevelopment") / "baselib.a"
em = "%s %s/emscripten/" % (sys.executable, sdk)
# As much as Unity's documentation says for memory. STACK: the stack in memory; what a browser gives to calls is another one, which no flag changes.
link = os.environ.get("LINK", "") + (" -sALLOW_MEMORY_GROWTH=1 -sINITIAL_MEMORY=64MB -sMAXIMUM_MEMORY=4GB -sSTACK_SIZE=%s -sEXIT_RUNTIME=1 -sENVIRONMENT=web,worker,node,shell -sINVOKE_RUN=0 -sFORCE_FILESYSTEM=1 "
       "-sEXPORTED_RUNTIME_METHODS=callMain,FS -sWASM_BIGINT=%d -sERROR_ON_UNDEFINED_SYMBOLS=0 -sMODULARIZE=1 -sEXPORT_NAME=makeApp" % (os.environ.get("STACK", "5MB"), new))
rules = ["rule cc\n  command = %semcc.py -c -MD -MF $out.d $flags $in -o $out\n  depfile = $out.d\n  deps = gcc" % em,
         "rule cxx\n  command = %sem++.py -std=c++17 -fno-rtti -c -MD -MF $out.d $flags $in -o $out\n  depfile = $out.d\n  deps = gcc" % em,
         "rule link\n  command = %sem++.py %s %s %s @$out.rsp %s -o $out\n  rspfile = $out.rsp\n  rspfile_content = $in" % (em, os.environ.get("OPT", "-O3"), throws, link, baselib)]


def compiled(folder, files_by_kind):
    objects, lines = [], []
    for kind, files in files_by_kind.items():
        for f in files:
            obj = folder / "obj" / (str(f.relative_to(il2cpp) if il2cpp in f.parents else Path(kind) / f.name).replace(" ", "_") + ".o")
            objects.append(str(obj))
            lines.append("build %s: %s %s\n  flags = %s %s" % (obj, "cc" if f.suffix == ".c" else "cxx", str(f).replace(" ", "$ "), common, flags[kind]))
    return objects, lines


def ninja(folder, lines):
    folder.mkdir(parents=True, exist_ok=True)
    (folder / "build.ninja").write_text("\n".join(rules + lines) + "\n")
    code = subprocess.run(["ninja", "-C", str(folder)] + os.environ.get("NINJA", "").split()).returncode
    if code != 0:
        sys.exit(code)


shared, lines = compiled(runtime, sources)
ninja(runtime, lines)
own, lines = compiled(out, {"generated": sorted(cpp.glob("*.cpp")) + sorted(cpp.glob("*.c"))})
ninja(out, lines + ["build %s: link %s" % (out / "app.js", " ".join(own + shared))])
