# Modules of the library that are Python and stand in the file, compiled.
for one in ("bisect", "collections", "collections-defaultdict", "contextlib", "copy", "datetime", "functools", "heapq", "itertools", "operator", "string", "textwrap", "traceback"):
    require(one)
freeze("lib")
