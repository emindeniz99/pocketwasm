"""library.py OUT.c MODULES...: modules of the library as compiled code in C, for PyImport_FrozenModules. Runs in the CPython that fits: another version has other code."""
import importlib.util
import marshal
import sys

with open(sys.argv[1], "w") as to:
    to.write("#include <Python.h>\n")
    rows = []
    for name in sys.argv[2:]:
        spec = importlib.util.find_spec(name)
        # CPython has some in itself already.
        if spec.origin in ("frozen", "built-in"):
            continue
        with open(spec.origin, "rb") as f:
            code = marshal.dumps(compile(f.read(), name.replace(".", "/") + ".py", "exec", optimize=2, dont_inherit=True))
        c = "m_" + name.replace(".", "_")
        to.write("static const unsigned char %s[] = {%s};\n" % (c, ",".join(map(str, code))))
        rows.append('{"%s", %s, sizeof %s, %d},' % (name, c, c, spec.submodule_search_locations is not None))
    to.write("const struct _frozen library[] = {\n%s\n{0}};\n" % "\n".join(rows))
