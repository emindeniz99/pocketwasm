// The same for each engine for JavaScript that a phone has. The app gives before: app.now() in ms, app.say(line), app.told(number).
// Files come as base64, because a JSContext has no way to read one.
function bytes(text) {
  const letters = 'ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789+/', of = new Uint8Array(128);
  for (let i = 0; i < 64; i++) of[letters.charCodeAt(i)] = i;
  const size = (text.length / 4) * 3 - (text.endsWith('==') ? 2 : text.endsWith('=') ? 1 : 0), to = new Uint8Array(size);
  for (let i = 0, o = 0; i < text.length; i += 4) {
    const n = (of[text.charCodeAt(i)] << 18) | (of[text.charCodeAt(i + 1)] << 12) | (of[text.charCodeAt(i + 2)] << 6) | of[text.charCodeAt(i + 3)];
    if (o < size) to[o++] = n >> 16;
    if (o < size) to[o++] = n >> 8;
    if (o < size) to[o++] = n;
  }
  return to;
}

function tiny(file) {
  const made = new WebAssembly.Instance(new WebAssembly.Module(bytes(file)), { app: { told: (n) => app.told(n) } }).exports;
  globalThis.add = made.add;
  globalThis.back = made.back;
  return made.add(20, 22);
}

// A clock in a page has steps of 0.1 or 1 ms. So a program runs until 40 ms are over, and the time of one is the mean; the best of five such turns counts.
function time(what, run) {
  let result = run(), count = 1, best = Infinity;
  for (;;) {
    const from = app.now();
    for (let i = 0; i < count; i++) result = run();
    if (app.now() - from >= 40) break;
    count *= 2;
  }
  for (let turn = 0; turn < 5; turn++) {
    const from = app.now();
    for (let i = 0; i < count; i++) result = run();
    best = Math.min(best, (app.now() - from) / count);
  }
  app.say(what + '\t' + best.toPrecision(4) + '\t' + result);
}

function inside() {
  let sum = 0;
  time('a loop of 100,000 calls of add from JavaScript', () => { for (let i = 0; i < 100000; i++) sum = add(sum, i); return sum | 0 && 1; });
}

// bench/programs/Loads.cs in JavaScript.
function programs(plain, quick, games) {
  const c = new WebAssembly.Instance(new WebAssembly.Module(bytes(plain))).exports;
  for (const [name, n] of [['loop', 3000000], ['fib', 24], ['sieve', 3], ['planets', 3000], ['matrix', 2], ['checksum', 1], ['sort', 5000], ['particles', 50]]) time('C ' + name, () => c[name](n));
  const file = bytes(quick);
  let js;
  const start = () => { js = new WebAssembly.Instance(new WebAssembly.Module(file)).exports; js._initialize(); js.qjs_init(); return 0; };
  time('QuickJS starts', start);
  start();
  const run = (text) => {
    const at = js.wasm_malloc(text.length + 1), to = new Uint8Array(js.memory.buffer);
    for (let i = 0; i < text.length; i++) to[at + i] = text.charCodeAt(i);
    to[at + text.length] = 0;
    return js.qjs_get_float64(js.qjs_eval(at, text.length, at + text.length, 0));
  };
  run('function fib(n){return n<2?n:fib(n-1)+fib(n-2)} function obj(n){let a=[];for(let i=0;i<n;i++)a.push({x:i,y:i*2});let s=0;for(const o of a)s+=o.x+o.y;return s} 0');
  time('JS fib(20)', () => run('fib(20)'));
  time('JS 20,000 objects', () => run('obj(20000)'));
  const text = games.trimEnd().replace(/;$/, '');
  run('var G=(' + text.slice(text.indexOf('(function')) + ');0');
  for (const n of ['entities', 'vectors', 'particles', 'path', 'events', 'inventory', 'results', 'behaviour', 'parse']) time('JS ' + n, () => run('Number(G.game_' + n + '(Math.ceil(G.game_' + n + '.steps/20)))'));
}
