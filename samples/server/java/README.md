# Your game's scripts on a server in Java

A class that runs a script of your game in a backend in Java. **The same script with the same input gives the same bytes as in the game:** result, printed lines, errors with their lines, steps and memory. Copy it and change it.

```java
PocketWasm engine = PocketWasm.load();                                  // once, when the server starts
Script rules = new Script("rules.lua", text);
long gold = engine.run(rules.call("reward", 12, 30, 80)).whole();       // for each request
```

It is plain Java, without native code, for **Java 11 and newer**, and is tested with 11 and 25. [Endive](https://github.com/bytecodealliance/endive) of the Bytecode Alliance runs the engine.

| File | |
|---|---|
| `src/main/java/pocketwasm/PocketWasm.java`, `Json.java` | what you copy |
| `src/main/resources/engine.wasm` | PocketWasm in one file, 3.2 MB. It is not in git: [tools/server](../../../tools/server/README.md) builds it |
| `example/Server.java`, `rules.lua`, `shop.js` | an example with the web server that is in each JDK: did the player earn that? |
| `pom.xml` | for Maven, with the two packages that it needs |

## Try it

You need Maven and a JDK of 11 or newer, and for the build of the engine Linux x64 and the SDK of .NET 10.

```sh
GAME=tools/server/Door.cs tools/server/build.sh out/java && cp out/java/engine.wasm samples/server/java/src/main/resources/
cd samples/server/java
mvn package
java -cp "target/pocketwasm-server-0.jar:target/lib/*" example/Server.java example
```

It says its address when it is ready, after some seconds. Then in another terminal:

```sh
curl "http://127.0.0.1:8080/claim?level=12&kills=30&seconds=80&gold=540"     # {"right":true,"gold":540}
curl "http://127.0.0.1:8080/claim?level=12&kills=30&seconds=80&gold=5400"    # {"right":false,"gold":540}
curl "http://127.0.0.1:8080/buy?thing=horse"                                 # shop.js:4:26: Error: not enough gold for horse
```

**The rules lie on your server.** Never take the script from the player. Rules that fail or come to a limit are an exception, so such a claim is never right. What the server can prove that way, and what not: [did the player earn that?](../worker/README.md#did-the-player-earn-that)

## Put it into your server

Copy the two files and `engine.wasm`, and add the two packages. Both have the licence Apache 2.0, and bring ASM with them, BSD:

```xml
<dependency><groupId>run.endive</groupId><artifactId>runtime</artifactId><version>1.3.1</version></dependency>
<dependency><groupId>run.endive</groupId><artifactId>compiler</artifactId><version>1.3.1</version></dependency>
```

In Gradle: `implementation("run.endive:runtime:1.3.1")` and `implementation("run.endive:compiler:1.3.1")`.

**In Spring Boot:**

```java
@Configuration
class Scripts {
  @Bean PocketWasm pocketWasm() { return PocketWasm.load(); }
}

@RestController
class Claims {
  record Claim(int level, int kills, int seconds, Long gold) {}
  final PocketWasm engine;
  final Script rules;

  Claims(PocketWasm engine, @Value("classpath:rules.lua") Resource file) throws IOException {
    this.engine = engine;
    rules = new Script("rules.lua", file.getContentAsString(StandardCharsets.UTF_8));
  }

  @PostMapping("/claim")
  boolean claim(@RequestBody Claim c) {
    long gold = engine.run(rules.call("reward", c.level(), c.kills(), c.seconds())).whole();
    return c.gold() != null && c.gold() == gold;
  }
}
```

## The functions of your game

What scripts call as `game.buy("potion", 30)` stands in an interface:

```java
@Guest("game")
public interface Game {
  int getGold();                         // game.gold
  void buy(String thing, int price);     // game.buy(thing, price)
}

long left = engine.run(new Script("shop.js", "game.buy('potion', 30); game.gold"), player).whole();
```

- **A script sees these names and nothing else** of your class or of Java. Types: `String`, `int`, `long`, `double`, `boolean`, `List`, `Map`, and `Object` for any of them. Wrong arguments of a script are an error for the script, with the words that it gets in the game.
- **To say no, throw `Refusal`.** The script gets the message and can catch it. Any other exception ends the script and comes out of `run` as it is, so no script sees what your database said.
- **They run on the thread that called `run`,** so your transaction and your user are there.
- **Write into the database when `run` came back,** and not in each method: a script that ends with an error has perhaps done half.
- No objects with methods of their own, and no answers that come later. The class of your game in C# can have both.

The other way is the class in C# that your game has: `GAME=path/to/Game.cs` in place of `Door.cs` puts it into the engine, [as for the Worker](../worker/README.md#your-own-game). Then `run` takes no game.

## What happens when

| | |
|---|---|
| a mistake in the script | `ScriptException` with `script`, `line`, `calls` and `prints`. Its message begins with the place |
| too many steps, too much memory | the same, with `limit`. Without `limits(steps, megabytes)` a script has 20 million steps and 32 MB, which is also the most memory there is |
| it takes too long | the same, `limit` is `TIME`. Without `time(...)` after 10 seconds. **Let the steps end a script:** they do it at the same place as in the game, and the time does not |
| all engines are busy until the time is over | `RejectedExecutionException`, for a 503 |
| your thread is interrupted | `CancellationException` |

- **One `PocketWasm` is for all threads,** virtual ones too. It has a thread for each processor, each with an engine of its own, and who comes later waits. So scripts never take more than these threads.
- **Nothing stays from one run to the next:** each script gets new memory.
- **Arguments of more than 2,000 bytes cost steps,** 30 for each byte more.
- **The same again:** the answer has `clock` and `seed`. With `script.clock(...)` and `seed(...)` the same comes out. [What the game sends home for that](../../../docs/script-host.md#run-it-again-on-a-server).
- **A method of the game that calls `run` itself** needs a second engine. When all are in such a method, they wait for each other until the time is over.
- `json(script, game)` gives the answer as the JSON of [the Worker](../worker/README.md#what-you-can-ask), and `play(...)` plays an event with its tests before it goes to players.

## How fast

Java 25 on a cloud machine with 4 cores and a little other work on it, with a heap of 1 GB. On a busy one they can be twice as long. [How it was measured](../../../docs/research/2027-01-01-pocketwasm-in-java.md).

| | the first one after `load()` | later | in a second, 1 thread | 4 threads |
|---|---:|---:|---:|---:|
| the claim, in Lua | 70 to 220 ms | 7 to 13 ms | 100 to 130 | 150 to 270 |
| a small script in JavaScript | 70 to 90 ms | 23 to 28 ms | 33 to 41 | 100 |
| an event with its 3 tests | 0.3 to 0.4 s | 140 to 220 ms | 5 to 6 | 14 to 17 |
| a loop until 20 million steps are over | 0.5 to 0.9 s | 0.5 to 0.8 s | 1 | 4 to 5 |

- **From the start of the process until the first script can run:** 4 to 6 seconds, and 2 with [the code made ahead](#a-faster-start).
- **Memory:** 110 to 165 MB of heap with one engine and 52 MB for each more, which a hungry script can make 100. With `load(2)` there are two. What an engine once took it keeps.
- A server in .NET and [the Worker](../worker/README.md#how-fast) need 2 to 20 ms for the same. Java is some 4 to 10 times slower, and quick enough to check what a player did. For thousands of checks an hour look at [the other engines](../../../docs/research/2027-01-01-pocketwasm-in-java.md#which-engine-for-webassembly-in-java).

**Java starts slowly and gets quick with what it does often.** So run your own rules some hundred times before the first request, as the example does.

## A faster start

`load()` makes JVM code of the engine at each start. Maven can do it once:

```sh
mvn -Pahead package
```

The jar then has the code in it, 1.9 MB more, and the server needs neither `compiler` nor ASM. In your own build take the profile `ahead` of [pom.xml](pom.xml), and the file `.mvn/jvm.config`: without that line the heart of the engine becomes a method that the JVM never compiles, and all is ten times slower.

**The sums of all packages** that Maven takes here are in `.mvn/checksums`, and it stops at another one. After a new version: `mvn -Pahead package -Daether.artifactResolver.postProcessor.trustedChecksums.record=true`.

## Test it

```sh
node tools/server/test/java.mjs out/server out/java
```

[What it plays](../../../tools/server/README.md#test-it): the 110 cases that .NET, the Worker and the page play, and hostile scripts.
