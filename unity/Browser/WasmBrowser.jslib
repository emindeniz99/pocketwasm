// The JavaScript of src/PocketWasm/Browser.cs, for games in a browser that turn on "The browser's engine". Unity puts these functions into a game that calls them, and into no other.
// It only lets the browser read what C# wrote (Counter.cs, Glue.cs) and hands it on. No call between C# and a module goes through here but the first one from C#.
mergeInto(LibraryManager.library, {
  $WasmBrowser: {
    // Instances by their numbers, which begin with 1, modules by theirs, the last error, and the look at the stack.
    list: [null], modules: {}, said: "", look: null,

    // The game's memory. It can be another buffer after it grew. An address above 2 GB comes as a number below 0.
    view: function (at, length) { return new Uint8Array(wasmMemory.buffer, at >>> 0, length); },
    read: function (at, length) { return new WebAssembly.Module(WasmBrowser.view(at, length).slice()); },
    // That of a module. The same view until it grows.
    guest: function (one) { return one.view.length ? one.view : one.view = new Uint8Array(one.memory.buffer); },

    // What went wrong: a number of TrapKind and one more, and the words of the standard, as far as the browser says which. Firefox says "index out of bounds" for a memory and for a table.
    why: function (e) {
      var text = String(e && e.message || e), known = [[/call to null/i, "uninitialized element"], [/^index out of bounds$/i, "index out of bounds"], [/unreachable/i, "unreachable"], [/remainder|by zero/i, "integer divide by zero"], [/overflow|unrepresentable|trunc/i, "integer overflow"], [/signature|null function/i, "indirect call type mismatch"], [/table|element segment|bounds call_indirect/i, "undefined element"], [/null/i, "null reference"], [/array/i, "out of bounds array access"], [/cast/i, "cast failure"], [/memory|out of bounds/i, "out of bounds memory access"]];
      WasmBrowser.said = text;
      if (e instanceof WebAssembly.CompileError) return 2;
      if (e instanceof WebAssembly.LinkError) return 3;
      if (WebAssembly.Exception && e instanceof WebAssembly.Exception) { WasmBrowser.said = "uncaught exception"; return 6; }
      if (e instanceof WebAssembly.RuntimeError) {
        for (var i = 0; i < known.length; i++) if (known[i][0].test(text)) { WasmBrowser.said = known[i][1]; break; }
        return 4;
      }
      if (/memory|exceeds/i.test(text)) return 5;
      if (e instanceof RangeError || /call stack|recursion/i.test(text)) { WasmBrowser.said = /stack|recursion/i.test(text) ? "call stack exhausted" : text; return 5; }
      // Not of a module: Unity's own, such as the end of the program.
      throw e;
    }
  },

  WasmBrowserIsShared: function () { return typeof SharedArrayBuffer !== "undefined" && wasmMemory.buffer instanceof SharedArrayBuffer ? 1 : 0; },

  // Lets the browser read a module and its glue, once for all instances. 0, or what why says.
  WasmBrowserTake__deps: ["$WasmBrowser"],
  WasmBrowserTake: function (id, module, length, inward, inwardLength, outward, outwardLength, look, lookLength) {
    try {
      WasmBrowser.modules[id] = { module: WasmBrowser.read(module, length), inward: WasmBrowser.read(inward, inwardLength), outward: WasmBrowser.read(outward, outwardLength) };
      if (!WasmBrowser.look) WasmBrowser.look = new WebAssembly.Instance(WasmBrowser.read(look, lookLength), { e: { m: wasmMemory } }).exports.p;
      return 0;
    } catch (e) { return WasmBrowser.why(e); }
  },
  WasmBrowserForget__deps: ["$WasmBrowser"],
  WasmBrowserForget: function (id) { delete WasmBrowser.modules[id]; },

  // An instance: its number, or below 0 what why says.
  WasmBrowserOpen__deps: ["$WasmBrowser"],
  WasmBrowserOpen: function (id, slots, back) {
    var W = WasmBrowser, made = W.modules[id], number = W.list.indexOf(undefined), table;
    if (number < 0) number = W.list.length;
    try {
      table = new WebAssembly.Table({ element: "anyfunc", initial: 2 });
      var inward = new WebAssembly.Instance(made.inward, { e: { m: wasmMemory, b: wasmTable.get(back), r: W.look, t: table, h: number, a: slots } }).exports;
      var guest = new WebAssembly.Instance(made.module, { e: inward }).exports;
      var outward = new WebAssembly.Instance(made.outward, { e: { m: wasmMemory, a: slots }, g: guest }).exports, calls = [];
      table.set(0, outward.save); table.set(1, outward.load);
      while (outward["c" + calls.length]) calls.push(outward["c" + calls.length]);
      W.list[number] = { calls: calls, save: outward.save, memory: guest.m, view: [], inside: slots + 32 >>> 2 };
      return number;
    } catch (e) { return -W.why(e); }
  },
  WasmBrowserClose__deps: ["$WasmBrowser"],
  WasmBrowserClose: function (number) { WasmBrowser.list[number] = undefined; },

  WasmBrowserCall__deps: ["$WasmBrowser"],
  WasmBrowserCall: function (number, k, registers) {
    // inside: how many functions of C# run below the module. When it is another number than before, C# was cut off where the stack of the browser ends, and nothing of the game can be relied on. So the page ends, as Unity's does then.
    var one = WasmBrowser.list[number], inside = function () { return new Int32Array(wasmMemory.buffer)[one.inside]; }, before = inside(), error;
    try { one.calls[k](registers); } catch (e) { error = e; }
    if (inside() !== before) throw error || new RangeError("a function of C# was cut off where the stack ends");
    if (!error) return 0;
    one.save();
    return WasmBrowser.why(error);
  },
  WasmBrowserSaid__deps: ["$WasmBrowser", "$stringToUTF8"],
  WasmBrowserSaid: function (to, most) { stringToUTF8(WasmBrowser.said, to, most); },

  // The memory of a module. C# looked before whether the place is in it.
  WasmBrowserPages__deps: ["$WasmBrowser"],
  WasmBrowserPages: function (number) { return WasmBrowser.list[number].memory.buffer.byteLength / 65536; },
  WasmBrowserGrow__deps: ["$WasmBrowser"],
  WasmBrowserGrow: function (number, pages) { try { WasmBrowser.list[number].memory.grow(pages); return 1; } catch (e) { return 0; } },
  WasmBrowserRead__deps: ["$WasmBrowser"],
  WasmBrowserRead: function (number, at, to, length) { at >>>= 0; WasmBrowser.view(to, length).set(WasmBrowser.guest(WasmBrowser.list[number]).subarray(at, at + length)); },
  WasmBrowserWrite__deps: ["$WasmBrowser"],
  WasmBrowserWrite: function (number, at, from, length) { WasmBrowser.guest(WasmBrowser.list[number]).set(WasmBrowser.view(from, length), at >>> 0); },
  WasmBrowserGet__deps: ["$WasmBrowser"],
  WasmBrowserGet: function (number, at, bytes) { at >>>= 0; var b = WasmBrowser.guest(WasmBrowser.list[number]); return bytes === 1 ? b[at] : b[at] | b[at + 1] << 8 | b[at + 2] << 16 | b[at + 3] << 24; },
  WasmBrowserSet__deps: ["$WasmBrowser"],
  WasmBrowserSet: function (number, at, bytes, value) { at >>>= 0; var b = WasmBrowser.guest(WasmBrowser.list[number]); for (var i = 0; i < bytes; i++) b[at + i] = value >>> i * 8; }
});
