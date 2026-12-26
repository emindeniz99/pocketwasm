// The browser's own WebAssembly below WasmCore's API, a trial: Browser.cs is the C# side. A module gets a counter for its steps written into it (rewrite), and two small modules of glue, so that calls between C# and it need no JavaScript.
mergeInto(LibraryManager.library, {
  $WasmWeb: {
    list: [null], said: "", probe: null, modules: {},

    // ---- writing bytes. The names in the glue are ASCII.
    u: function (n) { var r = []; do { var b = n % 128; n = Math.floor(n / 128); r.push(n ? b | 128 : b); } while (n); return r; },
    s: function (n) { var r = []; for (;;) { var b = n & 127; n >>= 7; if (n === 0 && !(b & 64) || n === -1 && b & 64) { r.push(b); return r; } r.push(b | 128); } },
    text: function (t) { return WasmWeb.u(t.length).concat(Array.from(t).map(function (c) { return c.charCodeAt(0); })); },
    many: function (list) { return WasmWeb.u(list.length).concat(list.flat()); },
    section: function (id, body) { return [id].concat(WasmWeb.u(body.length), body); },
    head: [0, 97, 115, 109, 1, 0, 0, 0],

    // ---- the module with a counter in it, and with a most for its memory, which C# sets for each instance. fuel: whether to do that. Returns the bytes; throws a text when the module has something that the trial does not take.
    rewrite: function (b, fuel) {
      var W = WasmWeb, u = W.u, p = 8, sections = [];
      function U() { var r = 0, m = 1, x; do { x = b[p++]; r += (x & 127) * m; m *= 128; } while (x & 128); return r; }
      function leb() { while (b[p++] & 128); }
      function heap() { leb(); }
      function valtype() { var t = b[p++]; if (t === 0x63 || t === 0x64) heap(); return t; }
      function limits(most) { var f = b[p++], min = U(), max = f & 1 ? U() : -1; return { f: f, min: min, max: max }; }
      while (p < b.length) { var id = b[p++], size = U(); sections.push({ id: id, from: p, to: p + size }); p += size; }
      function find(id) { for (var i = 0; i < sections.length; i++) if (sections[i].id === id) return sections[i]; return null; }
      function count(id) { var s = find(id); if (!s) return 0; p = s.from; return U(); }
      // What each type takes, for the number of the first new variable.
      var types = [], s = find(1), i, n, k;
      if (s) {
        p = s.from;
        var comp = function () {
          var form = b[p++];
          if (form === 0x50 || form === 0x4F) { for (var n = U(); n > 0; n--) U(); form = b[p++]; }
          if (form === 0x60) { var a = U(); for (var i = a; i > 0; i--) valtype(); for (i = U(); i > 0; i--) valtype(); types.push(a); return; }
          types.push(0);
          for (var f = form === 0x5F ? U() : 1; f > 0; f--) { valtype(); p++; }
        };
        for (n = U(); n > 0; n--) if (b[p] === 0x4E) { p++; for (k = U(); k > 0; k--) comp(); } else comp();
      }
      var globals = 0, memories = 0, functionTypes = [];
      if (s = find(2)) {
        p = s.from;
        for (n = U(); n > 0; n--) {
          var a = U(); p += a; a = U(); p += a;
          var kind = b[p++];
          if (kind === 0) U(); else if (kind === 1) { valtype(); limits(); } else if (kind === 2) { limits(); memories++; } else if (kind === 3) { valtype(); p++; globals++; } else { p++; U(); }
        }
      }
      if (s = find(3)) { p = s.from; for (n = U(); n > 0; n--) functionTypes.push(U()); }
      if (memories) throw "it imports a memory";
      var fuelAt = globals + count(6), mostAt = fuelAt + 1, memory = find(5), start = find(8), startAt = -1;
      if (start) { p = start.from; startAt = U(); }
      // Exports that are ours, behind a letter that no name of a compiler has.
      var exports = [];
      if (fuel) exports.push([5].concat([1, 102, 117, 101, 108], [3], u(fuelAt)), [5].concat([1, 109, 111, 115, 116], [3], u(mostAt)));
      if (startAt >= 0) exports.push([6].concat([1, 115, 116, 97, 114, 116], [0], u(startAt)));
      if (memory) exports.push([4].concat([1, 109, 101, 109], [2, 0]));
      var out = [new Uint8Array(W.head)], done = {};
      function put(id, parts) { var size = 0; parts.forEach(function (x) { size += x.length; }); out.push(new Uint8Array([id].concat(u(size)))); parts.forEach(function (x) { out.push(x instanceof Uint8Array ? x : new Uint8Array(x)); }); }
      function grown(id, more) { var s = find(id), n = 0, rest = new Uint8Array(0); if (s) { p = s.from; n = U(); rest = b.subarray(p, s.to); } put(id, [u(n + more.length), rest, more.flat()]); }
      // The order of the sections: 1 2 3 4 5 13 6 7 8 9 12 10 11.
      var order = [1, 2, 3, 4, 5, 13, 6, 7, 8, 9, 12, 10, 11];
      for (var o = 0; o < order.length; o++) {
        id = order[o]; s = find(id);
        if (id === 5 && s) {
          p = s.from; n = U(); if (n > 1) throw "it has several memories";
          var l = limits(); if (l.f > 1) throw "its memory has 64 bits, small pages or is shared";
          put(5, [b.subarray(s.from, s.to)]);
        } else if (id === 6 && fuel) grown(6, [[0x7E, 1, 0x42, 0, 0x0B], [0x7E, 1, 0x42, 0, 0x0B]]);
        else if (id === 7) grown(7, exports);
        else if (id === 8) continue;
        else if (id === 10 && s && fuel) put(10, code(s));
        else if (s) put(id, [b.subarray(s.from - 0, s.to)]);
      }
      var total = 0; out.forEach(function (x) { total += x.length; });
      var r = new Uint8Array(total), at = 0; out.forEach(function (x) { r.set(x, at); at += x.length; });
      return r;

      function code(s) {
        p = s.from; var n = U(), parts = [u(n)];
        for (var f = 0; f < n; f++) {
          var size = U(), end = p + size, from = p, groups = U(), wide = types[functionTypes[f]], first = p;
          for (var g = 0; g < groups; g++) { wide += U(); valtype(); }
          var locals = b.subarray(first, p), start = p, frame = wide >> 2;
          // A piece is code that runs as a whole. Each loop, and the function itself, pays at its start for its first piece and for some small ones, and looks whether fuel is left. Other pieces pay where they stand, as in tools/to-csharp.
          var cuts = [{ at: p, cost: frame, look: true, small: 0 }], around = [cuts[0]], loops = [], calls = false, all = 0, piece = cuts[0], n0 = 0;
          function next(look) {
            var payer = around[around.length - 1];
            if (piece.look) piece.cost += n0;
            else if (n0 <= 12 && piece.payer.small + n0 <= 24) { piece.payer.small += n0; piece.payer.cost += n0; piece.cost = 0; }
            else piece.cost = n0;
            n0 = 0; piece = { at: p, cost: 0, look: !!look, small: 0, payer: payer }; cuts.push(piece);
          }
          while (p < end) {
            var op = b[p++]; n0++; all++;
            if (op >= 0x45 && op <= 0xC4 || op <= 1 || op === 0x0F || op === 0x1A || op === 0x1B || op === 0x0A || op === 0xD1 || op === 0xD3 || op === 0xD4) continue;
            if (op === 5 || op === 0x19) { next(); continue; }
            if (op === 0x0B) { if (loops.length && loops.pop()) around.pop(); if (p < end) next(); continue; }
            if (op === 2 || op === 3 || op === 4 || op === 6 || op === 0x1F) {
              var t = b[p]; if (t === 0x40) p++; else if (t === 0x63 || t === 0x64) { p++; heap(); } else leb();
              if (op === 0x1F) for (var c = U(); c > 0; c--) { var kind = b[p++]; if (kind < 2) U(); U(); }
              if (op === 3) { next(true); around.push(piece); } else if (op === 4) next();
              loops.push(op === 3); continue;
            }
            if (op >= 0x28 && op <= 0x3E) { if (b[p] & 64) { leb(); leb(); } else leb(); leb(); continue; }
            if (op >= 0x20 && op <= 0x26 || op === 0x0C || op === 0x41 || op === 0x42 || op === 0xD0 || op === 0xD2 || op === 8 || op === 9 || op === 0x3F) { leb(); continue; }
            if (op === 0x40) { cuts.push({ at: p - 1, grow: p + 1 }); p++; continue; }
            if (op === 0x0D || op === 0xD5 || op === 0xD6 || op === 7) { leb(); next(); continue; }
            if (op === 0x10 || op === 0x12 || op === 0x14 || op === 0x15) { calls = true; leb(); continue; }
            if (op === 0x11 || op === 0x13) { calls = true; leb(); leb(); continue; }
            if (op === 0x18) { leb(); if (loops.pop()) around.pop(); next(); continue; }
            if (op === 0x43) { p += 4; continue; } if (op === 0x44) { p += 8; continue; }
            if (op === 0x0E) { for (c = U(); c >= 0; c--) U(); continue; }
            if (op === 0x1C) { for (c = U(); c > 0; c--) valtype(); continue; }
            if (op === 0xFC) {
              var before = p - 1, x = U();
              // The number of bytes or elements is on top: it costs a sixteenth of itself.
              if (x === 8 || x === 10 || x === 11 || x === 12 || x === 14 || x === 17) cuts.push({ at: before, bulk: true });
              if (x === 8 || x === 10 || x === 12 || x === 14) { leb(); leb(); } else if (x > 7) leb(); continue;
            }
            if (op === 0xFD) { x = U(); if (x < 12 || x === 92 || x === 93) { leb(); leb(); } else if (x === 12 || x === 13) p += 16; else if (x >= 21 && x <= 34) p++; else if (x >= 84 && x <= 91) { leb(); leb(); p++; } continue; }
            if (op === 0xFB) { x = U(); if (x < 2 || x === 6 || x === 7 || x >= 11 && x <= 14 || x === 16 || x >= 20 && x <= 23) leb(); else if (x <= 5 || x >= 8 && x <= 10 || x >= 17 && x <= 19) { leb(); leb(); } else if (x === 24 || x === 25) { p++; leb(); leb(); leb(); } continue; }
            throw "an instruction that the trial does not know: 0x" + op.toString(16);
          }
          if (p !== end) throw "a function does not end where it says";
          next(); cuts.pop();
          cuts.sort(function (x, y) { return x.at - y.at; });
          // Small functions without loops and calls are free: somebody pays for the loop or the recursion around them.
          if (!calls && all + frame <= 24 && !cuts.some(function (c, i) { return i && (c.look || c.bulk || c.grow); })) cuts = [];
          var made = [], last = start, long = u(wide), short = u(wide + 1), F = u(fuelAt), length = 0;
          function add(x) { made.push(x); length += x.length; }
          add([].concat(u(groups + 2))); add(locals); add([1, 0x7E, 1, 0x7F]);
          cuts.forEach(function (c) {
            if (!c.bulk && !c.look && !c.grow && !c.cost) return;
            add(b.subarray(last, c.at)); last = c.at;
            // -1, as for a memory that has no room, when its size and the new pages are more than the most.
            if (c.grow) { last = c.grow; return add([0x22].concat(short, [0xAD, 0x3F, 0, 0xAD, 0x7C, 0x23], u(mostAt), [0x56, 0x04, 0x7F, 0x41, 0x7F, 0x05, 0x20], short, [0x40, 0, 0x0B])); }
            if (!c.bulk && !c.look) return add([0x23].concat(F, [0x42], W.s(c.cost), [0x7D, 0x24], F));
            var take = c.bulk ? [0x22].concat(short, [0x23], F, [0x20], short, [0xAD, 0x42, 4, 0x88]) : [0x23].concat(F, [0x42], W.s(c.cost));
            // Behind a bulk operation's own number: fuel - cost, kept in the variable, and a trap when it is below 0.
            add(take.concat([0x7D, 0x22], long, [0x24], F, [0x20], long, [0x42, 0, 0x53, 0x04, 0x40, 0x00, 0x0B]));
          });
          add(b.subarray(last, end));
          parts.push(u(length)); parts.push.apply(parts, made);
        }
        return parts;
      }
    },

    // ---- glue. A signature is a text such as "il:d", as C# writes it.
    letter: { i: 0x7F, l: 0x7E, f: 0x7D, d: 0x7C },
    load: { i: 0x28, l: 0x29, f: 0x2A, d: 0x2B }, store: { i: 0x36, l: 0x37, f: 0x38, d: 0x39 },
    type: function (sig) { var W = WasmWeb, p = sig.split(":"), of = function (t) { return W.u(t.length).concat(Array.from(t).map(function (c) { if (!W.letter[c]) throw "a function with references or vectors: " + sig; return W.letter[c]; })); }; return [0x60].concat(of(p[0]), of(p[1])); },
    make: function (types, imports, functions, globals, exports, bodies) {
      var W = WasmWeb;
      return new WebAssembly.Module(new Uint8Array(W.head.concat(W.section(1, W.many(types)), W.section(2, W.many(imports)), W.section(3, W.many(functions.map(W.u))), globals.length ? W.section(6, W.many(globals)) : [], W.section(7, W.many(exports)), W.section(10, W.many(bodies.map(function (b) { return W.u(b.length).concat(b); }))))));
    },
    // Unity's memory, as an import: with threads it is shared and has a most.
    own: function () { return typeof SharedArrayBuffer !== "undefined" && wasmMemory.buffer instanceof SharedArrayBuffer ? [2, 3, 0].concat(WasmWeb.u(65536)) : [2, 0, 0]; },
    slot: function (op, i) { return [op, op === 0x29 || op === 0x2B || op === 0x37 || op === 0x39 ? 3 : 2].concat(WasmWeb.u(i * 8)); },

    // The functions that the module imports: they put the arguments where C# has its registers, and call Browser.Back(instance, function) in C#. t: a table with two functions that get and set the fuel.
    inward: function (handle, sigs, back, room) {
      var W = WasmWeb, u = W.u, name = W.text, types = [[0x60, 2, 0x7F, 0x7F, 1, 0x7F], [0x60, 0, 1, 0x7E], [0x60, 1, 0x7E, 0], [0x60, 1, 0x7F, 1, 0x7E]].concat(sigs.map(W.type));
      var imports = [name("e").concat(name("m"), W.own()), name("e").concat(name("b"), [0, 0]), name("e").concat(name("t"), [1, 0x70, 0, 2])];
      if (room) imports.push(name("e").concat(name("r"), [0, 3]));
      var shift = room ? 2 : 1;
      var bodies = sigs.map(function (sig, k) {
        var a = sig.split(":")[0], r = sig.split(":")[1], at = a.length, most = Math.max(a.length, r.length), code = [2, 1, 0x7F, 1, 0x7E, 0x23, 0, 0x21].concat(u(at)), was = u(at + 1);
        // seen: the fuel at the last look. A module that goes deeper pays for it, so nothing can have changed much before 500 steps.
        if (room) code = code.concat([0x23, 1, 0x41, 0, 0x11, 1, 0, 0x7D, 0x42], W.s(500), [0x56, 0x04, 0x40, 0x41], W.s(32), [0x10, 1, 0x1A, 0x41, 0, 0x11, 1, 0, 0x24, 1, 0x0B]);
        for (var i = 0; i < a.length; i++) code = code.concat([0x20], u(at), [0x20], u(i), W.slot(W.store[a[i]], i));
        code = code.concat([0x20], u(at), [0x41, 0, 0x11, 1, 0, 0x22], was, W.slot(0x37, most));
        // Not 0: C# has an exception. A trap goes through the module, and nothing in it can catch that.
        code = code.concat([0x41], W.s(handle), [0x41], W.s(k), [0x10, 0, 0x04, 0x40, 0x00, 0x0B]);
        code = code.concat([0x20], u(at), W.slot(0x29, most), [0x41, 1, 0x11, 2, 0, 0x20], u(at), [0x24, 0]);
        // What C# took says nothing about the depth.
        if (room) code = code.concat([0x23, 1, 0x20], was, [0x7D, 0x41, 0, 0x11, 1, 0, 0x7C, 0x24, 1]);
        for (i = 0; i < r.length; i++) code = code.concat([0x20], u(at), W.slot(W.load[r[i]], i));
        return code.concat([0x0B]);
      });
      return new WebAssembly.Instance(W.make(types, imports, sigs.map(function (_, i) { return i + 4; }), [[0x7F, 1, 0x41, 0, 0x0B], [0x7E, 1, 0x42, 0, 0x0B]], sigs.map(function (_, i) { return name("f" + i).concat([0], u(i + shift)); }).concat([name("top").concat([3, 0]), name("seen").concat([3, 1])]), bodies),
        { e: { m: wasmMemory, b: wasmTable.get(back), t: W.now, r: room } }).exports;
    },
    // Calls of its exports. c0, c1...: (registers, where the fuel stands, the first free register). The first result goes to the registers, the others to the free ones, as in C#.
    outward: function (guest, names, sigs, top, seen) {
      var W = WasmWeb, u = W.u, name = W.text, types = [[0x60, 3, 0x7F, 0x7F, 0x7F, 0], [0x60, 0, 1, 0x7E], [0x60, 1, 0x7E, 0]].concat(sigs.map(W.type)), n = sigs.length, given = { m: wasmMemory, f: guest["\u0001fuel"], t: top, s: seen };
      var imports = [name("e").concat(name("m"), W.own()), name("e").concat(name("f"), [3, 0x7E, 1]), name("e").concat(name("t"), [3, 0x7F, 1]), name("e").concat(name("s"), [3, 0x7E, 1])];
      names.forEach(function (one, i) { imports.push(name("e").concat(name("g" + i), [0], u(i + 3))); given["g" + i] = guest[one]; });
      var bodies = sigs.map(function (sig, k) {
        var a = sig.split(":")[0], r = sig.split(":")[1], code = u(1 + r.length).concat([1, 0x7F]);
        for (var i = 0; i < r.length; i++) code.push(1, W.letter[r[i]]);
        code = code.concat([0x23, 1, 0x21, 3, 0x20, 2, 0x24, 1, 0x20, 1, 0x29, 3, 0, 0x24, 0,
          // C# says behind the fuel whether it is deep already: then the first function of C# looks.
          0x20, 1, 0x29, 3, 8, 0x24, 2]);
        for (i = 0; i < a.length; i++) code = code.concat([0x20, 0], W.slot(W.load[a[i]], i));
        code = code.concat([0x10], u(k));
        for (i = r.length - 1; i >= 0; i--) code = code.concat([0x21], u(4 + i));
        for (i = 0; i < r.length; i++) code = code.concat([0x20, i ? 2 : 0, 0x20], u(4 + i), W.slot(W.store[r[i]], i));
        return code.concat([0x20, 1, 0x23, 0, 0x37, 3, 0, 0x20, 3, 0x24, 1, 0x0B]);
      }).concat([[0, 0x23, 0, 0x0B], [0, 0x20, 0, 0x24, 0, 0x0B]]);
      return new WebAssembly.Instance(W.make(types, imports, sigs.map(function () { return 0; }).concat([1, 2]), [], sigs.map(function (_, i) { return name("c" + i).concat([0], u(n + i)); }).concat([name("get").concat([0], u(2 * n)), name("set").concat([0], u(2 * n + 1))]), bodies), { e: given }).exports;
    },
    // Takes 128 KB of the stack and gives it back, before C# runs below a module: when there is no room, the module ends here and not a function of Unity in its middle. 32 calls, each with 500 numbers of Unity's memory that it needs behind the call too, so no engine can leave their places out.
    room: function () {
      if (WasmWeb.probe) return WasmWeb.probe;
      var W = WasmWeb, n = 500, code = [0, 0x20, 0, 0x45, 0x04, 0x40, 0x42, 0, 0x0F, 0x0B];
      for (var i = 0; i < n; i++) code = code.concat([0x20, 0, 0x29], [3], W.u(1024 + i * 8));
      code = code.concat([0x20, 0, 0x41, 1, 0x6B, 0x41, 0, 0x11, 0, 0]);
      for (i = 0; i < n; i++) code.push(0x85);
      code.push(0x0B);
      var m = new Uint8Array(W.head.concat(W.section(1, [1, 0x60, 1, 0x7F, 1, 0x7E]), W.section(2, W.many([W.text("e").concat(W.text("m"), W.own())])), W.section(3, [1, 0]), W.section(4, [1, 0x70, 0, 1]), W.section(7, W.many([W.text("p").concat([0, 0]), W.text("t").concat([1, 0])])), W.section(9, [1, 0, 0x41, 0, 0x0B, 1, 0]), W.section(10, W.many([W.u(code.length).concat(code)]))));
      return W.probe = new WebAssembly.Instance(new WebAssembly.Module(m), { e: { m: wasmMemory } }).exports.p;
    },

    // ---- what went wrong, as a number of TrapKind and a text of the standard
    why: function (e) {
      var W = WasmWeb, m = String(e && e.message || e);
      if (typeof e === "string") { W.said = e; return 1; }
      if (/memory/i.test(m) && !(e instanceof WebAssembly.RuntimeError)) { W.said = m; return 5; }
      if (e instanceof RangeError || /call stack|recursion/i.test(m)) { W.said = "call stack exhausted"; return 5; }
      if (e instanceof WebAssembly.CompileError) { W.said = m; return 2; }
      if (e instanceof WebAssembly.LinkError) { W.said = m; return 3; }
      if (WebAssembly.Exception && e instanceof WebAssembly.Exception) { W.said = "the module threw an exception"; return 6; }
      if (e instanceof WebAssembly.RuntimeError) {
        var known = [[/memory|out.of.bounds memory|index out of bounds/i, "out of bounds memory access"], [/unreachable/i, "unreachable"], [/remainder|div.*zero|zero/i, "integer divide by zero"], [/overflow|unrepresentable|trunc/i, "integer overflow"], [/signature|null function/i, "indirect call type mismatch"], [/table|bounds call_indirect/i, "undefined element"]];
        for (var i = 0; i < known.length; i++) if (known[i][0].test(m)) { W.said = known[i][1]; return 4; }
        W.said = m; return 4;
      }
      // Not of the module: Unity's own, such as the end of the program.
      throw e;
    }
  },

  // Writes the counter into a module and lets the browser read it, once for all instances. 0, or a TrapKind and one more.
  WasmWebTake__deps: ["$WasmWeb"],
  WasmWebTake: function (id, bytes, length, fuel) {
    var W = WasmWeb, t = performance.now();
    try {
      var made = W.rewrite(HEAPU8.slice(bytes, bytes + length), !!fuel), t1 = performance.now();
      var module = new WebAssembly.Module(made), t2 = performance.now();
      try { W.modules[id] = { module: module, imports: WebAssembly.Module.imports(module), exports: WebAssembly.Module.exports(module), counter: t1 - t, read: t2 - t1 }; }
      catch (e) { throw "the browser does not say what it imports and exports"; }
      return 0;
    } catch (e) { return W.why(e); }
  },
  // sigs: what the module imports, "ii:i" and ":l" with \u0002 between, then \u0003 and what it exports, "4=ii:i" for export 4, as UTF-8 with a 0 behind. Returns a handle, or below 0 a TrapKind.
  WasmWebOpen__deps: ["$WasmWeb", "$UTF8ToString"],
  WasmWebOpen: function (id, sigs, pages, fuel, room, back) {
    var W = WasmWeb;
    try {
      var parts = UTF8ToString(sigs).split("\u0003"), wants = parts[0] ? parts[0].split("\u0002") : [], gives = parts[1] ? parts[1].split("\u0002") : [];
      var known = W.modules[id], module = known.module, t2 = performance.now();
      var handle = W.list.indexOf(undefined); if (handle < 0) handle = W.list.length; W.list[handle] = null;
      W.now = new WebAssembly.Table({ element: "anyfunc", initial: 2 });
      var gone = known.exports, needs = known.imports, inward = wants.length ? W.inward(handle, wants, back, room ? W.room() : undefined) : { top: new WebAssembly.Global({ value: "i32", mutable: true }, 0), seen: new WebAssembly.Global({ value: "i64", mutable: true }, 0n) }, given = {};
      needs.forEach(function (one, i) { if (one.kind !== "function") throw "it imports a " + one.kind; (given[one.module] = given[one.module] || {})[one.name] = inward["f" + i]; });
      var guest = new WebAssembly.Instance(module, given).exports;
      if (!fuel) guest = Object.assign({ "\u0001fuel": new WebAssembly.Global({ value: "i64", mutable: true }, 0n) }, guest); else guest["\u0001most"].value = BigInt(pages);
      var outward = W.outward(guest, gives.map(function (g) { var k = parseInt(g); return k < 0 ? "\u0001start" : gone[k].name; }), gives.map(function (g) { return g.split("=")[1]; }), inward.top, inward.seen);
      W.now.set(0, outward.get); W.now.set(1, outward.set); W.now = null;
      W.list[handle] = { calls: gives.map(function (_, i) { return outward["c" + i]; }), fuel: guest["\u0001fuel"], memory: guest["\u0001mem"], module: module, guest: guest, times: [known.counter, known.read, performance.now() - t2] };
      return handle;
    } catch (e) { return -W.why(e); }
  },
  WasmWebCall__deps: ["$WasmWeb"],
  WasmWebCall: function (handle, k, registers, fuel, free) {
    var one = WasmWeb.list[handle];
    try { one.calls[k](registers, fuel, free); return 0; } catch (e) {
      var code = WasmWeb.why(e), left = one.fuel.value;
      if (left < 0n && WasmWeb.said === "unreachable") { WasmWeb.said = "out of fuel"; code = 5; }
      HEAP32[fuel >> 2] = Number(BigInt.asIntN(32, left)); HEAP32[(fuel >> 2) + 1] = Number(left >> 32n);
      return code;
    }
  },
  WasmWebForget__deps: ["$WasmWeb"],
  WasmWebForget: function (id) { delete WasmWeb.modules[id]; },
  WasmWebClose__deps: ["$WasmWeb"],
  WasmWebClose: function (handle) { WasmWeb.list[handle] = undefined; },
  WasmWebSaid__deps: ["$WasmWeb", "$stringToUTF8"],
  WasmWebSaid: function (to, most) { stringToUTF8(WasmWeb.said, to, most); },
  WasmWebTime__deps: ["$WasmWeb"],
  WasmWebTime: function (handle, i) { return WasmWeb.list[handle].times[i]; },

  // ---- the memory of the module, which is not Unity's
  WasmWebSize__deps: ["$WasmWeb"],
  WasmWebSize: function (handle) { var m = WasmWeb.list[handle].memory; return m ? m.buffer.byteLength / 65536 : 0; },
  WasmWebRead__deps: ["$WasmWeb"],
  WasmWebRead: function (handle, at, to, length) { HEAPU8.set(new Uint8Array(WasmWeb.list[handle].memory.buffer, at >>> 0, length), to); },
  WasmWebWrite__deps: ["$WasmWeb"],
  WasmWebWrite: function (handle, at, from, length) { new Uint8Array(WasmWeb.list[handle].memory.buffer, at >>> 0, length).set(HEAPU8.subarray(from, from + length)); }
});
