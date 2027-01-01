import java.nio.charset.StandardCharsets;
import java.time.Duration;
import java.util.*;
import java.util.concurrent.*;
import java.util.concurrent.atomic.*;
import pocketwasm.PocketWasm;
import pocketwasm.PocketWasm.*;

/** What strangers and mistakes try with PocketWasm.java. -Dfirst=true: ends at the first thing that is wrong, for test/Faults/java.py. */
class Hostile {
  static int right, wrong;

  static synchronized void is(String what, boolean good, Object got) {
    if (good) right++;
    else {
      wrong++;
      System.out.println("WRONG " + what + ": " + got);
      if (Boolean.getBoolean("first")) Runtime.getRuntime().halt(1);
    }
  }

  interface Does { Object run() throws Exception; }

  /** What it gives, or what it throws. */
  static Object of(Does does) { try { return does.run(); } catch (Throwable e) { return e; } }

  static Script js(String text) { return new Script("x.js", text); }
  static Script lua(String text) { return new Script("x.lua", text); }

  @Guest("game")
  public interface Bag {
    String getOwner();
    int getGold();
    void buy(String thing, int price);
    Object same(Object value);
    String text(String s);
    long big(long n);
    double half(double n);
    boolean not(boolean b);
    List<Object> list(List<Object> all);
    Map<String, Object> names(Map<String, Object> all);
    String many(int n);
    void breaks();
  }

  static class Player implements Bag {
    final String owner;
    final Thread thread = Thread.currentThread();
    int gold;
    final List<String> bag = new ArrayList<>();
    Object last;
    Runnable at = () -> { };
    Player(String owner, int gold) { this.owner = owner; this.gold = gold; }
    public String getOwner() { if (Thread.currentThread() != thread) throw new IllegalStateException("another thread"); return owner; }
    public int getGold() { return gold; }
    public void buy(String thing, int price) {
      if (price > gold) throw new Refusal("not enough gold for " + thing);
      gold -= price;
      bag.add(thing);
    }
    public Object same(Object value) { last = value; return value; }
    public String text(String s) { last = s; return s; }
    public long big(long n) { last = n; return n; }
    public double half(double n) { last = n; return n / 2; }
    public boolean not(boolean b) { return !b; }
    public List<Object> list(List<Object> all) { last = all; return all; }
    public Map<String, Object> names(Map<String, Object> all) { last = all; return all; }
    public String many(int n) { return "ğ".repeat(n); }
    public void breaks() { at.run(); }
    public String secret() { return "the password"; }
  }

  @Guest("shop")
  public interface Shop { int price(String thing); }

  static boolean limit(Object got, ScriptException.Limit limit) { return got instanceof ScriptException && ((ScriptException) got).limit == limit; }

  public static void main(String[] a) throws Exception {
    PocketWasm engine = PocketWasm.load(2);
    Does works = () -> engine.run(js("[1, 2].map(x => x * 2).join()")).text;
    Runnable lives = () -> { for (int i = 0; i < 3; i++) { Object got = of(works); is("the engine lives on", "2,4".equals(got), got); } };

    is("the JVM can compile what it made of the engine", "4000".equals(System.getProperty("endive.hugeMethodLimit")), "see PocketWasm.java, Now");

    // Without an end.
    for (Script one : List.of(js("console.log('begins'); for (;;);"), lua("print('begins') while true do end"))) {
      Object got = of(() -> engine.run(one.limits(3_000_000, 16)));
      is("a loop without an end has one", limit(got, ScriptException.Limit.STEPS) && ((ScriptException) got).prints.equals(List.of("begins")), got);
    }
    lives.run();
    for (Script one : List.of(js("for (;;);"), lua("while true do end"), js("/^(a+)+$/.test('a'.repeat(40) + 'b')"), js("const a = []; for (;;) { a.push(a.length); if (a.length > 1e5) a.length = 0 }"))) {
      long t = System.nanoTime();
      Object got = of(() -> engine.run(one.limits(1_000_000_000_000L, 32).time(Duration.ofMillis(400))));
      long ms = (System.nanoTime() - t) / 1_000_000;
      is("the time ends it too", limit(got, ScriptException.Limit.TIME) && ms >= 400 && ms < 1500, ms + " ms " + got);
    }
    lives.run();

    // Too much.
    for (Script one : List.of(js("const a = []; for (;;) a.push(new Uint8Array(1e6))"), lua("local s = 'x' while true do s = s .. s end"))) {
      Object got = of(() -> engine.run(one.limits(20_000_000, 8)));
      is("too much memory is an error", limit(got, ScriptException.Limit.MEMORY), got);
    }
    is("more than the engine has", of(() -> js("").limits(1, 33)) instanceof IllegalArgumentException, "");
    lives.run();

    // Deep.
    { Object got = of(() -> engine.run(js("const f = n => f(n + 1) + 1; f(0)"))); is("a function that calls itself without an end", got instanceof ScriptException && ((ScriptException) got).getMessage().contains("RangeError") && ((ScriptException) got).limit == null, got); }
    { Object got = of(() -> engine.run(lua("local function f(n) return 1 + f(n + 1) end return f(0)"))); is("the same in Lua", got instanceof ScriptException, got); }
    for (String one : List.of("JSON.parse('['.repeat(1e5) + ']'.repeat(1e5))", "eval('('.repeat(1e5) + '1' + ')'.repeat(1e5))", "let a = []; for (let i = 0; i < 1e5; i++) a = [a]; a", "new RegExp('('.repeat(1e4) + ')'.repeat(1e4)).test('a')", "const o = { toString() { return '' + this } }; '' + o", "const p = new Proxy({}, { get: (t, k, r) => r[k] }); p.x")) {
      Object got = of(() -> engine.run(js(one)));
      is("deep in each other: " + one.substring(0, 20), got instanceof ScriptException || got instanceof Answer, got);
    }
    { // The game calls nobody back, but a script can nest what it asks of the game.
      var player = new Player("Ada", 100);
      Object got = of(() -> engine.run(js("let a = 1; for (let i = 0; i < 1000; i++) a = [a]; game.same(a)"), player));
      is("a value for the game that is too deep", got instanceof ScriptException, got);
    }
    lives.run();

    // Java itself.
    var reach = "const found = []; for (const k of ['getClass', 'class', 'hashCode', 'toString', 'equals', 'notify', 'wait', 'secret', 'getOwner', 'getGold', 'bag', 'owner_', 'finalize', 'clone', 'at', 'last', 'thread']) { let v; try { v = game[k] } catch (e) { v = undefined } if (v !== undefined && v !== Object.prototype[k]) found.push(k) }"
        + " for (const k of ['java', 'Java', 'Packages', 'JavaImporter', 'load', 'quit', 'require', 'process', 'std', 'os']) if (typeof globalThis[k] !== 'undefined') found.push(k); try { found.push(typeof game.constructor.constructor('return java')()) } catch {} found.join()";
    { Object got = of(() -> engine.run(js(reach), new Player("Ada", 1)).text); is("a script finds nothing of Java", "".equals(got), got); }
    { Object got = of(() -> engine.run(lua("local found = {} for _, k in ipairs { 'getClass', 'class', 'secret', 'getOwner', 'notify' } do local good, v = pcall(function() return game[k] end) if good and v ~= nil then found[#found + 1] = k end end for _, k in ipairs { 'io', 'os', 'require', 'dofile', 'debug', 'package', 'luajava' } do if _G[k] then found[#found + 1] = k end end return table.concat(found, ' ')"), new Player("Ada", 1)).text); is("nor in Lua", "".equals(got), got); }
    { Object got = of(() -> engine.run(js("Object.getOwnPropertyNames(Object.getPrototypeOf(game)).concat(Object.keys(game)).filter(k => k !== 'constructor').sort().join()"), new Player("Ada", 1)).text); is("only the names of the interface", got instanceof String && !((String) got).contains("secret") && !((String) got).contains("getClass"), got); }
    { Object got = of(() -> engine.run(js("game.gold = 5000; game.gold"), new Player("Ada", 1)).text); is("no script changes a value of the game", "1".equals(got) || got instanceof ScriptException, got); }

    // Garbage in place of a script.
    var random = new Random(7);
    String good = "const a = { b: [1, 'x', null] }; function f(x) { return `${x}` + a.b.length } try { f(2) } catch (e) { e.stack } game.gold";
    int answers = 0;
    for (int i = 0; i < 400; i++) {
      byte[] bytes = new byte[random.nextInt(300)];
      random.nextBytes(bytes);
      var text = new StringBuilder(i % 2 == 0 ? new String(bytes, i % 4 == 0 ? StandardCharsets.ISO_8859_1 : StandardCharsets.UTF_8) : good);
      if (i % 2 == 1) for (int k = random.nextInt(4); k >= 0; k--) text.setCharAt(random.nextInt(text.length()), (char) (random.nextInt(4) == 0 ? random.nextInt(65536) : 32 + random.nextInt(95)));
      Script one = i % 3 == 0 ? lua(text.toString()) : js(text.toString());
      Object got = of(() -> engine.run(one.limits(5_000_000, 16), new Player("Ada", 1)));
      if (got instanceof Answer) answers++;
      if (!(got instanceof Answer) && !(got instanceof ScriptException)) is("garbage is an error of the script", false, got + " " + text);
    }
    is("garbage is an error of the script, and some of it runs", answers > 10 && answers < 390, answers);
    for (String tests : List.of("{}", "{\"tests\":5}", "null", "nonsense", "{\"tests\":[null]}", "")) for (byte[] event : List.of(new byte[0], new byte[] {0, 'a', 's', 'm', 1, 0, 0, 0}, new byte[5000])) {
      Object got = of(() -> engine.play(event, tests, 100_000, 8, Duration.ofSeconds(20)));
      is("an event that is none, or tests", got instanceof IllegalArgumentException || got instanceof String && ((String) got).contains("\"error\""), got);
    }
    lives.run();

    // Mistakes say where.
    { Object got = of(() -> engine.run(new Script("rules.lua", "local a = 1\nprint(a)\nfunction f(x)\n  return x.y.z\nend").call("f", Map.of())));
      var e = got instanceof ScriptException ? (ScriptException) got : null;
      is("name, line, calls and prints of a mistake", e != null && e.line == 4 && e.script.equals("rules.lua") && e.limit == null && e.getMessage().startsWith("rules.lua:4: attempt to index a nil value") && !e.getMessage().contains("stack") && e.calls.startsWith("stack traceback:") && e.prints.equals(List.of("1")), got); }
    { Object got = of(() -> engine.run(new Script("a.b+c$.js", "1;\n\nnull.x")));  is("a name with signs of a pattern", got instanceof ScriptException && ((ScriptException) got).line == 3, got); }
    { Object got = of(() -> engine.run(js("throw new Error('a\\nb')"))); is("an error of two lines stays whole", got instanceof ScriptException && ((ScriptException) got).getMessage().equals("x.js:1:16: Error: a\nb") || got instanceof ScriptException && ((ScriptException) got).getMessage().endsWith("Error: a\nb"), got); }
    { Object got = of(() -> engine.run(lua("error('open until 12:30', 0)"))); is("a number in a message is no line", got instanceof ScriptException && ((ScriptException) got).line == 0 && ((ScriptException) got).getMessage().equals("open until 12:30"), got); }
    is("a script without a language", of(() -> new Script("x.py", "")) instanceof IllegalArgumentException, "");

    // What goes over and comes back.
    var ada = new Player("Ada", 100);
    String odd = "\"\\\n\t\u0001\u2028 çğ 👑 </script> {}[],:";
    { Object got = of(() -> engine.run(js("function f(x) { return game.text(x) }").call("f", odd), ada).value); is("a text with each kind of sign", odd.equals(got) && odd.equals(ada.last), got); }
    for (long n : new long[] {0, -1, 1L << 53, Long.MAX_VALUE, Long.MIN_VALUE}) { Object got = of(() -> engine.run(lua("return game.big(" + (n == Long.MIN_VALUE ? "math.mininteger" : n) + ")"), ada).whole()); is("a whole number of 64 bits", Long.valueOf(n).equals(got) && Long.valueOf(n).equals(ada.last), got); }
    for (String n : List.of("NaN", "Infinity", "-Infinity", "0.1", "-0", "5e-324", "1e300", "7")) { Object got = of(() -> engine.run(js("game.same(0); game.half(" + n + ") + ''"), ada)); double want = Double.parseDouble(n); is("a number", Double.isNaN(want) || Double.isInfinite(want) ? want == want ? ada.last.equals(want) : Double.isNaN((Double) ada.last) : ada.last.equals(want) && got instanceof Answer, got + " " + ada.last); }
    { Object got = of(() -> engine.run(lua("return tostring(game.half(14)) .. ' ' .. tostring(game.gold) .. ' ' .. tostring(game['not'](true))"), ada).text); is("7.0 stays a number with a point, and 100 a whole one", "7.0 100 false".equals(got), got); }
    { Object got = of(() -> engine.run(js("function f(x) { return game.same(x) }").call("f", Arrays.asList(1, 2.5, null, true, "a", List.of(), Map.of("a b", new int[] {1, 2}))), ada).value); is("lists and names", Arrays.asList(1L, 2.5, null, true, "a", List.of(), Map.of("a b", List.of(1L, 2L))).equals(got), got); }
    { Object got = of(() -> engine.run(js("game.list([1, 'a']).length + Object.keys(game.names({ x: 1, y: 2 })).join()"), ada).text); is("a list and a Map as parameters", "2x,y".equals(got), got); }
    { Object got = of(() -> engine.run(js("game.text('x'.repeat(100000)).length + game.text('👑'.repeat(20000)).length"), ada).whole()); is("more than the room for one answer", Long.valueOf(140000).equals(got), got); }
    for (int n : new int[] {32766, 32767, 32768, 200000}) { Object got = of(() -> engine.run(js("const s = game.many(" + n + "); s === 'ğ'.repeat(" + n + ")").limits(100_000_000, 32), new Player("Ada", 1)).value); is("an answer that is longer than the room for it", Boolean.TRUE.equals(got), n + " " + got); }
    { Object got = of(() -> engine.run(js("game.text('x'.repeat(2e6)).length"), ada)); is("a value of 2 MB is refused", got instanceof ScriptException, got); }
    for (String[] one : new String[][] {{"game.buy('x')", "buy: argument 2 is missing, it should be a whole number from -2147483648 to 2147483647"}, {"game.buy(1, 1)", "buy: argument 1 should be a text and is a whole number"}, {"game.buy('x', 1.5)", "buy: argument 2 should be a whole number from -2147483648 to 2147483647 and is a number"}, {"game.list({ a: 1 })", "list: argument 1 should be a list"}, {"game.buy('horse', 500)", "not enough gold for horse"}})
    { Object got = of(() -> engine.run(js("try { " + one[0] + " } catch (e) { e.message }"), ada).text); is("the message of " + one[0], one[1].equals(got), got); }
    is("a number that a script cannot hold", of(() -> js("").call("f", (1L << 53) + 1)) instanceof IllegalArgumentException, "");
    is("the largest that it can", of(() -> engine.run(js("function f(x) { return x }").call("f", 1L << 53)).whole()).equals(1L << 53), "");
    for (Object one : new Object[] {Double.NaN, new Object(), 'c', Thread.currentThread()}) is("a value that no script can get", of(() -> engine.run(js("").call("f", one))) instanceof IllegalArgumentException, one);
    is("a game without the sign", of(() -> engine.run(js("1"), new Object())) instanceof IllegalArgumentException, "");
    for (Script one : List.of(js("for (;;);").limits(300_000, 8), lua("error('no')"), js("undefined"), js("NaN"), js("true"), js("'540'"), lua("return {540}"))) is("nothing but a number is a number: " + of(() -> engine.json(one, null)), of(() -> engine.run(one).whole()) instanceof RuntimeException && of(() -> engine.run(one).number()) instanceof RuntimeException, "");
    is("half a number is no whole one", of(() -> engine.run(js("1.5")).whole()) instanceof ArithmeticException && of(() -> engine.run(js("'x'")).number()) instanceof ArithmeticException, "");

    // An exception of the game that is no Refusal is for the server, and no script sees it.
    { var mine = new UnsupportedOperationException("jdbc:secret");
      var player = new Player("Ada", 1);
      player.at = () -> { throw mine; };
      for (int i = 0; i < 3; i++) { Object got = of(() -> engine.run(js("try { game.breaks() } catch (e) { e.message }"), player)); is("an exception of the game comes out as it is", got == mine, got); }
    }
    lives.run();

    // The same again.
    { Answer one = engine.run(lua("return math.random()")), again = engine.run(lua("return math.random()").seed(one.seed).clock(one.clock)), other = engine.run(lua("return math.random()")); is("with its seed the same comes again, and else not", one.value.equals(again.value) && !one.value.equals(other.value) && one.steps == again.steps, one + " " + again + " " + other); }

    // Nobody sees anything of another one: 1,000 from 50 threads, each with a game of its own, on 2 engines.
    String leaves = "if (typeof left !== 'undefined' || [].left || Math.random === 7 || game.left) throw new Error('left: ' + left); globalThis.left = Array.prototype.left = Object.prototype.left = game.owner; const before = game.gold; game.buy('thing of ' + game.owner, 5); console.log(game.owner); [game.owner, before, game.gold].join()";
    Consumer<ExecutorService> many = pool -> {
      var all = new ArrayList<Future<?>>();
      var wrongs = new ConcurrentLinkedQueue<Object>();
      for (int i = 0; i < 1000; i++) {
        int n = i;
        all.add(pool.submit(() -> {
          var player = new Player("player " + n, 1000 + n);
          Object got = of(() -> {
            if (n % 10 == 3) return limit(of(() -> engine.run(js("globalThis.left = 'x'; for (;;);").limits(300_000, 8).time(Duration.ofMinutes(5)), player)), ScriptException.Limit.STEPS);
            if (n % 10 == 7) { Shop shop = thing -> n; return engine.run(lua("assert(not left and not game) left = 1 string.left = 1 return shop.price('x')").time(Duration.ofMinutes(5)), shop).whole() == n; }
            Answer r = engine.run(js(leaves).time(Duration.ofMinutes(5)), player);
            return r.text.equals("player " + n + "," + (1000 + n) + "," + (995 + n)) && r.prints.equals(List.of("player " + n)) && player.gold == 995 + n && player.bag.equals(List.of("thing of player " + n));
          });
          if (!Boolean.TRUE.equals(got)) wrongs.add(n + " " + got);
        }));
      }
      for (Future<?> one : all) of(one::get);
      is("1,000 at once, each with its own game", wrongs.isEmpty(), wrongs.size() + " " + wrongs.peek());
    };
    var pool = Executors.newFixedThreadPool(50);
    many.accept(pool);
    pool.shutdown();
    // Where Java has them, from 21 on.
    Object virtual = of(() -> Executors.class.getMethod("newVirtualThreadPerTaskExecutor").invoke(null));
    if (virtual instanceof ExecutorService) { many.accept((ExecutorService) virtual); ((ExecutorService) virtual).shutdown(); }

    // Who is interrupted, who finds nobody free, and the end.
    { var got = new AtomicReference<Object>();
      var flag = new AtomicBoolean();
      var one = new Thread(() -> { got.set(of(() -> engine.run(js("for (;;);").limits(1_000_000_000_000L, 8).time(Duration.ofMinutes(1))))); flag.set(Thread.currentThread().isInterrupted()); });
      one.start(); Thread.sleep(300); one.interrupt(); one.join(5000);
      is("an interrupted thread does not wait", got.get() instanceof CancellationException && flag.get(), got.get()); }
    lives.run();
    { var busy = new ArrayList<Thread>();
      for (int i = 0; i < 2; i++) { var one = new Thread(() -> of(() -> engine.run(js("for (;;);").limits(1_000_000_000_000L, 8).time(Duration.ofMillis(1500))))); busy.add(one); one.start(); }
      Thread.sleep(300);
      Object got = of(() -> engine.run(js("1").time(Duration.ofMillis(200))));
      is("nobody is free", got instanceof RejectedExecutionException, got);
      for (Thread one : busy) one.join(); }
    lives.run();
    { // A method of the game that is slow: the time of the script goes on, and nobody interrupts the method.
      var player = new Player("Ada", 1);
      var cut = new AtomicBoolean();
      player.at = () -> { try { Thread.sleep(500); } catch (InterruptedException e) { cut.set(true); } };
      Object got = of(() -> engine.run(js("game.breaks(); for (;;);").limits(1_000_000_000_000L, 8).time(Duration.ofMillis(300)), player));
      is("a slow method of the game counts", limit(got, ScriptException.Limit.TIME) && !cut.get(), got + " " + cut); }
    lives.run();
    { // A method of the game that runs a script: with two engines there is one left.
      var player = new Player("Ada", 1);
      player.at = () -> player.owner.length();
      Object got = of(() -> engine.run(js("game.same(1)"), new Player("Ada", 1) { public Object same(Object v) { return engine.run(js("41 + 1")).whole(); } }).whole());
      is("a game that runs a script itself", Long.valueOf(42).equals(got), got); }
    { var got = new AtomicReference<Object>();
      var one = new Thread(() -> got.set(of(() -> engine.run(js("for (;;);").limits(1_000_000_000_000L, 8).time(Duration.ofMinutes(1))))));
      one.start(); Thread.sleep(300); engine.close(); one.join(5000);
      is("the end comes to who waits", got.get() instanceof CancellationException, got.get());
      is("and nobody asks after it", of(works) instanceof IllegalStateException, "");
      Thread.sleep(500);
      is("no thread stays", Thread.getAllStackTraces().keySet().stream().noneMatch(t -> t.getName().startsWith("pocketwasm")), ""); }
    System.out.println("hostile: " + right + " right, " + wrong + " wrong");
    System.exit(wrong == 0 ? 0 : 1);
  }

  interface Consumer<T> { void accept(T t); }
}
