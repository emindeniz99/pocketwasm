package pocketwasm;

import java.nio.file.*;
import java.time.Duration;
import java.util.*;

/** Cases FROM TO THREADS [door]: answers each question NAME.ask of java.mjs with NAME.json, as a server would: by Script, run and play. door: the class of the demo page stands here, in Java, and no longer in the engine. Each thread plays all of them, and an answer that is not that of the others is an error. */
class Cases {
  @PocketWasm.Guest(value = "game", order = "player level gold buy bag")
  public interface Game {
    String getPlayer();
    int getLevel();
    int getGold();
    void buy(String thing, int price);
    String[] bag();
  }

  static final class Ada implements Game {
    private int gold = 120;
    private final List<String> bag = new ArrayList<>();
    public String getPlayer() { return "Ada"; }
    public int getLevel() { return 7; }
    public int getGold() { return gold; }
    public void buy(String thing, int price) {
      if (price < 0 || price > gold) throw new PocketWasm.Refusal("not enough gold for " + thing);
      gold -= price;
      bag.add(thing);
    }
    public String[] bag() { return bag.toArray(new String[0]); }
  }

  static String answer(PocketWasm engine, byte[] ask, boolean door) {
    int line = 0;
    while (ask[line] != '\n') line++;
    Map<String, Object> q = Json.object(new String(ask, 0, line, java.nio.charset.StandardCharsets.UTF_8));
    byte[] file = Arrays.copyOfRange(ask, line + 1, ask.length);
    long steps = (Long) q.get("steps");
    int megabytes = ((Long) q.get("megabytes")).intValue();
    Duration time = Duration.ofMinutes(5);
    if (q.containsKey("tests")) return engine.play(file, Json.write(q.get("tests")), steps, megabytes, time);
    var script = new PocketWasm.Script((String) q.get("name"), new String(file, java.nio.charset.StandardCharsets.UTF_8)).seed(((Long) q.get("seed")).intValue()).limits(steps, megabytes).time(time);
    // A server has whole milliseconds. Two cases have parts of one.
    Object clock = q.get("clock");
    script = clock instanceof Long ? script.clock((Long) clock) : script.clock((Double) clock);
    if (q.containsKey("function")) script = script.call((String) q.get("function"), ((List<?>) q.get("arguments")).toArray());
    return engine.json(script, door ? new Ada() : null);
  }

  public static void main(String[] a) throws Exception {
    int threads = Integer.parseInt(a[2]);
    boolean door = a.length > 3;
    var files = new ArrayList<Path>();
    try (var all = Files.newDirectoryStream(Path.of(a[0]), "*.ask")) { all.forEach(files::add); }
    Collections.sort(files);
    var wrong = Collections.synchronizedList(new ArrayList<String>());
    try (var engine = PocketWasm.load(threads)) {
      var everybody = new ArrayList<Thread>();
      for (int t = 0; t < threads; t++) {
        int first = t;
        var one = new Thread(() -> {
          // Each begins at another place, so that different ones run beside each other.
          for (int i = 0; i < files.size(); i++) {
            Path file = files.get((i + first * files.size() / threads) % files.size());
            try {
              Path to = Path.of(a[1], file.getFileName().toString().replace(".ask", first == 0 ? ".json" : "." + first));
              Files.writeString(to, answer(engine, Files.readAllBytes(file), door));
            } catch (Throwable e) {
              wrong.add(file.getFileName() + ": " + e);
            }
          }
        });
        everybody.add(one);
        one.start();
      }
      for (Thread one : everybody) one.join();
    }
    wrong.forEach(System.out::println);
    System.exit(wrong.isEmpty() ? 0 : 1);
  }
}
