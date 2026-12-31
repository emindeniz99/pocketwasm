"""changes.py OLD.patch QUICKJS.c OUT.c: the 14 changes that we had in QuickJS 0.18.0, in the source of 0.19.0, each behind a switch of its name, 0 or 1. run.sh says which there are.

OLD.patch is plugins/guests/quickjs.patch of commit 8192d22d. A change that does not find its place ends the program."""
import sys

src=open(sys.argv[2]).read()
def rep(flag, old, new, count=1):
    global src
    if not old.endswith('\n'): old+='\n'; new=new if new.endswith('\n') or not new else new+'\n'
    assert src.count(old)==count, (flag, src.count(old), old[:80])
    src=src.replace(old, f'#if {flag}\n{new}#else\n{old}#endif\n')
def before(flag, anchor, new, count=1):
    global src
    assert src.count(anchor)==count, (flag, src.count(anchor), anchor[:80])
    src=src.replace(anchor, f'#if {flag}\n{new}#endif\n{anchor}')
rep('HINTS','#define SWITCH(pc)      DUMP_BYTECODE_OR_DONT(pc) switch (opcode = *pc++)','#define SWITCH(pc)      DUMP_BYTECODE_OR_DONT(pc) __asm__("" : "+r"(sp)); opcode = *pc++; __asm__("" : "+r"(pc)); switch (opcode)')
rep('COUNTER','    if (unlikely(--ctx->interrupt_counter <= 0)) {\n','    if (0) {\n')
rep('HASH','''    int shift = 1 + clz_uintptr(mask+1);
    return hash_uintptr(atom ^ seed) >> shift;
''','''    return ((atom ^ seed) * 0x9E3779B1u) >> 12 & mask;
''')
# The table of names from its front.
rep('HASH','                pr->hash_next = prop_hash_end(sh)[-h - 1];\n                prop_hash_end(sh)[-h - 1] = i + 1;\n','                pr->hash_next = sh->hash_table[h];\n                sh->hash_table[h] = i + 1;\n')
rep('HASH','            pr->hash_next = prop_hash_end(sh)[-h - 1];\n            prop_hash_end(sh)[-h - 1] = j + 1;\n','            pr->hash_next = sh->hash_table[h];\n            sh->hash_table[h] = j + 1;\n')
rep('HASH','    pr->hash_next = prop_hash_end(sh)[-h - 1];\n    prop_hash_end(sh)[-h - 1] = sh->prop_count;\n','    pr->hash_next = sh->hash_table[h];\n    sh->hash_table[h] = sh->prop_count;\n')
rep('HASH','    h = prop_hash_end(sh)[-h - 1];\n','    h = sh->hash_table[h];\n',2)
rep('HASH','    h = prop_hash_end(sh)[-h1 - 1];\n','    h = sh->hash_table[h1];\n')
rep('HASH','                prop_hash_end(sh)[-h1 - 1] = pr->hash_next;\n','                sh->hash_table[h1] = pr->hash_next;\n')
# Blocks of memory.
rep('MALLOC','''    if (size <= 16)
        return 0;
    else if (size <= 128)
        return (size + 7) / 8 - 2;
''','''    if (likely(size <= 128)) /* a multiple of 8, 16 at least */
        return size / 8 - 2;
''')
rep('ARENA','        if (unlikely(ar->n_used_blocks == 0)) {\n','        if (unlikely(ar->n_used_blocks == 0) && ar->free_link.next != ar->free_link.prev) {\n')
patch=open(sys.argv[1]).read()
def added(start, end):
    "the + lines of the patch between two marks"
    a=patch.index(start); b=patch.index(end,a)
    return ''.join(l[1:]+'\n' for l in patch[a:b].split('\n') if l.startswith('+'))
before('MALLOC','    ptr = js_arena_malloc(rt, size);\n    if (!ptr)\n        return NULL;\n\n    s->malloc_count++;\n', added('+    if (likely(!JS_ARENA_LARGE','     ptr = js_arena_malloc'))
before('FREE','    size_t free_size = js_arena_usable_size(rt, ptr) + MALLOC_OVERHEAD;\n', added('+    JSMallocBlockHeader *b = container_of(ptr','     size_t free_size'))
def body(flag, head, new):
    global src
    i=src.index(head); assert src.count(head)==1, (head, src.count(head)); j=src.index('{\n',i)+2
    src=src[:j]+f'#if {flag}\n{new}#endif\n'+src[j:]
# Equal texts.
rep('TEXTS','''static bool js_string_eq(JSString *p1, JSString *p2) {
    if (p1->len != p2->len)
''','''static bool js_string_eq(JSString *p1, JSString *p2) {
    if (p1 == p2)
        return true;
    /* there is one atom of this type for each text */
    if (p1->len != p2->len ||
        (p1->atom_type == JS_ATOM_TYPE_STRING && p2->atom_type == JS_ATOM_TYPE_STRING))
''')
i=src.index('static no_inline int js_strict_eq_slow'); a='    res = js_strict_eq(ctx, sp[-2], sp[-1]);\n'; j=src.index(a,i)
src=src[:j]+'''#if TEXTS
    if (JS_VALUE_GET_TAG(sp[-2]) == JS_TAG_STRING && JS_VALUE_GET_TAG(sp[-1]) == JS_TAG_STRING)
        res = js_string_eq(JS_VALUE_GET_STRING(sp[-2]), JS_VALUE_GET_STRING(sp[-1]));
    else
#endif
'''+src[j:]
# Shapes.
before('SHAPES','static __maybe_unused void JS_DumpShape(', added('+static void js_keep_shape(JSContext *ctx, JSShape *sh, JSClassID class_id);',' static __maybe_unused void JS_DumpShape'))
rep('SHAPES','    JSShape **shape_hash;\n','    JSShape **shape_hash;\n    JSShape *kept_shapes[256]; /* see js_keep_shape() */\n    uint8_t kept_next;\n')
rep('SHAPES','''    uint32_t is_hashed : 1;
    // copy of JSRuntime.prop_hash_seed; a lookup has no runtime at hand
    uint32_t prop_hash_seed : 31;
''','''    uint32_t is_hashed : 1;
    // copy of JSRuntime.prop_hash_seed; a lookup has no runtime at hand
    uint32_t prop_hash_seed : 31;
    uint8_t is_kept; /* see js_keep_shape() */
''')
for n in ('    sh->prop_hash_seed = rt->prop_hash_seed;\n','    if (sh->proto) {\n        js_dup('):
    a='\n    sh->is_hashed = false;\n'+n; assert src.count(a)==1; src=src.replace(a, a.replace(n,'#if SHAPES\n    sh->is_kept = false;\n#endif\n'+n))
i=src.index('JSValue JS_NewObjectProtoClass('); a='            return JS_EXCEPTION;\n'; j=src.index(a,i)+len(a)
src=src[:j]+'#if SHAPES\n        js_keep_shape(ctx, sh, class_id);\n#endif\n'+src[j:]
before('SHAPES','static inline JSShapeProperty *find_own_property(JSProperty **ppr,\n', added('+/* A shape goes with its last',' static inline JSShapeProperty *find_own_property(JSProperty'))
body('SHAPES','void JS_RunGC(JSRuntime *rt)\n','    js_drop_kept_shapes(rt);\n')
before('SHAPES','    return &p->prop[p->shape->prop_count - 1];\n','''    /* not a large one: the next property would copy it */
    if (p->shape->is_hashed && p->shape->prop_count <= 8)
        js_keep_shape(ctx, p->shape, p->class_id);
''')
before('NEXT','    return JS_DefinePropertyValueValue(ctx, this_obj, js_uint32(idx),\n', added('+    if (JS_VALUE_GET_TAG(this_obj) == JS_TAG_OBJECT && (flags & JS_PROP_C_W_E)','     return JS_DefinePropertyValueValue(ctx, this_obj, js_uint32(idx)'))
# Loops over lists.
a='static __exception int js_for_of_next(JSContext *ctx, JSValue *sp, int offset)\n'
before('FOROF',a,'static bool js_next_of_list(JSContext *ctx, JSValueConst it, JSValueConst next, JSValue *to);\n\n')
before('FOROF','    if (likely(!JS_IsUndefined(sp[offset]))) {\n','    if (js_next_of_list(ctx, sp[offset], sp[offset + 1], &sp[0])) {\n        sp[1] = JS_FALSE;\n        return 0;\n    }\n')
before('FOROF','typedef struct JSIteratorWrapData {\n', added('+/* The next element of a list without holes,',' typedef struct JSIteratorWrapData'))
# f(...list).
before('SPREAD','static __exception int js_append_enumerate(JSContext *ctx, JSValue *sp)\n', added('+/* Whether a loop over v gives',' static __exception int js_append_enumerate'))
i=src.index('static __exception int js_append_enumerate(JSContext *ctx, JSValue *sp)\n'); j=src.index('    /* XXX: further optimisations:',i)
src=src[:j]+'#if SPREAD\n'+added('+    if (js_is_plain_list(ctx, sp[-1])','     /* XXX: further')+'#endif\n'+src[j:]
i=src.index('static JSValue js_function_apply(JSContext *ctx, JSValueConst this_val,\n                                 int argc'); a='    tab = build_arg_list(ctx, &len, array_arg);\n'; j=src.index(a,i); src=src[:j]+'#if APPLY\n'+added('+    if (JS_VALUE_GET_TAG(array_arg) == JS_TAG_OBJECT) {','     tab = build_arg_list')+'#endif\n'+src[j:]
# Numbers with a fraction.
before('NUMBERS','/* argv[] is modified if (flags & JS_CALL_FLAG_COPY_ARGV) = 0. */\nstatic JSValue JS_CallInternal(JSContext *caller_ctx, JSValueConst func_obj,\n', added('+static inline bool js_both_numbers',' /* argv[] is modified'))
i=src.index('#define OP_CMP(opcode, binary_op, slow_call)'); a='                } else {                                                \\\n'; j=src.index(a,i)
src=src[:j]+'''                } else if (NUMBERS && js_both_numbers(op1, op2)) {           \\
                    sp[-2] = js_bool(js_number_of(op1) binary_op js_number_of(op2)); \\
                    sp--;                                               \\
'''+src[j:]
if 'NUMBERS &&' not in src: raise SystemExit('no comparison')
i=src.index('#if NUMBERS\n+static inline bool js_both'.replace('+','')); src=src[:i]+src[i:].replace('#endif\n','#else\n#define js_both_numbers(a, b) 0\n#define js_number_of(a) 0\n#endif\n',1)
# A field of a literal.
i=src.index('        CASE(OP_define_field):'); a='                ret = JS_DefinePropertyValue(ctx, sp[-2], atom, sp[-1],\n'; j=src.index(a,i)
src=src[:j]+'#if LITERAL\n'+added('+                /* a new field of a plain object','                 ret = JS_DefinePropertyValue')+'#endif\n'+src[j:]
# i++ of a let.
h=added('+                /* the same for let: dup','             }\n@@')
i=src.index('                /* Transformation: dup put_x(n) drop -> put_x(n) */'); e='            }\n            goto no_change;\n'; j=src.index(e,i); assert j-i<2500,j-i
src=src[:j]+'#if LET\n'+h+'#endif\n'+src[j:]
h=added('+                /* the same for let */','                 if (code_match(&cc, pos_next, OP_perm3')
i=src.index('                if (code_match(&cc, pos_next, OP_perm3, OP_put_field, OP_drop, -1)) {\n')
src=src[:i]+'#if LET\n'+h+'#endif\n'+src[i:]
open(sys.argv[3], 'w').write(src)
