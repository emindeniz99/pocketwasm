import java.nio.file.*;
import java.time.*;
import java.util.*;
import java.util.concurrent.atomic.*;
import pocketwasm.PocketWasm;
import pocketwasm.PocketWasm.Script;

/** Times FOLDER THREADS SECONDS SAMPLE: PocketWasm.java of samples/server/java, with a question of questions.mjs in FOLDER and the rules.lua of the folder SAMPLE. It measures load, the first answer, each again and again, and how many in a second on THREADS threads. */
class Times {
  static double since(long t) { return (System.nanoTime() - t) / 1e6; }

  // What the threads of the engines took of the processor, in nanoseconds: on a machine with other work the clock says little.
  static long cpu() {
    var threads = java.lang.management.ManagementFactory.getThreadMXBean();
    return Thread.getAllStackTraces().keySet().stream().filter(x -> x.getName().startsWith("pocketwasm-")).mapToLong(x -> threads.getThreadCpuTime(x.getId())).sum();
  }

  public static void main(String[] a) throws Exception {
    Instant began = ProcessHandle.current().info().startInstant().get();
    int threads = Integer.parseInt(a[1]);
    double seconds = Double.parseDouble(a[2]);
    String rules = Files.readString(Path.of(a[3], "rules.lua"));
    byte[] ask = Files.readAllBytes(Path.of(a[0], "104.ask"));
    int line = 0;
    while (ask[line] != '\n') line++;
    String head = new String(ask, 0, line);
    String tests = head.substring(head.indexOf("\"tests\":") + 8, head.lastIndexOf(",\"steps\""));
    byte[] event = Arrays.copyOfRange(ask, line + 1, ask.length);
    String shop = "const prices = { potion: 30, shield: 70 }; function total(list) { return list.reduce((n, x) => n + prices[x], 0) }";

    long t = System.nanoTime();
    var engine = PocketWasm.load(threads);
    System.out.printf("load: %.0f ms, %d ms after the start of the process, which took %d ms of all processors%n", since(t), Duration.between(began, Instant.now()).toMillis(), ProcessHandle.current().info().totalCpuDuration().get().toMillis());
    var work = new LinkedHashMap<String, Runnable>();
    work.put("the claim, Lua", () -> { if (engine.run(new Script("rules.lua", rules).call("reward", 12, 30, 80)).whole() != 540) throw new IllegalStateException(); });
    work.put("a small script, JavaScript", () -> { if (engine.run(new Script("shop.js", shop).call("total", List.of("potion", "shield"))).whole() != 100) throw new IllegalStateException(); });
    work.put("offer.ts with its 3 tests", () -> engine.play(event, tests, 4_000_000, 32, Duration.ofMinutes(1)));
    work.put("an endless loop, 20 million steps", () -> engine.json(new Script("x.js", "for (;;);"), null));
    for (var one : work.entrySet()) {
      t = System.nanoTime();
      one.getValue().run();
      double first = since(t);
      var all = new ArrayList<Double>();
      long from = System.nanoTime(), half = 0, runs = 0;
      while (all.size() < 3 || since(from) < seconds * 1000) {
        if (half == 0 && since(from) > seconds * 500) { half = cpu(); runs = all.size(); }
        t = System.nanoTime();
        one.getValue().run();
        all.add(since(t));
      }
      double processor = (cpu() - half) / 1e6 / (all.size() - runs);
      var late = new ArrayList<>(all.subList(all.size() / 2, all.size()));
      Collections.sort(late);
      var count = new AtomicInteger();
      var people = new ArrayList<Thread>();
      long began2 = System.nanoTime();
      for (int i = 0; i < threads; i++) people.add(new Thread(() -> { do { one.getValue().run(); count.incrementAndGet(); } while (since(began2) < seconds * 1000); }));
      people.forEach(Thread::start);
      for (Thread p : people) p.join();
      System.out.printf("%-36s first %7.1f ms, later %7.1f ms, of a processor %7.1f ms, %7.1f in a second on %d%n", one.getKey(), first, late.get(late.size() / 2), processor, count.get() * 1000 / since(began2), threads);
    }
    System.gc();
    var r = Runtime.getRuntime();
    System.out.printf("heap %d MB, of %d; %s%n", (r.totalMemory() - r.freeMemory()) >> 20, r.maxMemory() >> 20, Files.readAllLines(Path.of("/proc/self/status")).stream().filter(x -> x.startsWith("VmHWM")).findFirst().orElse("?").replaceAll("\\s+", " "));
  }
}
