// python.c: the game's classes in CPython 3.15. build.sh in this folder compiles it with CPython's source. The library stands in the module as compiled code (library.py), so there are no files.
// Scripts share the module __main__. One that waits for an answer of the game writes "await", also outside of a function, and other scripts go on.
#define Py_BUILD_CORE 1
#include <Python.h>
#include <stdlib.h>
#include <string.h>
#include "pycore_ast.h"
#include "pycore_compile.h"
#include "pycore_genobject.h"
#include "pycore_namespace.h"
#include "pycore_parser.h"
#include "pycore_pyarena.h"
#define GUEST_REALLOC realloc
#include "../guest.h"

extern struct _frozen library[];

// What scripts of a game use. The start imports it, and after tools/started that costs the game nothing.
static const char usual[] = "import bisect, collections, contextlib, copy, dataclasses, datetime, enum, functools, heapq, itertools, json, math, random, re, string, textwrap, typing";

// The globals of all scripts, the answers that did not come yet by their number, the names of the scripts, the class of errors that the game throws.
static PyObject *scripts, *waiting, *files, *game_error;
static PyTypeObject **classes, *answer_type;
// For each member of g_members, when it is a field.
static PyObject **names;
static int is_ready;

// times: how often C# sent it since this one is there. turn: that of guest_forget.
struct object { PyObject_HEAD int number, type, times, turn; };

// An object from before a saved state names nobody, and a script can still have it.
static int turn;

// The script's object for each number. They do not count as a reference: the object takes itself out.
static struct object **live;
static int live_size;

static PyObject *push(int *at);

// ---- names. What Python has for itself gets a _ behind it, as Python's own style has it: game.raise_().

static int is_word(const char *name, size_t length) {
    static const char words[] = " False None True and as assert async await break class continue def del elif else except finally for from global if import in is lambda nonlocal not or pass raise return try while with yield ";
    for (const char *w = words; (w = memmem(w, strlen(w), name, length)); w++) if (w[-1] == ' ' && w[length] == ' ' && !memchr(name, ' ', length)) return length > 0;
    return 0;
}

static const char *name_of(const char *name) {
    size_t n = strlen(name);
    if (!is_word(name, n)) return name;
    char *r = malloc(n + 2);
    if (!r) __builtin_trap();
    memcpy(r, name, n); r[n] = '_'; r[n + 1] = 0;
    return r;
}

// ---- objects

static int number_of(struct object *o) { return o->turn == turn || o->number <= g_root_count ? o->number : 0; }

static void object_end(PyObject *x) {
    struct object *o = (struct object *)x;
    PyTypeObject *type = Py_TYPE(x);
    if (number_of(o)) { if (o->number < live_size && live[o->number] == o) live[o->number] = NULL; guest_drop(o->number, o->times); }
    type->tp_free(x);
    Py_DECREF(type);
}

static PyObject *push_object(int number, int type) {
    if (number >= live_size) {
        int size = number * 2 + 64;
        struct object **more = realloc(live, size * sizeof *live);
        if (!more) return PyErr_NoMemory();
        memset(more + live_size, 0, (size - live_size) * sizeof *live);
        live = more; live_size = size;
    }
    if (live[number]) { live[number]->times++; return Py_NewRef((PyObject *)live[number]); }
    struct object *o = (struct object *)classes[type]->tp_alloc(classes[type], 0);
    if (!o) return NULL;
    o->number = number; o->type = type; o->times = 1; o->turn = turn;
    return (PyObject *)(live[number] = o);
}

static struct object *object_of(PyObject *x) { return Py_TYPE(x)->tp_dealloc == object_end ? (struct object *)x : NULL; }

static PyObject *object_repr(PyObject *x) { return PyUnicode_FromString(g_types[((struct object *)x)->type].name); }

// ---- values. Nothing here runs a function of a script: what a class says about its fields does not count, only the fields.

static const char *put(PyObject *x, int deep);

// is_dict: its keys are what they are. Else a name like from_ loses what name_of gave it.
static const char *put_fields(PyObject *fields, int is_dict, int deep) {
    PyObject *key, *value;
    Py_ssize_t place = 0, length;
    int at = g_used, count = 0;
    g_put_head(G_RECORD, 0);
    for (; PyDict_Next(fields, &place, &key, &value); count++) {
        const char *s = PyUnicode_Check(key) ? PyUnicode_AsUTF8AndSize(key, &length) : NULL;
        if (!s) { PyErr_Clear(); return "a dict for the game has a key that is no text"; }
        if (!is_dict && length && s[length - 1] == '_' && is_word(s, length - 1)) length--;
        g_put_text(G_TEXT, s, length);
        const char *bad = put(value, deep + 1);
        if (bad) return bad;
    }
    g_set(at + 1, count);
    return NULL;
}

static const char *put(PyObject *x, int deep) {
    Py_ssize_t length;
    struct object *o;
    if (deep > G_DEEP) return "a value for the game is nested more than 100 deep";
    if (x == Py_None) { g_put(G_NULL); return NULL; }
    if (PyBool_Check(x)) { g_put(x == Py_True ? G_TRUE : G_FALSE); return NULL; }
    if (PyLong_Check(x)) {
        int large;
        long long n = PyLong_AsLongLongAndOverflow(x, &large);
        if (large) return "a whole number for the game needs more than 64 bits";
        g_put_long(n);
        return NULL;
    }
    if (PyFloat_Check(x)) { g_put_float(PyFloat_AS_DOUBLE(x)); return NULL; }
    if (PyUnicode_Check(x)) {
        const char *s = PyUnicode_AsUTF8AndSize(x, &length);
        if (!s) { PyErr_Clear(); return "a text for the game has half a letter in it"; }
        g_put_text(G_TEXT, s, length);
        return NULL;
    }
    if (PyBytes_Check(x)) { g_put_text(G_BYTES, PyBytes_AS_STRING(x), PyBytes_GET_SIZE(x)); return NULL; }
    if (PyByteArray_Check(x)) { g_put_text(G_BYTES, PyByteArray_AS_STRING(x), PyByteArray_GET_SIZE(x)); return NULL; }
    if ((o = object_of(x))) {
        if (!number_of(o)) return "the game has let go of this object";
        g_put_head(G_OBJECT, o->number);
        return NULL;
    }
    if (PyList_Check(x) || PyTuple_Check(x)) {
        length = Py_SIZE(x);
        if (length > 0x3fffffff) return "a list for the game is too long";
        g_put_head(G_LIST, (int)length);
        for (Py_ssize_t i = 0; i < length; i++) {
            const char *bad = put(PyList_Check(x) ? PyList_GET_ITEM(x, i) : PyTuple_GET_ITEM(x, i), deep + 1);
            if (bad) return bad;
        }
        return NULL;
    }
    if (PyDict_Check(x)) return put_fields(x, 1, deep);
    if (PyCoro_CheckExact(x) || Py_TYPE(x) == answer_type) return "an answer that did not come yet cannot go to the game: write await";
    if (PyCallable_Check(x)) return PyType_Check(x) ? "a class cannot go to the game" : "a function cannot go to the game";
    if (PyModule_Check(x)) return "a module cannot go to the game";
    if (PyAnySet_Check(x)) return "a set cannot go to the game: make a list of it";
    // An object of a class of the script, such as a dataclass: its fields.
    PyObject *fields = PyObject_GenericGetDict(x, NULL);
    if (!fields) { PyErr_Clear(); return "an object of this kind cannot go to the game"; }
    const char *bad = put_fields(fields, 0, deep);
    Py_DECREF(fields);
    return bad;
}

static PyObject *push(int *at) {
    int kind = g_bytes[(*at)++], n, text;
    switch (kind) {
    case G_NULL: Py_RETURN_NONE;
    case G_FALSE: case G_TRUE: return PyBool_FromLong(kind == G_TRUE);
    case G_WHOLE: return PyLong_FromLong(g_int(at));
    case G_LONG: return PyLong_FromLongLong(g_long(at));
    case G_FLOAT: return PyFloat_FromDouble(g_float(at));
    case G_TEXT: text = g_text(at, &n); return PyUnicode_DecodeUTF8((char *)g_bytes + text, n, "replace");
    case G_BYTES: text = g_text(at, &n); return PyBytes_FromStringAndSize((char *)g_bytes + text, n);
    case G_OBJECT: n = g_int(at); return push_object(n, g_int(at));
    case G_LIST: {
        n = g_int(at);
        PyObject *list = PyList_New(n);
        for (int i = 0; list && i < n; i++) {
            PyObject *x = push(at);
            if (x) PyList_SET_ITEM(list, i, x); else Py_CLEAR(list);
        }
        return list;
    }
    case G_RECORD: case G_SHAPE: {
        // A struct of the game has its fields behind a dot. What C# gives as a dictionary is one.
        struct g_type *t = kind == G_SHAPE ? &g_types[g_int(at)] : NULL;
        n = t ? t->count : g_int(at);
        PyObject *r = t ? _PyNamespace_New(NULL) : PyDict_New(), *fields = !r ? NULL : t ? PyObject_GenericGetDict(r, NULL) : Py_NewRef(r);
        for (int i = 0; fields && i < n; i++) {
            PyObject *key = t ? Py_NewRef(names[t->first + i]) : push(at), *x = key ? push(at) : NULL;
            if (!x || PyDict_SetItem(fields, key, x) < 0) Py_CLEAR(fields);
            Py_XDECREF(key); Py_XDECREF(x);
        }
        if (!fields) Py_CLEAR(r);
        Py_XDECREF(fields);
        return r;
    }
    default: __builtin_trap();
    }
}

// ---- answers that come later

// Of the game, or of a coroutine that create_task began. value: what came, or the error when is_bad. people: each coroutine that waits for it, and the task that it does or None.
struct answer { PyObject_HEAD PyObject *value, *people; int is_bad, is_seen; };

static void said(PyObject *error);

static struct answer *answer_new(void) {
    struct answer *a = (struct answer *)answer_type->tp_alloc(answer_type, 0);
    if (a && !(a->people = PyList_New(0))) Py_CLEAR(a);
    return a;
}

static int answer_traverse(PyObject *x, visitproc visit, void *arg) {
    struct answer *a = (struct answer *)x;
    Py_VISIT(Py_TYPE(x)); Py_VISIT(a->value); Py_VISIT(a->people);
    return 0;
}

static int answer_clear(PyObject *x) { struct answer *a = (struct answer *)x; Py_CLEAR(a->value); Py_CLEAR(a->people); return 0; }

static void answer_end(PyObject *x) {
    struct answer *a = (struct answer *)x;
    PyTypeObject *type = Py_TYPE(x);
    PyObject_GC_UnTrack(x);
    // An error that no script looked at.
    if (a->value && a->is_bad && !a->is_seen) { PyObject *old = PyErr_GetRaisedException(); said(Py_NewRef(a->value)); PyErr_SetRaisedException(old); }
    answer_clear(x);
    type->tp_free(x);
    Py_DECREF(type);
}

static PyObject *answer_await(PyObject *x) { return Py_NewRef(x); }

// "await" comes here until there is a value. Then go() below has the answer itself, and lets the coroutine rest.
static PyObject *answer_next(PyObject *x) {
    struct answer *a = (struct answer *)x;
    if (!a->value) return Py_NewRef(x);
    a->is_seen = 1;
    if (a->is_bad) PyErr_SetRaisedException(Py_NewRef(a->value)); else _PyGen_SetStopIterationValue(a->value);
    return NULL;
}

// Lets a coroutine run until it ends or waits. Gives its value, or NULL for an error. While it waits, that is None and *waits.
static PyObject *go(PyObject *run, PyObject *task, int *waits) {
    PyObject *r;
    *waits = 0;
    switch (PyIter_Send(run, Py_None, &r)) {
    case PYGEN_RETURN: return r;
    case PYGEN_ERROR: return NULL;
    default: break;
    }
    struct answer *a = (struct answer *)r;
    if (Py_TYPE(r) == answer_type && !a->value && a->people) {
        int bad = PyList_Append(a->people, run) || PyList_Append(a->people, task);
        Py_DECREF(r);
        if (bad) return NULL;
        *waits = 1;
        Py_RETURN_NONE;
    }
    Py_DECREF(r);
    PyErr_SetString(PyExc_RuntimeError, "a script can only wait for answers of the game and for its own coroutines");
    return NULL;
}

// Coroutines whose answer is there, and the tasks that they do. One after the other: 20,000 tasks that wait for each other would end the stack.
static PyObject *ready;
static int is_going;

// Takes the value, NULL for the error that is raised now, and lets everyone go on who waits.
static void settle(struct answer *a, PyObject *value) {
    if (a->value) { Py_XDECREF(value); PyErr_Clear(); return; }
    PyObject *people = a->people;
    if (!value) { value = PyErr_GetRaisedException(); a->is_bad = 1; }
    a->value = value; a->people = NULL;
    if (people && PyList_SetSlice(ready, PyList_GET_SIZE(ready), PyList_GET_SIZE(ready), people)) said(PyErr_GetRaisedException());
    Py_XDECREF(people);
    if (is_going) return;
    is_going = 1;
    for (Py_ssize_t i = 0; i + 1 < PyList_GET_SIZE(ready); i += 2) {
        PyObject *run = PyList_GET_ITEM(ready, i), *task = PyList_GET_ITEM(ready, i + 1);
        int waits;
        // A script finds the list of an answer with the module gc, and can put anything there.
        if (!PyCoro_CheckExact(run) || (task != Py_None && Py_TYPE(task) != answer_type)) continue;
        Py_INCREF(task);
        PyObject *r = go(run, task, &waits);
        if (task != Py_None && !waits) settle((struct answer *)task, r);
        else if (r) Py_DECREF(r);
        else said(PyErr_GetRaisedException());
        Py_DECREF(task);
    }
    PyList_Clear(ready);
    is_going = 0;
}

static PyObject *create_task(PyObject *no, PyObject *run) {
    // A question of the game goes on by itself already.
    if (Py_TYPE(run) == answer_type) return Py_NewRef(run);
    if (!PyCoro_CheckExact(run)) return PyErr_Format(PyExc_TypeError, "create_task takes what an async function gives when it is called");
    struct answer *a = answer_new();
    int waits;
    if (!a) return NULL;
    PyObject *r = go(run, (PyObject *)a, &waits);
    if (waits) Py_DECREF(r); else settle(a, r);
    return (PyObject *)a;
}

static PyMethodDef create_task_def = { "create_task", create_task, METH_O, NULL };

// ---- members

static PyObject *use(int object, int m, PyObject *const *arguments, Py_ssize_t count) {
    int start = g_used, at;
    for (Py_ssize_t i = 0; i < count; i++) {
        const char *bad = put(arguments[i], 0);
        if (bad) { g_used = start; PyErr_SetString(PyExc_TypeError, bad); return NULL; }
    }
    int status = g_send(object, g_members[m].number, start, &at);
    struct answer *a = NULL;
    PyObject *r;
    // A script writes "await" for a member that answers later, also when the answer is there at once.
    if (g_members[m].kind == 'a' && status != G_WRONG && !(a = answer_new())) { g_used = start; return NULL; }
    if (status == G_LATER) {
        PyObject *key = PyLong_FromLong(g_int(&at));
        if (!key || PyDict_SetItem(waiting, key, (PyObject *)a) < 0) Py_CLEAR(a);
        Py_XDECREF(key);
        g_used = start;
        return (PyObject *)a;
    }
    r = push(&at);
    g_used = start;
    if (r && status != G_GOOD) { PyErr_SetObject(status == G_BAD ? game_error : PyExc_TypeError, r); Py_CLEAR(r); }
    if (a) { settle(a, r); return (PyObject *)a; }
    return r;
}

static int self(PyObject *x, int m) {
    struct object *o = object_of(x);
    if (!o || o->type != g_members[m].type) { PyErr_Format(PyExc_TypeError, "%s is of %s, and this object is not", g_members[m].name, g_types[g_members[m].type].name); return 0; }
    if (number_of(o)) return o->number;
    PyErr_SetString(game_error, "the game has let go of this object");
    return 0;
}

static PyObject *method(PyObject *member, PyObject *const *arguments, Py_ssize_t count) {
    int m = (int)PyLong_AsLong(member);
    if (!count) return PyErr_Format(PyExc_TypeError, "%s needs its object of the game", g_members[m].name);
    int object = self(arguments[0], m);
    return object ? use(object, m, arguments + 1, count - 1) : NULL;
}

static PyMethodDef method_def = { "member", (PyCFunction)(void (*)(void))method, METH_FASTCALL, NULL };

// The numbers of both members: the one that reads below, the one that sets above, each and 1.
static PyObject *get(PyObject *x, void *both) {
    int m = ((int)(intptr_t)both & 0xffff) - 1, object;
    if (m < 0) { PyErr_SetString(PyExc_AttributeError, "a script can only set this"); return NULL; }
    return (object = self(x, m)) ? use(object, m, NULL, 0) : NULL;
}

static int set(PyObject *x, PyObject *value, void *both) {
    int m = ((int)(intptr_t)both >> 16) - 1, object;
    if (!value) { PyErr_SetString(PyExc_AttributeError, "a script cannot delete this"); return -1; }
    if (!(object = self(x, m))) return -1;
    PyObject *r = use(object, m, &value, 1);
    Py_XDECREF(r);
    return r ? 0 : -1;
}

// ---- lines that a script prints

static char *line;
static Py_ssize_t line_size, line_room;

static void line_end(void) {
    Py_ssize_t n = line_size;
    char *mine = line;
    // C# can call a script in between, which prints too.
    line = NULL; line_size = line_room = 0;
    guest_print(mine ? mine : "", (int)n);
    free(mine);
}

static PyObject *out_write(PyObject *no, PyObject *x) {
    Py_ssize_t length;
    if (!PyUnicode_Check(x)) return PyErr_Format(PyExc_TypeError, "write takes a text");
    PyObject *bytes = PyUnicode_AsEncodedString(x, "utf-8", "replace");
    if (!bytes) return NULL;
    const char *s = PyBytes_AS_STRING(bytes);
    length = PyBytes_GET_SIZE(bytes);
    for (const char *end = s + length; s < end; s++) {
        if (*s == '\n') { line_end(); continue; }
        if (line_size == line_room) { char *more = realloc(line, line_room = line_room * 2 + 256); if (!more) __builtin_trap(); line = more; }
        line[line_size++] = *s;
    }
    Py_DECREF(bytes);
    return PyLong_FromSsize_t(PyUnicode_GET_LENGTH(x));
}

static PyObject *out_flush(PyObject *no, PyObject *nothing) { Py_RETURN_NONE; }

static PyMethodDef out_methods[] = { { "write", out_write, METH_O, NULL }, { "flush", out_flush, METH_NOARGS, NULL }, { 0 } };
static struct PyModuleDef out_def = { PyModuleDef_HEAD_INIT, "game.out", NULL, -1, out_methods };

// ---- the start

// No compiled code from a script: what no compiler wrote breaks CPython, for all scripts of this engine. Text is fine for exec and eval.
static int is_ours;

static int ask_first(const char *event, PyObject *with, void *nothing) {
    if (!is_ready || is_ours || (strcmp(event, "code.__new__") && strncmp(event, "marshal.load", 12))) return 0;
    PyErr_SetString(PyExc_ValueError, "a script cannot bring compiled code");
    return -1;
}

// _imp.get_frozen_object for the modules of library, which Python loads when a script imports one. The real one also takes code from who calls it.
static PyObject *frozen;

static PyObject *frozen_of(PyObject *no, PyObject *name) {
    int was = is_ours;
    is_ours = 1;
    PyObject *r = PyObject_CallOneArg(frozen, name);
    is_ours = was;
    return r;
}

static PyMethodDef frozen_def = { "get_frozen_object", frozen_of, METH_O, NULL };

// Python and the modules that scripts use.
static int python_begin(void) {
    if (is_ready) return 1;
    PyConfig config;
    PyImport_FrozenModules = library;
    PyConfig_InitIsolatedConfig(&config);
    config.site_import = config.write_bytecode = config.pathconfig_warnings = config.install_signal_handlers = 0;
    config.module_search_paths_set = 1;
    // The order in a set of texts is the same on each device.
    config.use_hash_seed = 1;
    config.hash_seed = 0;
    PyStatus status = PyConfig_SetString(&config, &config.program_name, L"game");
    if (!PyStatus_Exception(status)) status = PyConfig_SetString(&config, &config.stdlib_dir, L"");
    if (!PyStatus_Exception(status)) status = Py_InitializeFromConfig(&config);
    PyConfig_Clear(&config);
    if (PyStatus_Exception(status)) return 0;
    PyObject *main = PyImport_AddModule("__main__"), *out = PyModule_Create(&out_def);
    if (PySys_AddAuditHook(ask_first, NULL) || !main || !out || PySys_SetObject("stdout", out) || PySys_SetObject("stderr", out) || PySys_SetObject("__stdout__", out) || PySys_SetObject("__stderr__", out)) return 0;
    scripts = Py_NewRef(PyModule_GetDict(main));
    waiting = PyDict_New(); files = PySet_New(NULL); ready = PyList_New(0);
    if (!waiting || !files || !ready) return 0;
    // The module gc shows a script what it tracks. These are not for scripts.
    PyObject_GC_UnTrack(waiting); PyObject_GC_UnTrack(files); PyObject_GC_UnTrack(ready);
    game_error = PyErr_NewExceptionWithDoc("game.GameError", "The game says no.", PyExc_Exception, NULL);
    static PyType_Slot slots[] = { { Py_tp_dealloc, answer_end }, { Py_tp_traverse, answer_traverse }, { Py_tp_clear, answer_clear }, { Py_am_await, answer_await }, { Py_tp_iter, answer_await }, { Py_tp_iternext, answer_next }, { 0 } };
    static PyType_Spec spec = { "game.Answer", sizeof(struct answer), 0, Py_TPFLAGS_DEFAULT | Py_TPFLAGS_HAVE_GC | Py_TPFLAGS_DISALLOW_INSTANTIATION | Py_TPFLAGS_IMMUTABLETYPE, slots };
    answer_type = (PyTypeObject *)PyType_FromSpec(&spec);
    if (!game_error || !answer_type || PyDict_SetItemString(scripts, "GameError", game_error)) return 0;
    PyObject *create = PyCFunction_New(&create_task_def, NULL);
    if (!create || PyDict_SetItemString(scripts, "create_task", create)) return 0;
    PyObject *imp = PyImport_ImportModule("_imp"), *mine = PyCFunction_New(&frozen_def, NULL);
    if (!imp || !mine || !(frozen = PyObject_GetAttrString(imp, "get_frozen_object")) || PyObject_SetAttrString(imp, "get_frozen_object", mine)) return 0;
    PyObject *own = PyDict_New(), *r = own ? PyRun_String(usual, Py_file_input, own, own) : NULL;
    Py_XDECREF(own); Py_XDECREF(r);
    return is_ready = r != NULL;
}

// What random drew before belongs to a start that all players share.
static int seed(void) {
    PyObject *random = PyImport_ImportModule("random"), *r = random ? PyObject_CallMethod(random, "seed", NULL) : NULL;
    Py_XDECREF(random); Py_XDECREF(r);
    return r != NULL;
}

static int engine_begin(void) { return python_begin() && seed(); }

// For tools/started, which writes the memory into a file. Python never reads the code of a module again that it has imported, and zeros need no place in the file.
GUEST_EXPORT("python_start") int python_start(void) {
    if (!python_begin()) return 0;
    PyObject *modules = PyImport_GetModuleDict();
    for (struct _frozen *one = library; one->name; one++) if (PyDict_GetItemString(modules, one->name)) memset((void *)one->code, 0, one->size);
    return 1;
}

static int engine_type(int type) {
    struct g_type *t = &g_types[type];
    PyTypeObject **all = realloc(classes, g_type_count * sizeof *classes);
    if (!all) return 0;
    classes = all;
    for (int m = t->first; m < t->first + t->count; m++) g_members[m].name = name_of(g_members[m].name);
    if (t->kind == 'r') {
        PyObject **more = realloc(names, g_member_count * sizeof *names);
        if (!more) return 0;
        names = more;
        for (int m = t->first; m < t->first + t->count; m++) if (!(names[m] = PyUnicode_InternFromString(g_members[m].name))) return 0;
        return 1;
    }
    PyGetSetDef *fields = calloc(t->count + 1, sizeof *fields);
    char *name = malloc(strlen(t->name) + 6);
    if (!fields || !name) return 0;
    strcpy(name, "game."); strcat(name, t->name);
    int count = 0;
    for (int m = t->first; m < t->first + t->count; m++) {
        char kind = g_members[m].kind;
        if (kind != 'g' && kind != 's') continue;
        int i = 0;
        while (i < count && strcmp(fields[i].name, g_members[m].name)) i++;
        if (i == count) fields[count++].name = g_members[m].name;
        fields[i].get = get;
        if (kind == 's') fields[i].set = set;
        fields[i].closure = (void *)((intptr_t)fields[i].closure | (kind == 's' ? (m + 1) << 16 : m + 1));
    }
    PyType_Slot slots[] = { { Py_tp_dealloc, object_end }, { Py_tp_repr, object_repr }, { Py_tp_getset, fields }, { 0 } };
    PyType_Spec spec = { name, sizeof(struct object), 0, Py_TPFLAGS_DEFAULT | Py_TPFLAGS_DISALLOW_INSTANTIATION, slots };
    PyObject *made = PyType_FromSpec(&spec);
    if (!made) return 0;
    for (int m = t->first; m < t->first + t->count; m++) {
        char kind = g_members[m].kind;
        if (kind != 'm' && kind != 'a') continue;
        PyObject *number = PyLong_FromLong(m), *f = number ? PyCFunction_New(&method_def, number) : NULL, *bound = f ? PyInstanceMethod_New(f) : NULL;
        int bad = !bound || PyObject_SetAttrString(made, g_members[m].name, bound);
        Py_XDECREF(number); Py_XDECREF(f); Py_XDECREF(bound);
        if (bad) return 0;
    }
    classes[type] = (PyTypeObject *)made;
    // No script changes what the game gave to all.
    return PyType_Freeze(classes[type]) == 0;
}

static int engine_root(int object, int type, const char *name) {
    PyObject *o = push_object(object, type);
    int bad = !o || PyDict_SetItemString(scripts, name_of(name), o);
    // The game never takes it back, so it stays when a script gives the name to something else.
    return !bad;
}

// ---- C# calls

// The error as C# takes it: "shop.py:3: the message" and a line for each function that called. Takes the reference.
static PyObject *text_of(PyObject *error) {
    PyObject *place = NULL, *calls = PyUnicode_FromString(""), *text = NULL;
    if (PyErr_GivenExceptionMatches(error, PyExc_SyntaxError)) {
        PyObject *file = PyObject_GetAttrString(error, "filename"), *row = PyObject_GetAttrString(error, "lineno"), *message = PyObject_GetAttrString(error, "msg");
        if (file && row && message) text = PyUnicode_FromFormat("%S:%S: %s: %S", file, row, Py_TYPE(error)->tp_name, message);
        Py_XDECREF(file); Py_XDECREF(row); Py_XDECREF(message);
        PyErr_Clear();
    }
    PyObject *trace = PyException_GetTraceback(error);
    int is_mine = 0;
    for (PyTracebackObject *t = (PyTracebackObject *)trace; t && calls; t = t->tb_next) {
        PyCodeObject *code = PyFrame_GetCode(t->tb_frame);
        PyObject *here = PyUnicode_FromFormat("%U:%d", code->co_filename, PyCode_Addr2Line(code, t->tb_lasti)), *more = here ? PyUnicode_FromFormat("\n  %U in %U%U", here, code->co_name, calls) : NULL;
        // The innermost line of a script, not one of the library that it called.
        int mine = PySet_Contains(files, code->co_filename) == 1;
        if (here && (mine || !is_mine)) { Py_XSETREF(place, Py_NewRef(here)); is_mine = mine; }
        Py_XSETREF(calls, more);
        Py_XDECREF(here); Py_DECREF(code);
    }
    Py_XDECREF(trace);
    if (!text) {
        PyObject *message = PyObject_Str(error);
        if (!message) { PyErr_Clear(); message = PyUnicode_FromString("an error whose text is an error too"); }
        int is_game = Py_TYPE(error) == (PyTypeObject *)game_error;
        if (message) text = PyUnicode_FromFormat("%V%s%s%s%U", place, "", place ? ": " : "", is_game ? "" : Py_TYPE(error)->tp_name, is_game || !PyUnicode_GET_LENGTH(message) ? "" : ": ", message);
        Py_XDECREF(message);
    }
    if (text && calls) { PyObject *whole = PyUnicode_Concat(text, calls); Py_SETREF(text, whole); }
    Py_XDECREF(place); Py_XDECREF(calls); Py_DECREF(error);
    PyErr_Clear();
    return text;
}

static void put_error(PyObject *error) {
    PyObject *text = text_of(error), *bytes = text ? PyUnicode_AsEncodedString(text, "utf-8", "replace") : NULL;
    if (bytes) g_put_text(G_TEXT, PyBytes_AS_STRING(bytes), PyBytes_GET_SIZE(bytes)); else g_put_text(G_TEXT, "no memory for an error", 22);
    Py_XDECREF(text); Py_XDECREF(bytes);
    PyErr_Clear();
}

// For errors that no call of C# can throw.
static void said(PyObject *error) {
    PyObject *text = text_of(error), *bytes = text ? PyUnicode_AsEncodedString(text, "utf-8", "replace") : NULL;
    if (bytes) guest_failed(PyBytes_AS_STRING(bytes), (int)PyBytes_GET_SIZE(bytes));
    Py_XDECREF(text); Py_XDECREF(bytes);
    PyErr_Clear();
}

// What C# gets now. An object of the game that nothing else holds stays until C# has read it.
static PyObject *given;

// The answer for C#. may_be_other: a value that cannot cross is null.
static void *finish(PyObject *r, int may_be_other) {
    if (line_size) line_end();
    int at = g_open(G_GOOD);
    const char *bad = r ? put(r, 0) : NULL;
    if (bad && may_be_other) { g_used = at + 5; g_put(G_NULL); bad = NULL; }
    if (bad) PyErr_SetString(PyExc_TypeError, bad);
    if (!r || bad) { g_used = at + 4; g_put(G_BAD); put_error(PyErr_GetRaisedException()); }
    Py_XSETREF(given, r);
    return g_close(at);
}

// A script whose last line is an expression gives its value, as in Python's own window. So that line becomes "__last__ = ...".
static PyObject *run(const char *code, PyObject *name) {
    PyObject *last = PyUnicode_InternFromString("__last__"), *compiled = NULL, *r = NULL;
    int waits;
    PyCompilerFlags flags = { PyCF_ALLOW_TOP_LEVEL_AWAIT, PY_MINOR_VERSION };
    PyArena *arena = _PyArena_New();
    if (!last || !arena || PySet_Add(files, name) < 0) goto end;
    mod_ty tree = _PyParser_ASTFromString(code, name, Py_file_input, &flags, arena, NULL);
    if (!tree) goto end;
    asdl_stmt_seq *body = tree->v.Module.body;
    Py_ssize_t count = asdl_seq_LEN(body);
    stmt_ty end = count ? asdl_seq_GET(body, count - 1) : NULL;
    if (end && end->kind == Expr_kind) {
        asdl_expr_seq *to = _Py_asdl_expr_seq_new(1, arena);
        expr_ty target = _PyAST_Name(last, Store, end->lineno, end->col_offset, end->end_lineno, end->end_col_offset, arena);
        if (!to || !target || _PyArena_AddPyObject(arena, Py_NewRef(last)) < 0) goto end;
        asdl_seq_SET(to, 0, target);
        stmt_ty now = _PyAST_Assign(to, end->v.Expr.value, NULL, end->lineno, end->col_offset, end->end_lineno, end->end_col_offset, arena);
        if (!now) goto end;
        asdl_seq_SET(body, count - 1, now);
    }
    compiled = (PyObject *)_PyAST_Compile(tree, name, &flags, -1, arena, NULL);
    // One that waited leaves its last value behind.
    if (!compiled || PyDict_Pop(scripts, last, NULL) < 0 || !(r = PyEval_EvalCode(compiled, scripts, scripts))) goto end;
    // With "await" outside of a function it is a coroutine.
    if (PyCoro_CheckExact(r)) { PyObject *run = r; r = go(run, Py_None, &waits); Py_DECREF(run); }
    PyObject *value = NULL;
    int found = r ? PyDict_Pop(scripts, last, &value) : 0;
    if (found < 0) Py_CLEAR(r); else if (found) Py_SETREF(r, value);
    if (r && PyCoro_CheckExact(r)) { PyObject *run = r; r = go(run, Py_None, &waits); Py_DECREF(run); }
end:
    if (arena) _PyArena_Free(arena);
    Py_XDECREF(last); Py_XDECREF(compiled);
    return r;
}

GUEST_EXPORT("guest_run") void *guest_run(void *from, int length) {
    int start = g_take(from, length), at = start + 2, size, name_size, name = g_text(&at, &name_size);
    at++;
    int code = g_text(&at, &size);
    PyObject *file = PyUnicode_DecodeUTF8((char *)g_bytes + name, name_size, "replace"), *r = NULL;
    char *text = malloc((size_t)size + 1);
    if (!text) __builtin_trap();
    memcpy(text, g_bytes + code, size); text[size] = 0;
    g_used = start;
    if (memchr(text, 0, size)) PyErr_SetString(PyExc_SyntaxError, "a script has a 0 in it"); else if (file) r = run(text, file);
    free(text);
    Py_XDECREF(file);
    return finish(r, 1);
}

GUEST_EXPORT("guest_call") void *guest_call(void *from, int length) {
    int start = g_take(from, length), at = start + 2, end = start + length, size, text = g_text(&at, &size);
    PyObject *name = PyUnicode_DecodeUTF8((char *)g_bytes + text, size, "replace"), *list = PyList_New(0), *dot = NULL, *parts = NULL, *f = NULL, *r = NULL;
    // Before anything runs: only who has read an object can let go of it, and the row of bytes can move.
    while (name && list && at < end) { PyObject *x = push(&at); if (!x || PyList_Append(list, x) < 0) Py_CLEAR(list); Py_XDECREF(x); }
    g_used = start;
    // A name can have dots: shop.open.
    if (list && (dot = PyUnicode_FromString(".")) && (parts = PyUnicode_Split(name, dot, -1)))
        for (Py_ssize_t i = 0; i < PyList_GET_SIZE(parts); i++) {
            PyObject *part = PyList_GET_ITEM(parts, i), *next = i ? PyObject_GetAttr(f, part) : Py_XNewRef(PyDict_GetItemWithError(scripts, part));
            if (!next && i && PyDict_Check(f)) { PyErr_Clear(); next = Py_XNewRef(PyDict_GetItemWithError(f, part)); }
            Py_XSETREF(f, next);
            if (!f) break;
        }
    if (parts && (!f || !PyCallable_Check(f))) { PyErr_Clear(); PyErr_Format(PyExc_NameError, "scripts have no function %U", name); }
    else if (parts) {
        PyObject *arguments = PyList_AsTuple(list);
        r = arguments ? PyObject_CallObject(f, arguments) : NULL;
        Py_XDECREF(arguments);
        int waits;
        if (r && PyCoro_CheckExact(r)) { PyObject *run = r; r = go(run, Py_None, &waits); Py_DECREF(run); }
    }
    Py_XDECREF(name); Py_XDECREF(list); Py_XDECREF(dot); Py_XDECREF(parts); Py_XDECREF(f);
    return finish(r, 0);
}

GUEST_EXPORT("guest_done") void guest_done(int id, void *from, int length) {
    int start = g_take(from, length), at = start + 1, is_bad = g_bytes[start] != G_GOOD;
    PyObject *value = push(&at), *key = PyLong_FromLong(id), *x = NULL;
    g_used = start;
    if (value && key && PyDict_Pop(waiting, key, &x) == 1) {
        if (is_bad) PyErr_SetObject(game_error, value);
        settle((struct answer *)x, is_bad ? NULL : Py_NewRef(value));
    }
    Py_XDECREF(value); Py_XDECREF(key); Py_XDECREF(x);
    PyErr_Clear();
    if (line_size) line_end();
}

GUEST_EXPORT("guest_collect") void guest_collect(void) { Py_CLEAR(given); PyGC_Collect(); }

GUEST_EXPORT("guest_forget") int guest_forget(void) {
    turn++;
    for (int i = g_root_count + 1; i < live_size; i++) live[i] = NULL;
    PyDict_Clear(waiting);
    seed();
    PyErr_Clear();
    return g_sum;
}

// There are no files, and nothing to wait for. So the module asks its host for the functions of guest.h and nothing else. 8: no such file is open. 52: there is no such function.
#define WASI(name, ...) int32_t __imported_wasi_snapshot_preview1_##name(__VA_ARGS__)
GUEST_IMPORT("seed") int guest_seed(void);
WASI(clock_res_get, int32_t clock, int32_t to) { *(int64_t *)to = 1000; return 0; }
WASI(clock_time_get, int32_t clock, int64_t precision, int32_t to) { *(int64_t *)to = guest_time(clock != 0); return 0; }
WASI(random_get, int32_t to, int32_t length) {
    while (length > 0) { int x = guest_seed(), n = length < 4 ? length : 4; memcpy((void *)to, &x, n); to += n; length -= n; }
    return 0;
}
void __imported_wasi_snapshot_preview1_proc_exit(int32_t code) { __builtin_trap(); }
WASI(environ_get, int32_t a, int32_t b) { return 0; }
WASI(environ_sizes_get, int32_t count, int32_t size) { *(int *)count = *(int *)size = 0; return 0; }
WASI(fd_advise, int32_t a, int64_t b, int64_t c, int32_t d) { return 8; }
WASI(fd_close, int32_t a) { return 8; }
WASI(fd_datasync, int32_t a) { return 8; }
WASI(fd_fdstat_get, int32_t a, int32_t b) { return 8; }
WASI(fd_fdstat_set_flags, int32_t a, int32_t b) { return 8; }
WASI(fd_filestat_get, int32_t a, int32_t b) { return 8; }
WASI(fd_filestat_set_size, int32_t a, int64_t b) { return 8; }
WASI(fd_filestat_set_times, int32_t a, int64_t b, int64_t c, int32_t d) { return 8; }
WASI(fd_pread, int32_t a, int32_t b, int32_t c, int64_t d, int32_t e) { return 8; }
WASI(fd_prestat_get, int32_t a, int32_t b) { return 8; }
WASI(fd_prestat_dir_name, int32_t a, int32_t b, int32_t c) { return 8; }
WASI(fd_pwrite, int32_t a, int32_t b, int32_t c, int64_t d, int32_t e) { return 8; }
WASI(fd_read, int32_t a, int32_t b, int32_t c, int32_t d) { return 8; }
WASI(fd_readdir, int32_t a, int32_t b, int32_t c, int64_t d, int32_t e) { return 8; }
WASI(fd_seek, int32_t a, int64_t b, int32_t c, int32_t d) { return 8; }
WASI(fd_sync, int32_t a) { return 8; }
WASI(fd_tell, int32_t a, int32_t b) { return 8; }
WASI(fd_write, int32_t a, int32_t b, int32_t c, int32_t d) { return 8; }
WASI(path_create_directory, int32_t a, int32_t b, int32_t c) { return 8; }
WASI(path_filestat_get, int32_t a, int32_t b, int32_t c, int32_t d, int32_t e) { return 8; }
WASI(path_filestat_set_times, int32_t a, int32_t b, int32_t c, int32_t d, int64_t e, int64_t f, int32_t g) { return 8; }
WASI(path_link, int32_t a, int32_t b, int32_t c, int32_t d, int32_t e, int32_t f, int32_t g) { return 8; }
WASI(path_open, int32_t a, int32_t b, int32_t c, int32_t d, int32_t e, int64_t f, int64_t g, int32_t h, int32_t i) { return 8; }
WASI(path_readlink, int32_t a, int32_t b, int32_t c, int32_t d, int32_t e, int32_t f) { return 8; }
WASI(path_remove_directory, int32_t a, int32_t b, int32_t c) { return 8; }
WASI(path_rename, int32_t a, int32_t b, int32_t c, int32_t d, int32_t e, int32_t f) { return 8; }
WASI(path_symlink, int32_t a, int32_t b, int32_t c, int32_t d, int32_t e) { return 8; }
WASI(path_unlink_file, int32_t a, int32_t b, int32_t c) { return 8; }
WASI(poll_oneoff, int32_t a, int32_t b, int32_t c, int32_t d) { return 52; }
WASI(sched_yield, void) { return 0; }
