// What the border of JavaScriptCore costs an app that runs a module in it, through its C API: a call in, a call out, and a look into the memory.
//   cc -O2 jsc-border.c $(pkg-config --cflags --libs javascriptcoregtk-4.1) -o border && JSC_useJIT=0 ./border     (Ubuntu: libjavascriptcoregtk-4.1-dev)
#include <JavaScriptCore/JavaScript.h>
#include <stdio.h>
#include <time.h>
static double now(void) { struct timespec t; clock_gettime(CLOCK_MONOTONIC, &t); return t.tv_sec * 1e9 + t.tv_nsec; }
static int calls;
static JSValueRef host(JSContextRef c, JSObjectRef f, JSObjectRef self, size_t n, const JSValueRef a[], JSValueRef *e) { calls++; return JSValueMakeNumber(c, JSValueToNumber(c, a[0], NULL) + 1); }
static JSObjectRef get(JSContextRef c, JSObjectRef o, const char *n) { JSStringRef s = JSStringCreateWithUTF8CString(n); return (JSObjectRef)JSObjectGetProperty(c, o, s, NULL); }
int main(void) {
  JSGlobalContextRef c = JSGlobalContextCreate(NULL); JSObjectRef g = JSContextGetGlobalObject(c); JSValueRef e = NULL;
  JSStringRef h = JSStringCreateWithUTF8CString("host"); JSObjectSetProperty(c, g, h, JSObjectMakeFunctionWithCallback(c, h, host), 0, NULL);
  // (import "e" "h" (func (param i32) (result i32))) (memory (export "m") 1) (func (export "add") ..) (func (export "out") (param $n i32): calls h n times)
  JSStringRef s = JSStringCreateWithUTF8CString("var b = new Uint8Array([0,97,115,109,1,0,0,0, 1,12,2,96,2,127,127,1,127,96,1,127,1,127, 2,7,1,1,101,1,104,0,1, 3,3,2,0,1, 5,3,1,0,1, 7,17,3,3,97,100,100,0,1,3,111,117,116,0,2,1,109,2,0,"
    " 10,31,2, 7,0,32,0,32,1,106,11, 21,0, 3,64, 32,0,16,0,26, 32,0,65,1,107,34,0,13,0, 11,32,0,11]); var x = new WebAssembly.Instance(new WebAssembly.Module(b), { e: { h: host } }).exports; var buffer = x.m.buffer; x");
  JSObjectRef x = (JSObjectRef)JSEvaluateScript(c, s, NULL, NULL, 1, &e);
  if (e) { char t[300]; JSStringGetUTF8CString(JSValueToStringCopy(c, e, NULL), t, 300); puts(t); return 1; }
  JSObjectRef add = get(c, x, "add"), out = get(c, x, "out"); int n = 300000; double best = 1e18, bestOut = 1e18, r = 0;
  for (int k = 0; k < 7; k++) {
    double t = now(); for (int i = 0; i < n; i++) { JSValueRef a[2] = { JSValueMakeNumber(c, i), JSValueMakeNumber(c, 2) }; r += JSValueToNumber(c, JSObjectCallAsFunction(c, add, NULL, 2, a, NULL), NULL); } t = (now() - t) / n; if (t < best) best = t;
    JSValueRef a = JSValueMakeNumber(c, n); t = now(); JSObjectCallAsFunction(c, out, NULL, 1, &a, &e); t = (now() - t) / n; if (t < bestOut) bestOut = t;
  }
  printf("a call in %.0f ns, a call out %.0f ns, %d calls out\n", best, bestOut, calls);
  JSObjectRef buffer = get(c, g, "buffer"); void *p = JSObjectGetArrayBufferBytesPtr(c, buffer, &e); size_t size = JSObjectGetArrayBufferByteLength(c, buffer, NULL);
  char t[300] = "none"; if (e) JSStringGetUTF8CString(JSValueToStringCopy(c, e, NULL), t, 300); printf("memory: %s, %zu bytes, error: %s\n", p ? "a pointer" : "no pointer", size, t);
  JSStringRef v = JSStringCreateWithUTF8CString("view = new Uint8Array(x.m.buffer); view[5] = 77; view"); JSObjectRef view = (JSObjectRef)JSEvaluateScript(c, v, NULL, NULL, 1, &e); e = NULL;
  unsigned char *q = JSObjectGetTypedArrayBytesPtr(c, view, &e); printf("through a view: %s, byte 5 = %d\n", q ? "a pointer" : "no pointer", q ? q[5] : -1);
  JSStringRef w = JSStringCreateWithUTF8CString("try { 'grows from ' + x.m.grow(1) } catch (e) { '' + e }"); JSStringGetUTF8CString(JSValueToStringCopy(c, JSEvaluateScript(c, w, NULL, NULL, 1, NULL), NULL), t, 300); puts(t);
}
