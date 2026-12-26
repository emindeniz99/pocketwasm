js2's compiler inside QuickJS, for [the report](../../2026-12-26-js2-and-the-main-loop.md).

```sh
cd JS2                                                  # its checkout, as test/Compilers/run.sh test262 makes it
node HERE/build.mjs js2.js HERE/prelude.js              # js2 and TypeScript in one file without a host
node --stack-size=60000 HERE/qjs.mjs quickjs-alone.wasm js2.js fib.js   # with V8 behind QuickJS; bench/modules.sh makes quickjs-alone.wasm
```

`Self.cs` does the same with the core: `library` and `il2cpp` of `bench/common.sh` build it. Its third argument is a file with the call that `qjs.mjs` makes.
