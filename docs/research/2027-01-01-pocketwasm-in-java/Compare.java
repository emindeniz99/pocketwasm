import java.nio.file.*;
import java.time.*;
import java.util.*;

/**
 * Compare HOW ENGINE.wasm FOLDER [ANSWERS]: asks engine.wasm the questions that questions.mjs wrote, in one of the three runtimes. HOW is the class that stands in Endive.java, Graal.java or Wasmtime.java.
 * With ANSWERS, a folder of .NET's answers: how many of all are the same bytes. Without it: how long the first answer of a process takes, and five questions again and again for SECONDS each, 10 without it.
 */
class Compare {
  interface Engine { byte[] ask(byte[] question) throws Exception; }
  interface Runtime { Engine open(Path wasm) throws Exception; }

  static double since(long t) { return (System.nanoTime() - t) / 1e6; }

  public static void main(String[] a) throws Exception {
    Instant began = ProcessHandle.current().info().startInstant().get();
    var runtime = (Runtime) Class.forName(a[0]).getDeclaredConstructor().newInstance();
    Engine engine = runtime.open(Path.of(a[1]));
    long opened = Duration.between(began, Instant.now()).toMillis();
    List<String> names = Files.readAllLines(Path.of(a[2], "names.txt"));
    if (a.length > 3) {
      int same = 0;
      for (String name : names) {
        String n = name.substring(0, 3);
        byte[] got;
        try { got = engine.ask(Files.readAllBytes(Path.of(a[2], n + ".ask"))); } catch (Throwable e) { got = e.toString().getBytes(); engine = runtime.open(Path.of(a[1])); }
        if (Arrays.equals(got, Files.readAllBytes(Path.of(a[3], n + ".json")))) same++;
        else System.out.println("DIFFERENT " + name + ": " + new String(got, 0, Math.min(got.length, 300)));
      }
      System.out.println(same + " of " + names.size() + " are the bytes of .NET");
      return;
    }
    var first = System.getenv().getOrDefault("FIRST", "event gift");
    var order = new ArrayList<>(List.of("event gift", "event offer", "page 1-price.js", "page 7-lua.lua", "js an endless loop"));
    order.remove(first); order.add(0, first);
    double seconds = Double.parseDouble(System.getenv().getOrDefault("SECONDS", "10"));
    System.out.printf("%s: engine open %d ms after the start of the process%n", a[0], opened);
    for (String name : order) {
      String n = names.stream().filter(x -> x.substring(4).equals(name)).findFirst().get().substring(0, 3);
      byte[] question = Files.readAllBytes(Path.of(a[2], n + ".ask"));
      var times = new ArrayList<Double>();
      long all = System.nanoTime();
      while (times.size() < 2 || since(all) < seconds * 1000) {
        long t = System.nanoTime();
        engine.ask(question);
        times.add(since(t));
        if (times.size() == 1 && name.equals(first)) System.out.printf("first answer %d ms after the start of the process%n", Duration.between(began, Instant.now()).toMillis());
      }
      double one = times.get(0);
      Collections.sort(times);
      System.out.printf("%-22s first %7.1f  middle %7.1f  best %7.1f  rounds %d%n", name, one, times.get(times.size() / 2), times.get(0), times.size());
    }
    System.gc();
    var r = java.lang.Runtime.getRuntime();
    System.out.printf("heap %d MB, process %s%n", (r.totalMemory() - r.freeMemory()) >> 20, Files.readAllLines(Path.of("/proc/self/status")).stream().filter(x -> x.startsWith("VmRSS")).findFirst().orElse("?").replaceAll("\\s+", " "));
  }
}
