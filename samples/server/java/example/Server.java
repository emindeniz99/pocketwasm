import com.sun.net.httpserver.HttpExchange;
import com.sun.net.httpserver.HttpServer;
import java.io.IOException;
import java.net.InetSocketAddress;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.nio.file.Path;
import java.util.Map;
import java.util.concurrent.Executors;
import java.util.concurrent.RejectedExecutionException;
import java.util.function.Function;
import java.util.stream.Collectors;
import java.util.stream.Stream;
import pocketwasm.PocketWasm;
import pocketwasm.PocketWasm.Guest;
import pocketwasm.PocketWasm.Refusal;
import pocketwasm.PocketWasm.Script;
import pocketwasm.PocketWasm.ScriptException;

/** An example to copy: two addresses, with the server that is in each JDK. README.md says how to start it. */
public class Server {
  /** What a script may do with a player. The class of your game in C# has the same. */
  @Guest("game")
  public interface Game {
    int getGold();
    void buy(String thing, int price);
  }

  /** One player. A real server reads him from its database, and writes him back when the script ended well. */
  static class Player implements Game {
    int gold = 120;

    public int getGold() { return gold; }

    public void buy(String thing, int price) {
      if (price < 0 || price > gold) throw new Refusal("not enough gold for " + thing);
      gold -= price;
    }
  }

  public static void main(String[] a) throws IOException {
    PocketWasm engine = PocketWasm.load();
    Script rules = new Script("rules.lua", Files.readString(Path.of(a[0], "rules.lua"))), shop = new Script("shop.js", Files.readString(Path.of(a[0], "shop.js")));
    // Java gets quick with what it does often: so the first player does not wait.
    for (int i = 0; i < 100; i++) {
      engine.run(rules.call("reward", 12, 30, 80));
      engine.run(shop.call("buy", "potion"), new Player());
    }

    var server = HttpServer.create(new InetSocketAddress("127.0.0.1", Integer.getInteger("port", 8080)), 0);
    // From Java 21 on: newVirtualThreadPerTaskExecutor().
    server.setExecutor(Executors.newCachedThreadPool());
    // "I won 540 gold": the server plays the rules again and compares.
    answer(server, "/claim", q -> {
      long gold = engine.run(rules.call("reward", number(q, "level"), number(q, "kills"), number(q, "seconds"))).whole();
      return "{\"right\":" + (gold == number(q, "gold")) + ",\"gold\":" + gold + "}";
    });
    // A script that changes something, through your own methods.
    answer(server, "/buy", q -> "{\"gold\":" + engine.run(shop.call("buy", q.get("thing")), new Player()).whole() + "}");
    server.start();
    System.out.println("http://127.0.0.1:8080/claim?level=12&kills=30&seconds=80&gold=540");
  }

  static int number(Map<String, String> q, String name) { return Integer.parseInt(q.getOrDefault(name, "")); }

  static void answer(HttpServer server, String path, Function<Map<String, String>, String> does) {
    server.createContext(path, exchange -> {
      try {
        String query = exchange.getRequestURI().getQuery();
        send(exchange, 200, does.apply(Stream.of((query == null ? "" : query).split("&")).map(x -> x.split("=", 2)).filter(x -> x.length == 2).collect(Collectors.toMap(x -> x[0], x -> x[1], (x, y) -> y))));
      } catch (ScriptException e) {
        // The rules said no, or a script has a mistake: e.script, e.line and e.calls say where.
        send(exchange, 422, e.getMessage());
      } catch (RejectedExecutionException e) {
        send(exchange, 503, "too many at once");
      } catch (NumberFormatException e) {
        send(exchange, 400, "a number is missing");
      } catch (RuntimeException e) {
        // Such as rules that gave no number. Whatever it was: nobody gets a yes.
        e.printStackTrace();
        send(exchange, 500, "a fault of this server");
      }
    });
  }

  static void send(HttpExchange exchange, int status, String text) throws IOException {
    byte[] bytes = text.getBytes(StandardCharsets.UTF_8);
    exchange.sendResponseHeaders(status, bytes.length);
    try (var body = exchange.getResponseBody()) { body.write(bytes); }
  }
}
