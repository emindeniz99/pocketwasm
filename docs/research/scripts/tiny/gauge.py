"""gauge.py NAME...: a steady estimate of what each program adds, zipped, at Minimal and High, for steps of 50 bytes and more. NAME: of build.sh. The first one is the base.

The size of the whole zipped program jumps by up to 3 KB when nothing but addresses moved. So this takes our code before the linker, where addresses are zero, and adds a price for each address (1.9 bytes) and each function (45: its rows in the tables of il2cpp and for unwinding), 0.37 for a byte of code of .NET, and the metadata as it is.
The two prices are fitted to ten programs whose size was between 113 and 131 KB; the estimate was off by up to 1.3 KB, most of it jumps of the real one.
"""
import sys

from programs import functions, metadata, objects, zipped

for level in ("Minimal", "Experimental"):
    none, first = functions("none", level), None
    for name in sys.argv[1:]:
        code, tables, addresses = objects(name, level)
        all_functions = functions(name, level)
        count = sum(1 for f in all_functions if f not in none)
        others = max(0, sum((all_functions - none).values()) - sum((none - all_functions).values()) - len(code))
        rows = metadata(name, level) - metadata("none", level)
        about = round(zipped(code) + zipped(tables) + 1.9 * addresses + 45 * count + 0.37 * others + rows)
        first = first or about
        print("%-8s %-14s about %d (%+d): code %d, exception tables %d, addresses %d, functions %d, code of .NET %d, metadata %d" % (
            "High" if level != "Minimal" else level, name, about, about - first, zipped(code), zipped(tables), addresses, count, others, rows))
