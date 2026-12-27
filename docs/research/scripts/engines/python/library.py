# Runs in the CPython for WASI itself, for its compiled files fit no other: python library.py OUT.zip. Its library with the modules that a game's script may want, compiled and without texts for people, as one file.
import io
import marshal
import importlib.util
import sys
import zipfile

WANTED = """
__future__ _collections_abc _opcode_metadata _py_warnings _pydecimal _sitebuiltins _weakrefset abc annotationlib ast base64 bisect codeop codecs collections/__init__ contextlib contextvars copy copyreg
dataclasses datetime decimal dis encodings/__init__ encodings/aliases encodings/ascii encodings/latin_1 encodings/utf_8 encodings/cp437 enum fractions functools genericpath hashlib heapq
importlib/__init__ importlib/_abc importlib/_bootstrap importlib/_bootstrap_external importlib/machinery importlib/util inspect io json/__init__ json/decoder json/encoder json/scanner keyword linecache
fnmatch glob numbers opcode operator os pathlib/__init__ pathlib/_os posixpath random re/__init__ re/_casefix re/_compiler re/_constants re/_parser reprlib site stat statistics string/__init__ struct textwrap token tokenize traceback types typing
warnings weakref
""".split()

with zipfile.ZipFile(sys.argv[1], "w") as to:
    for name in WANTED:
        for folder in sys.path:
            try:
                source = zipfile.ZipFile(folder).read(name + ".py") if folder.endswith(".zip") else open(folder + "/" + name + ".py", "rb").read()
                break
            except (OSError, KeyError):
                pass
        else:
            print("not there:", name)
            continue
        code = compile(source, name + ".py", "exec", optimize=2, dont_inherit=True)
        to.writestr(zipfile.ZipInfo(name + ".pyc"), importlib.util.MAGIC_NUMBER + b"\1\0\0\0" + importlib.util.source_hash(source) + marshal.dumps(code))
