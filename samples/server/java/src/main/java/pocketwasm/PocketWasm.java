package pocketwasm;

import java.io.IOException;
import java.io.InputStream;
import java.io.UncheckedIOException;
import java.lang.annotation.Documented;
import java.lang.annotation.ElementType;
import java.lang.annotation.Retention;
import java.lang.annotation.RetentionPolicy;
import java.lang.annotation.Target;
import java.lang.reflect.InvocationTargetException;
import java.lang.reflect.Method;
import java.lang.reflect.Modifier;
import java.math.BigDecimal;
import java.nio.charset.StandardCharsets;
import java.security.SecureRandom;
import java.time.Duration;
import java.util.ArrayList;
import java.util.Arrays;
import java.util.Collections;
import java.util.Comparator;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Map;
import java.util.concurrent.ArrayBlockingQueue;
import java.util.concurrent.BlockingQueue;
import java.util.concurrent.CancellationException;
import java.util.concurrent.CountDownLatch;
import java.util.concurrent.LinkedBlockingQueue;
import java.util.concurrent.RejectedExecutionException;
import java.util.concurrent.ThreadLocalRandom;
import java.util.concurrent.TimeUnit;
import java.util.concurrent.locks.LockSupport;
import java.util.function.Function;
import java.util.regex.Matcher;
import java.util.regex.Pattern;
import java.util.stream.IntStream;
import run.endive.compiler.InterpreterFallback;
import run.endive.compiler.MachineFactoryCompiler;
import run.endive.runtime.CompiledModule;
import run.endive.runtime.HostFunction;
import run.endive.runtime.ImportValues;
import run.endive.runtime.Instance;
import run.endive.runtime.Machine;
import run.endive.runtime.Memory;
import run.endive.wasm.Parser;
import run.endive.wasm.WasmModule;
import run.endive.wasm.types.FunctionType;
import run.endive.wasm.types.ValType;

/**
 * Runs the scripts of your game on a server in Java: the same script with the same input gives the same bytes as in the game.
 *
 * <pre>{@code
 * PocketWasm engine = PocketWasm.load(); // once, when the server starts
 * Script rules = new Script("rules.lua", text);
 * long gold = engine.run(rules.call("reward", 12, 30, 80)).whole();
 * }</pre>
 *
 * One object is for all threads. It has threads of its own, one for each processor, and an engine in each. What you call waits until one is free. Nothing stays from one run to the next.
 */
public final class PocketWasm implements AutoCloseable {
  /** On an interface whose methods a script may call. The value is the name that the script uses. A method like getGold() becomes a value, game.gold, and every other one a function. */
  @Documented
  @Retention(RetentionPolicy.RUNTIME)
  @Target(ElementType.TYPE)
  public @interface Guest {
    String value();

    /** The names as the script knows them, in the order of the class in C#, such as "gold buy". Without it, by the alphabet. A script sees the order only in a list of all names, and in the addresses that Lua prints. */
    String order() default "";
  }

  /** Throw it in a method of your game to say no: the script gets the message as an error, and can catch it. Any other exception ends the script and comes out of run as it is. */
  public static class Refusal extends RuntimeException {
    public Refusal(String message) { super(message); }
  }

  /** A script, and what to do with it. Nothing changes it: each method gives a new one, so one can serve all threads. */
  public static final class Script {
    final String name, text, language;
    private String function;
    private List<Object> arguments = List.of();
    private Double clock;
    private Integer seed;
    private long steps = 20_000_000;
    private int megabytes = 32;
    private Duration time = Duration.ofSeconds(10);

    /** name: what an error calls it, "shop.js" or "rules.lua". Its ending says the language. */
    public Script(String name, String text) {
      if (!name.endsWith(".js") && !name.endsWith(".lua")) throw new IllegalArgumentException("a script ends in .js or .lua, and this one is " + name);
      this.name = name;
      this.text = text;
      language = name.substring(name.lastIndexOf('.') + 1);
    }

    private Script copy() {
      var s = new Script(name, text);
      s.function = function;
      s.arguments = arguments;
      s.clock = clock;
      s.seed = seed;
      s.steps = steps;
      s.megabytes = megabytes;
      s.time = time;
      return s;
    }

    /** Calls this function after the text has run. Its result is the answer. An argument is null, a boolean, a number, a String, a list or an array, or a Map with names. */
    public Script call(String function, Object... arguments) {
      for (Object one : arguments)
        // A script gets each number as a double.
        if (one instanceof Long && Math.abs((Long) one) > 1L << 53)
          throw new IllegalArgumentException(one + " has more digits than a number of a script: give it as a text");
      var s = copy();
      s.function = function;
      s.arguments = Collections.unmodifiableList(Arrays.asList(arguments.clone()));
      return s;
    }

    /** The time that the script sees, in milliseconds since 1970. Without it, now. Luck in JavaScript begins with it. */
    public Script clock(double milliseconds) { var s = copy(); s.clock = milliseconds; return s; }

    /** What luck in Lua begins with. Without it, another one each time. */
    public Script seed(int seed) { var s = copy(); s.seed = seed; return s; }

    /** How much it may use: steps, 20 million without this, and megabytes, 32. They end the script at the same place as in the game. */
    public Script limits(long steps, int megabytes) {
      if (steps < 1 || megabytes < 1 || megabytes > 32) throw new IllegalArgumentException("a script has 1 step or more, and 1 to 32 megabytes");
      var s = copy();
      s.steps = steps;
      s.megabytes = megabytes;
      return s;
    }

    /** The most that run may take, 10 seconds without this. It is for the server alone: a slow server ends here what a fast one does not. */
    public Script time(Duration most) { var s = copy(); s.time = most; return s; }

    private byte[] question() {
      var q = new LinkedHashMap<String, Object>();
      q.put("language", language);
      q.put("name", name);
      if (function != null) q.put("function", function);
      q.put("arguments", arguments);
      double now = clock != null ? clock : System.currentTimeMillis();
      if (now == Math.floor(now)) q.put("clock", (long) now);
      else q.put("clock", BigDecimal.valueOf(now));
      q.put("seed", seed != null ? seed : ThreadLocalRandom.current().nextInt());
      q.put("steps", steps);
      q.put("megabytes", megabytes);
      return join(Json.write(q), text.getBytes(StandardCharsets.UTF_8));
    }
  }

  /** What came out. */
  public static final class Answer {
    /** null, Boolean, Long, Double, String, List or Map. NaN and what else JSON lacks is null, and text says what it was. */
    public final Object value;

    /** The value as a person reads it. */
    public final String text;

    /** What the script printed, line by line, at most 65,536 characters. */
    public final List<String> prints;

    public final long steps, kilobytes;

    /** With these two the same comes out again. */
    public final double clock;

    public final int seed;

    @SuppressWarnings("unchecked")
    private Answer(Map<String, Object> r) {
      value = r.get("result");
      text = (String) r.get("text");
      prints = (List<String>) r.get("prints");
      steps = ((Number) r.get("steps")).longValue();
      kilobytes = ((Number) r.get("kilobytes")).longValue();
      clock = ((Number) r.get("clock")).doubleValue();
      seed = ((Number) r.get("seed")).intValue();
    }

    /** The value as a whole number, also 540.0. Anything else is an ArithmeticException. */
    public long whole() {
      if (value instanceof Long) return (Long) value;
      if (value instanceof Double && (double) (long) (double) (Double) value == (Double) value) return (long) (double) (Double) value;
      throw new ArithmeticException("the script gave no whole number: " + text);
    }

    /** The value as a number. Anything else is an ArithmeticException. */
    public double number() {
      if (value instanceof Number) return ((Number) value).doubleValue();
      throw new ArithmeticException("the script gave no number: " + text);
    }

    @Override
    public String toString() { return text; }
  }

  /** The script ended with an error, or a limit ended it. The message begins with the place, such as "rules.lua:5: so many are not in this level". */
  public static final class ScriptException extends RuntimeException {
    public enum Limit { STEPS, MEMORY, TIME }

    /** The name of the script. */
    public final String script;

    /** The line in the script, or 0 when nobody knows it. */
    public final int line;

    /** The limit that it came to, or null: then it is a mistake in the script. */
    public final Limit limit;

    /** The functions on the way to the error, as the language writes them. */
    public final String calls;

    /** What it printed before. */
    public final List<String> prints;

    ScriptException(String script, String error, Limit limit, List<String> prints) {
      super(error.split("\n(?=    at |stack traceback:)", 2)[0]);
      this.script = script;
      this.prints = prints;
      calls = error.substring(getMessage().length()).strip();
      Matcher place = Pattern.compile("^" + Pattern.quote(script) + ":(\\d{1,9}):").matcher(error);
      line = place.find() ? Integer.parseInt(place.group(1)) : 0;
      this.limit = limit != null ? limit
          : error.startsWith("the script was stopped: out of fuel") ? Limit.STEPS
          : getMessage().endsWith("InternalError: out of memory") || getMessage().equals("not enough memory") || getMessage().startsWith("the server has too little memory") ? Limit.MEMORY
          : null;
    }
  }

  // ---- what you call

  /** The engine in engine.wasm, which lies in the same jar, with a thread for each processor. It takes some seconds, and after it the first script is quick. */
  public static PocketWasm load() { return load(Runtime.getRuntime().availableProcessors()); }

  /** threads: how many scripts can run at the same time. Each one needs up to 110 MB of heap. */
  public static PocketWasm load(int threads) { return new PocketWasm(threads); }

  public Answer run(Script script) { return run(script, null); }

  /**
   * Runs it. game: an object of your own with an interface that has {@link Guest}. Its methods run on the thread that called run, so your transaction is there.
   *
   * @throws ScriptException for a mistake in the script, and at a limit
   * @throws RejectedExecutionException when no engine was free until the time was over
   * @throws CancellationException when somebody interrupted this thread
   */
  public Answer run(Script script, Object game) {
    Map<String, Object> r = Json.object(json(script, game));
    Object error = r.get("error");
    if (error == null) return new Answer(r);
    String text = (String) error;
    @SuppressWarnings("unchecked")
    var prints = (List<String>) r.getOrDefault("prints", List.of());
    throw new ScriptException(script.name, text.startsWith("script: ") ? text.substring(8) : text, null, prints);
  }

  /** The same as JSON, and an error of the script is in it: {"prints":[...],"text":"540","result":540,"steps":...}. These are the bytes of .NET. Only when the time is over it throws, as run does. */
  public String json(Script script, Object game) { return ask(script.question(), game, script.name, script.time); }

  /** Plays an event with its tests, before it goes to players. event: what tools/scripts/build.mjs made. tests: what plan() of compare.mjs makes, as JSON. steps: for one call. All tests together have five times as many. Gives JSON with the lines of check.mjs. */
  public String play(byte[] event, String tests, long steps, int megabytes, Duration time) {
    return ask(join("{\"tests\":" + tests.replace('\n', ' ') + ",\"steps\":" + steps + ",\"allSteps\":" + 5 * steps + ",\"megabytes\":" + megabytes + "}", event), null, "event", time);
  }

  /** Ends its threads. Who waits for a script gets a CancellationException. */
  @Override
  public void close() {
    isClosed = true;
    for (Thread one : threads) one.interrupt();
    for (Job job; (job = waiting.poll()) != null; ) job.said.offer(new CancellationException("the engine was closed"));
  }

  // ---- the threads

  private final WasmModule module;
  private final Function<Instance, Machine> machine;
  private final boolean hasDoor;
  private final List<Thread> threads = new ArrayList<>();
  private final BlockingQueue<Job> waiting = new LinkedBlockingQueue<>();
  private volatile boolean isClosed;
  private volatile Throwable failed;
  private byte[] startedMemory;
  private long[] startedGlobals;

  /** One question. The thread that asks sleeps at "said", and gets questions of the script there too. */
  private static final class Job {
    final byte[] question;
    final BlockingQueue<Object> said = new ArrayBlockingQueue<>(2);
    final BlockingQueue<String> answers = new ArrayBlockingQueue<>(1);
    Thread thread;
    boolean isOver, isStopped;

    Job(byte[] question) { this.question = question; }

    /** Only while the thread works for this one: a moment later it works for somebody else. */
    synchronized void stop() {
      isStopped = true;
      if (thread != null && !isOver) thread.interrupt();
    }

    synchronized boolean begins() {
      thread = Thread.currentThread();
      return !isStopped;
    }
  }

  private PocketWasm(int count) {
    CompiledModule made = ahead();
    try (InputStream file = made != null ? null : PocketWasm.class.getResourceAsStream("/engine.wasm")) {
      if (made == null && file == null) throw new IllegalStateException("there is no engine.wasm in the resources: README.md says how to build it");
      module = made != null ? made.wasmModule() : Parser.parse(file);
    } catch (IOException e) {
      throw new UncheckedIOException(e);
    }
    machine = made != null ? made.machineFactory() : Now.compile(module);
    hasDoor = module.importSection().importCount() > 0;
    var ready = new CountDownLatch(count);
    for (int i = 0; i < count; i++) {
      var one = new Thread(() -> work(ready), "pocketwasm-" + (i + 1));
      one.setDaemon(true);
      threads.add(one);
      one.start();
    }
    try {
      ready.await();
    } catch (InterruptedException e) {
      close();
      Thread.currentThread().interrupt();
      throw new CancellationException("interrupted while the engine started");
    }
    if (failed != null) {
      close();
      throw new IllegalStateException("the engine does not start: a wrong engine.wasm, or too little memory for " + count + " threads", failed);
    }
  }

  // What `mvn -Pahead` made of engine.wasm, or null.
  private static CompiledModule ahead() {
    try {
      return (CompiledModule) Class.forName("pocketwasm.Engine").getConstructor().newInstance();
    } catch (ClassNotFoundException e) {
      return null;
    } catch (ReflectiveOperationException e) {
      throw new IllegalStateException(e);
    }
  }

  // A class of its own: with the classes made ahead nobody needs Endive's compiler.
  private static final class Now {
    static Function<Instance, Machine> compile(WasmModule module) {
      // The JVM leaves methods above 8,000 bytes to its interpreter, and with Endive's own 8,000 the heart of our main loop is a little longer.
      if (System.getProperty("endive.hugeMethodLimit") == null) System.setProperty("endive.hugeMethodLimit", "4000");
      return MachineFactoryCompiler.builder(module).withMethodSplitting(true).withInterpreterFallback(InterpreterFallback.SILENT).compile();
    }
  }

  private void work(CountDownLatch ready) {
    Engine engine = null;
    while (!isClosed) {
      Job job = null;
      Object answer;
      try {
        if (engine == null) engine = new Engine();
        ready.countDown();
        job = waiting.take();
        if (!job.begins()) continue;
        Engine now = engine;
        // Until the answer is there: an engine that broke answers nobody any more.
        engine = null;
        answer = now.ask(job);
        engine = now;
      } catch (InterruptedException e) {
        answer = new CancellationException("the engine was closed");
      } catch (Throwable e) {
        answer = isClosed ? new CancellationException("the engine was closed") : new IllegalStateException("the engine broke at this, and a new one is there for the next", e);
        if (job == null) {
          // No engine at all. At the start load says so; later there may be memory again in a moment.
          if (ready.getCount() > 0) failed = e;
          ready.countDown();
          LockSupport.parkNanos(200_000_000);
        }
      }
      if (job != null) {
        // From here on nobody interrupts for this job. An interrupt that came a moment too late ends in take(), and takes no job with it.
        synchronized (job) { job.isOver = true; }
        job.said.offer(answer);
      }
    }
  }

  /** One instance of engine.wasm, for one thread. */
  private final class Engine {
    final Instance instance;
    final Memory memory;
    Job job;

    Engine() {
      var door = new HostFunction("game", "call", FunctionType.of(List.of(ValType.I32, ValType.I32, ValType.I32), List.of(ValType.I32)), this::call);
      var builder = Instance.builder(module).withStart(false).withMachineFactory(machine);
      instance = (hasDoor ? builder.withImportValues(ImportValues.builder().addFunction(door).build()) : builder).build();
      memory = instance.memory();
      // The first one starts both languages, which takes a second. All others begin where it stood then, also those that come when one broke.
      synchronized (PocketWasm.this) {
        if (startedMemory == null) {
          // Who knows the order of its tables can send names that all land in one place, which takes long. No answer depends on it.
          var random = new SecureRandom();
          instance.export("secret").apply(random.nextInt(), random.nextInt());
          instance.export("_initialize").apply();
          for (String name : List.of("start.js", "start.lua")) {
            var start = new Job(new Script(name, "").question());
            start.answers.add(Members.NONE.text);
            ask(start);
          }
          startedGlobals = IntStream.range(0, instance.globalCount()).mapToLong(i -> instance.global(i).getValue()).toArray();
          startedMemory = memory.readBytes(0, memory.pages() * Memory.PAGE_SIZE);
          return;
        }
      }
      for (int i = 0; i < startedGlobals.length; i++) instance.global(i).setValue(startedGlobals[i]);
      memory.grow(startedMemory.length / Memory.PAGE_SIZE - memory.pages());
      memory.write(0, startedMemory);
    }

    // tools/server/README.md has what the file understands.
    String ask(Job job) {
      this.job = job;
      int length = job.question.length;
      memory.write((int) instance.export("room").apply(length)[0], job.question);
      int at = (int) instance.export("ask").apply(length)[0];
      this.job = null;
      return new String(memory.readBytes(at + 4, memory.readInt(at)), StandardCharsets.UTF_8);
    }

    byte[] last;

    // The script uses the game. The one who asked answers, on his thread.
    long[] call(Instance instance, long... a) {
      int at = (int) a[0], length = (int) a[1], room = (int) a[2];
      if (length >= 0) {
        job.said.offer(new Call(memory.readString(at, length)));
        try {
          last = job.answers.take().getBytes(StandardCharsets.UTF_8);
        } catch (InterruptedException e) {
          throw new CancellationException();
        }
      }
      if (last.length <= room) memory.write(at, last);
      return new long[] {last.length};
    }
  }

  private static final class Call {
    final String question;

    Call(String question) { this.question = question; }
  }

  private String ask(byte[] question, Object game, String name, Duration time) {
    if (isClosed) throw new IllegalStateException("the engine is closed");
    Members members = game == null ? Members.NONE : Members.of(game.getClass());
    if (game != null && !hasDoor) throw new IllegalArgumentException("this engine.wasm has a game of its own: build it with GAME=tools/server/Door.cs");
    var job = new Job(question);
    long end = System.nanoTime() + time.toNanos();
    waiting.add(job);
    if (isClosed) close();
    try {
      for (;;) {
        Object said = job.said.poll(end - System.nanoTime(), TimeUnit.NANOSECONDS);
        if (said == null) {
          if (waiting.remove(job)) throw new RejectedExecutionException("all " + threads.size() + " engines were busy for " + time.toMillis() + " ms");
          throw new ScriptException(name, "the script was stopped: it took more than " + time.toMillis() + " ms", ScriptException.Limit.TIME, List.of());
        }
        if (said instanceof Call) {
          job.answers.add(members.answer(game, ((Call) said).question));
          continue;
        }
        if (said instanceof RuntimeException) throw (RuntimeException) said;
        String answer = (String) said;
        if (answer.startsWith("{\"wrong\":")) throw new IllegalArgumentException((String) Json.object(answer).get("wrong"));
        return answer;
      }
    } catch (InterruptedException e) {
      Thread.currentThread().interrupt();
      throw new CancellationException("interrupted while a script ran");
    } finally {
      // At a limit, and when a method of the game threw.
      waiting.remove(job);
      job.stop();
    }
  }

  private static byte[] join(String line, byte[] file) {
    byte[] head = (line + "\n").getBytes(StandardCharsets.UTF_8), all = Arrays.copyOf(head, head.length + file.length);
    System.arraycopy(file, 0, all, head.length, file.length);
    return all;
  }

  /** What a class shows to scripts: the methods of its interface with @Guest, and nothing else of Java. */
  private static final class Members {
    static final Members NONE = new Members("game\nc Game", Map.of());
    private static final ClassValue<Members> KNOWN = new ClassValue<>() {
      @Override
      protected Members computeValue(Class<?> type) { return read(type); }
    };
    final String text;
    final Map<String, Method> methods;

    private Members(String text, Map<String, Method> methods) {
      this.text = text;
      this.methods = methods;
    }

    static Members of(Class<?> type) { return KNOWN.get(type); }

    private static Members read(Class<?> type) {
      Class<?> shown = find(type);
      if (shown == null) throw new IllegalArgumentException(type.getName() + " has no interface with @Guest");
      var methods = new LinkedHashMap<String, Method>();
      List<String> order = Arrays.asList(shown.getAnnotation(Guest.class).order().split(" "));
      Method[] all = shown.getMethods();
      Arrays.sort(all, Comparator.comparing((Method m) -> order.indexOf(name(m))).thenComparing(PocketWasm.Members::name));
      var text = new StringBuilder(shown.getAnnotation(Guest.class).value() + "\nc " + shown.getSimpleName());
      for (Method m : all) {
        if (Modifier.isStatic(m.getModifiers())) continue;
        var letters = new StringBuilder();
        for (Class<?> one : m.getParameterTypes()) letters.append(letter(one, m));
        if (methods.put(name(m), m) != null) throw new IllegalArgumentException("a script cannot tell two methods with the name " + name(m) + " apart");
        m.setAccessible(true);
        text.append(isValue(m) ? "\ng " : "\nm ").append(name(m)).append(' ').append(letters).append(' ').append(letter(m.getReturnType(), m));
      }
      return new Members(text.toString(), methods);
    }

    private static Class<?> find(Class<?> type) {
      for (Class<?> c = type; c != null; c = c.getSuperclass()) {
        if (c.isInterface() && c.isAnnotationPresent(Guest.class)) return c;
        for (Class<?> one : c.getInterfaces()) {
          Class<?> found = find(one);
          if (found != null) return found;
        }
      }
      return null;
    }

    private static boolean isValue(Method m) { return m.getParameterCount() == 0 && m.getName().matches("get[A-Z].*") && m.getReturnType() != void.class; }

    private static String name(Method m) { return isValue(m) ? Character.toLowerCase(m.getName().charAt(3)) + m.getName().substring(4) : m.getName(); }

    private static char letter(Class<?> type, Method m) {
      if (type == String.class) return 's';
      if (type == int.class) return 'i';
      if (type == long.class) return 'l';
      if (type == double.class) return 'd';
      if (type == boolean.class) return 'b';
      if (type == void.class) return 'v';
      if (type == Object.class || type == List.class || type == Map.class || type.isArray()) return 'j';
      throw new IllegalArgumentException(m + ": a script knows String, int, long, double, boolean, List, Map and Object, and not " + type.getName());
    }

    // "+" and JSON, or "-" and why not.
    String answer(Object game, String question) {
      if (question.isEmpty()) return text;
      int line = question.indexOf('\n');
      Method m = methods.get(question.substring(0, line));
      Object[] a = Json.list(question.substring(line + 1)).toArray();
      for (int i = 0; i < a.length; i++) {
        Class<?> type = m.getParameterTypes()[i];
        if (type == int.class) a[i] = ((Number) a[i]).intValue();
        else if (type == double.class) a[i] = a[i] instanceof String ? Double.valueOf((String) a[i]) : (Double) ((Number) a[i]).doubleValue();
        else if (type == List.class && !(a[i] instanceof List) || type == Map.class && !(a[i] instanceof Map)) return "-" + name(m) + ": argument " + (i + 1) + " should be " + (type == List.class ? "a list" : "an object");
      }
      try {
        return "+" + Json.write(m.invoke(game, a));
      } catch (InvocationTargetException e) {
        Throwable why = e.getCause();
        if (why instanceof Refusal) return "-" + why.getMessage();
        if (why instanceof RuntimeException) throw (RuntimeException) why;
        if (why instanceof Error) throw (Error) why;
        throw new IllegalStateException(why);
      } catch (IllegalAccessException e) {
        throw new IllegalStateException(e);
      }
    }
  }
}
