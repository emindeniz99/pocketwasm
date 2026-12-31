import java.nio.file.*;
import java.util.*;
import java.util.function.Function;
import run.endive.compiler.*;
import run.endive.runtime.*;
import run.endive.wasm.Parser;

/** Host answers|times ENGINE FOLDER HOW [TO]: asks engine.wasm each question of the folder, in Java with Endive. HOW: interpreter, compiler, split (the compiler makes smaller methods), or cached:FOLDER (split, and the classes are kept there). ONLY names some questions, SECONDS says how long each is asked again. */
class Host {
  static double since(long t) { return (System.nanoTime() - t) / 1e6; }

  public static void main(String[] a) throws Exception {
    long t = System.nanoTime();
    var module = Parser.parse(Path.of(a[1]));
    double parsed = since(t);
    t = System.nanoTime();
    Function<Instance, Machine> machine = null;
    if (!a[3].equals("interpreter")) {
      var b = MachineFactoryCompiler.builder(module).withInterpreterFallback(InterpreterFallback.WARN).withMethodSplitting(!a[3].equals("compiler"));
      if (a[3].startsWith("cached:")) {
        var folder = Files.createDirectories(Path.of(a[3].substring(7)));
        b.withCache(new Cache() {
          Path place(String key) { return folder.resolve(key.replaceAll("[^A-Za-z0-9.-]", "_")); }
          public byte[] get(String key) throws java.io.IOException { return Files.exists(place(key)) ? Files.readAllBytes(place(key)) : null; }
          public void putIfAbsent(String key, byte[] bytes) throws java.io.IOException { Files.write(place(key), bytes); }
        });
      }
      machine = b.compile();
    }
    double compiled = since(t);
    t = System.nanoTime();
    var p = new PocketWasm(module, machine, (name, arguments) -> name.equals("coins") ? "120" : "1");
    boolean times = a[0].equals("times");
    if (times) System.out.printf("parse\t%.0f%ncompile\t%.0f%ninstance and _initialize\t%.0f%n", parsed, compiled, since(t));
    var files = new ArrayList<Path>();
    try (var all = Files.newDirectoryStream(Path.of(a[2]), "*.ask")) { all.forEach(files::add); }
    Collections.sort(files);
    String only = System.getenv("ONLY");
    double seconds = Double.parseDouble(System.getenv().getOrDefault("SECONDS", "10"));
    for (Path file : files) {
      String name = file.getFileName().toString().replace(".ask", "");
      if (only != null && !List.of(only.split(" ")).contains(name)) continue;
      byte[] question = Files.readAllBytes(file);
      if (!times) { Files.writeString(Path.of(a[4], name + ".txt"), p.ask(question)); continue; }
      double first = 0, best = 1e9;
      long all = System.nanoTime();
      int rounds = 0;
      for (; rounds < 1000 && (rounds < 2 || since(all) < seconds * 1000); rounds++) {
        t = System.nanoTime();
        p.ask(question);
        double ms = since(t);
        if (rounds == 0) first = ms;
        best = Math.min(best, ms);
      }
      System.out.printf("%s\t%.1f\t%.1f\t%d rounds, %d MB%n", name, first, best, rounds, p.megabytes());
    }
    if (!times) return;
    System.gc();
    var r = Runtime.getRuntime();
    System.out.printf("heap after all\t%d MB%n", (r.totalMemory() - r.freeMemory()) >> 20);
  }
}
