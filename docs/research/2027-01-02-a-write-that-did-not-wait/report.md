# wit-component: sync and async imports of the same stream.write share one shim

A core module can import a stream built-in in both forms, `[stream-write-0]f` and `[async-lower][stream-write-0]f`. `wasm-tools component new` makes one function of the two. The form that the module imports first wins, and the other import silently gets the wrong one.

`w.wit`:

```wit
package a:b;

world w {
  import f: func() -> stream<u8>;
}
```

`m.wat`:

```wat
(module
  (import "$root" "[stream-write-0]f"
    (func $write_sync (param i32 i32 i32) (result i32)))
  (import "$root" "[async-lower][stream-write-0]f"
    (func $write_async (param i32 i32 i32) (result i32)))
  (memory (export "memory") 1)
  (func (export "use")
    (drop (call $write_sync (i32.const 0) (i32.const 0) (i32.const 0)))
    (drop (call $write_async (i32.const 0) (i32.const 0) (i32.const 0)))))
```

```sh
wasm-tools component embed w.wit m.wat -o e.wasm
wasm-tools component new e.wasm -o c.wasm
wasm-tools print c.wasm | grep "canon stream.write"
```

Only one line comes out, without `async`:

```wat
(core func $stream.write (;1;) (canon stream.write 0 (memory $memory)))
```

I expected two functions, one of them with `async`, or an error if one module may not import both. With an imported memory, where no shim is needed, two come out.

`stream.read`, `future.read` and `future.write` do the same. The cancel functions do not.

The key `ShimKind::PayloadFunc` in `crates/wit-component/src/encoding.rs` seems to be the cause: it does not say whether the import was async. With that added, both functions came out right in my build.

Seen with 1.264.0 and with `main` at 484760a. The generators of wit-bindgen import only the async form, so this should only reach modules written by hand, such as mine in C.

I found this with the help of an AI tool (Claude).
