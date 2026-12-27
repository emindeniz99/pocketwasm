"""diff.py A B: which functions of machine code changed their size from A to B, in bytes that are not zipped. Names of build.sh, at Minimal."""
import sys

from programs import functions

a, b = map(functions, sys.argv[1:])
for change, name in sorted((b[f] - a[f], f) for f in a | b if a[f] != b[f]):
    print("%+6d %6d %s" % (change, a[name], name))
