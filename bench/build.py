#!/usr/bin/env python3
"""build.py IL2CPP_DIR CPP_DIR OUT RUNTIME {x64|arm64} [CROSS_ROOT]: il2cpp's C++ and libil2cpp with clang. The program is OUT/app.

IL2CPP_DIR: Unity's Editor/Data/il2cpp. CPP_DIR: what `il2cpp --convert-to-cpp` wrote. RUNTIME: the folder for the compiled libil2cpp,
which all programs with the same flags share. CROSS_ROOT, for arm64: a folder with the unpacked packages of the arm64 cross compiler (arm64.sh).
OPT: -O3 or Android's -Os. ORDER: a number, for the functions in another order. JOBS: compilers at once, all cores without it. HEAP: a file of C in the place of the garbage collector (test/Sanitizers). FLAGS, LINK: more for the compiler and for the linker, as a game can give them in PlayerSettings.SetAdditionalIl2CppArgs.
What il2cpp made of .NET and UnityEngine is the same file in many programs, so its object stays in the folder objects beside RUNTIME, under the hash of all that goes into it. That is four fifths of the time.
The flags are those that Unity 6000.0.85f1 gives clang for a Release build on Linux x64 with the incremental collector, its default. Needs ninja, clang, lld.

From moonsharp's src/DevTools/Research/UnityLocal/il2cpp/build.py; new here: the shared folder for libil2cpp.
"""
import contextlib
import fcntl
import hashlib
import os
from pathlib import Path
import re
import shutil
import subprocess
import sys
import time

here = Path(__file__).resolve().parent
il2cpp, cpp, out, runtime = (Path(p).resolve() for p in sys.argv[1:5])
arch = sys.argv[5]
lib = il2cpp / "libil2cpp"
gc = il2cpp / "external/bdwgc"

if arch == "arm64":
    root = Path(sys.argv[6]).resolve()
    machine = "--target=aarch64-linux-gnu --gcc-toolchain=%s/usr --sysroot=%s" % (root, root)
else:
    machine = "--target=x86_64-linux-gnu -msse2 -mcx16"

common = ("-w -fvisibility=hidden " + os.environ.get("OPT", "-O3") + " " + os.environ.get("FLAGS", "") + " -fPIC -fno-strict-overflow -ffunction-sections -fdata-sections -fmessage-length=0 "
          # libil2cpp has functions without code (ResolveType). At no size they share the address of the next function and can
          # hide its unwind entry: an exception through that one ends the process. A call of one stops the program.
          "-mllvm -trap-unreachable "
          "-pthread -D_FILE_OFFSET_BITS=64 -DNDEBUG -D_GNU_SOURCE -DLINUX -D__STDC_FORMAT_MACROS "
          "-DIL2CPP_ENABLE_WRITE_BARRIERS=1 -DIL2CPP_INCREMENTAL_TIME_SLICE=3 ") + machine
headers = ("-fexceptions -DBASELIB_INLINE_NAMESPACE=il2cpp_baselib -DIL2CPP_MONO_DEBUGGER_DISABLED -DRUNTIME_IL2CPP "
           + " ".join("-I%s" % d for d in (lib / "pch", lib, il2cpp / "external/baselib/Include",
                                           il2cpp / "external/baselib/Platforms/Linux/Include",
                                           lib / "os/ClassLibraryPAL/brotli/include")))
flags = {
    "generated": "-DHAVE_BDWGC_GC -I%s %s" % (cpp, headers),
    "libil2cpp": "-DGC_NOT_DLL -DIL2CPP_DEFAULT_DATA_DIR_PATH=Data -I%s/include %s" % (gc, headers),
    "gc": "-fexceptions -DGC_NOT_DLL -DHAVE_BOEHM_GC -DDEFAULT_GC_NAME=\\\"BDWGC\\\" -DALL_INTERIOR_POINTERS=1 "
          "-DGC_GCJ_SUPPORT=1 -DJAVA_FINALIZATION=1 -DNO_EXECUTE_PERMISSION=1 -DGC_NO_THREADS_DISCOVERY=1 "
          "-DIGNORE_DYNAMIC_LOADING=1 -DGC_DONT_REGISTER_MAIN_STATIC_DATA=1 -DGC_VERSION_MAJOR=7 -DGC_VERSION_MINOR=7 "
          "-DGC_VERSION_MICRO=0 -DGC_THREADS=1 -DUSE_MMAP=1 -DUSE_MUNMAP=1 -I%s/libatomic_ops/src -I%s/include" % (gc, gc),
    "zlib": "",
}
# Unity has baselib for x64 only as machine code, and ThreadSanitizer has to see its locks.
own_baselib = arch == "arm64" or "-fsanitize=thread" in common
sources = {
    "libil2cpp": sorted(f for s in ("*.cpp", "*.c") for f in lib.rglob(s) if "pch" not in f.parts)
                 + ([here / "hosts/Baselib.cpp"] if own_baselib else []),
    "gc": [Path(os.environ["HEAP"])] if os.environ.get("HEAP") else [gc / "extra/gc.c", gc / "extra/krait_signal_handler.c"],
    "zlib": sorted((il2cpp / "external/zlib").glob("*.c")),
}
order = os.environ.get("ORDER", "0")
shuffle = "-Wl,--shuffle-sections=il2cpp=%s -Wl,--shuffle-sections=.text*=%s" % (order, order) if order != "0" else ""
baselib = "" if own_baselib else il2cpp / "build/baselib/release_linux64/baselib.a"
rules = ["rule cc\n  command = clang -c -MD -MF $out.d $flags $in -o $out\n  depfile = $out.d\n  deps = gcc",
         "rule cxx\n  command = clang++ -std=c++17 -fno-rtti -c -MD -MF $out.d $flags $in -o $out\n  depfile = $out.d\n  deps = gcc",
         "rule header\n  command = clang++ -std=c++17 -fno-rtti -x c++-header -MD -MF $out.d $flags $in -o $out\n  depfile = $out.d\n  deps = gcc",
         "rule link\n  command = clang++ %s -rdynamic -fuse-ld=lld %s -pie -pthread -Wl,--gc-sections -Wl,--no-undefined %s "
         "%s @$out.rsp %s -ldl -lm -lrt -o $out\n  rspfile = $out.rsp\n  rspfile_content = $in" % (machine, shuffle, os.environ.get("LINK", ""), "" if "-fsanitize" in common else "-Wl,--exclude-libs,ALL", baselib)]


def compiled(folder, files_by_kind):
    """The objects in a folder and the lines that make them."""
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
    code = subprocess.run(["ninja", "-C", str(folder)] + (["-j", os.environ["JOBS"]] if os.environ.get("JOBS") else [])).returncode
    if code != 0:
        sys.exit(code)


def kept(files):
    """{file: its object in the folder objects, there or not yet} for the C++ of .NET, Unity and generic types, the large files that programs share."""
    folder = runtime.parent / "objects"
    folder.mkdir(exist_ok=True)
    for old in folder.iterdir():
        # A program beside this one can give a file its name, or clear it away, between the two lines.
        with contextlib.suppress(FileNotFoundError):
            if old.stat().st_mtime < time.time() - 14 * 86400:
                old.unlink()
    clang = subprocess.run(["clang++", "--version"], check=True, capture_output=True).stdout
    # The headers that il2cpp writes beside the C++ go into all of it, and the paths of this program do not.
    base = hashlib.sha256(clang + (common + flags["generated"]).replace(str(cpp), "").encode())
    for h in sorted(f for f in cpp.rglob("*") if f.is_file() and f.suffix not in (".c", ".cpp")):
        base.update(h.name.encode() + h.read_bytes())
    r = {}
    for f in files:
        if re.match(r"(mscorlib|System|Mono|UnityEngine|Generics|GenericMethods)[\w.]*\.cpp$", f.name):
            one = base.copy()
            one.update(f.name.encode() + f.read_bytes())
            r[f] = folder / (one.hexdigest()[:40] + ".o")
    return r


shared, lines = compiled(runtime, sources)
runtime.mkdir(parents=True, exist_ok=True)
with open(runtime / "lock", "w") as lock:
    # Two programs at one time would both write into this folder.
    fcntl.flock(lock, fcntl.LOCK_EX)
    # The header with which all of il2cpp's C++ begins, read once for all programs: a quarter of a second for each file.
    header = "build %s: header %s\n  flags = %s %s" % (runtime / "pch-cpp.pch", lib / "pch/pch-cpp.hpp", common, flags["generated"].replace("-I%s " % cpp, ""))
    ninja(runtime, lines + [header])
files = sorted(cpp.glob("*.cpp")) + sorted(cpp.glob("*.c")) + [here / "hosts/phone.c"]
keep = kept(files)
there = {f: o for f, o in keep.items() if o.exists()}
own, lines = [], []
for f in files:  # in this order into the program, wherever the object is
    if f in there:
        os.utime(there[f])
        own.append(str(there[f]))
    else:
        o, line = compiled(out, {"generated": [f]})
        if f.suffix == ".cpp" and '#include "pch-cpp.hpp"' in f.read_text(encoding="utf-8-sig", errors="replace")[:200]:
            line = [one + " -include-pch %s" % (runtime / "pch-cpp.pch") for one in line]
        own += o
        lines += line
ninja(out, lines + ["build %s: link %s" % (out / "app", " ".join(own + shared))])
for f, o in keep.items():
    if f not in there:
        new = o.with_suffix(".%d" % os.getpid())
        shutil.copyfile(out / "obj/generated" / (f.name + ".o"), new)
        os.replace(new, o)
