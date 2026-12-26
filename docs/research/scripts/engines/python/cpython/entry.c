// CPython for C#: start once, then run texts. Its library stands in the module as compiled code (library.py), so it wants no files.
#include <Python.h>
#define Export(name) __attribute__((export_name(name)))

extern const struct _frozen library[];

// What scripts of a game use, imported at the start: with tools/started that costs the game nothing.
static const char usual[] = "import bisect, collections, contextlib, copy, dataclasses, datetime, enum, functools, heapq, itertools, json, math, random, re, string, textwrap, traceback, typing\n";

// Python's own files for output ask WASI what kind of file it is. This only writes.
static const char output[] =
    "import sys, posix\n"
    "class Out:\n"
    "    encoding, errors = 'utf-8', 'replace'\n"
    "    def __init__(self, to): self.to, self.put = to, posix.write\n"
    "    def write(self, s):\n"
    "        b = s.encode('utf-8', 'replace')\n"
    "        while b: b = b[self.put(self.to, b):]\n"
    "        return len(s)\n"
    "    def flush(self): pass\n"
    "    def isatty(self): return False\n"
    "sys.stdout, sys.stderr = Out(1), Out(2)\n"
    "del Out, posix\n";

Export("start") int start(int modules) {
  PyConfig config;
  PyImport_FrozenModules = library;
  PyConfig_InitIsolatedConfig(&config);
  config.site_import = 0;
  config.write_bytecode = 0;
  config.pathconfig_warnings = 0;
  config.module_search_paths_set = 1;
  config.buffered_stdio = 0;
  // The order of a set of texts is the same on each device.
  config.use_hash_seed = 1;
  config.hash_seed = 0;
  PyStatus status = PyConfig_SetString(&config, &config.program_name, L"game");
  if (!PyStatus_Exception(status)) status = PyConfig_SetString(&config, &config.stdlib_dir, L"");
  if (!PyStatus_Exception(status)) status = Py_InitializeFromConfig(&config);
  PyConfig_Clear(&config);
  if (PyStatus_Exception(status)) Py_ExitStatusException(status);
  if (PyRun_SimpleString(output)) return -1;
  return modules ? PyRun_SimpleString(usual) : 0;
}

// Room for so many bytes.
Export("room") char *room(int size) {
  static char *last;
  return last = realloc(last, size);
}

// Runs a text of UTF-8 with a 0 behind it, in the module __main__. An error goes to stderr. 0: it came to its end.
Export("run") int run(const char *text) { return PyRun_SimpleString(text); }

int main(void) { return 0; }
