// The pieces of C# that the pages show, with the least around them. A line "//@ PAGE: beginning" becomes the piece itself: pages.py. What is played says "ok"; Compiled has those that need more than this program.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using PocketWasm;
using PocketWasm.Components;
using PocketWasm.Extism;
using PocketWasm.Languages;
using PocketWasm.Scripts;
using UnityEngine;
using UnityEngine.Networking;
using Task = System.Threading.Tasks.Task;

namespace EventSample
{
    // Stands for the one of samples/scripts/host, which test/AttackWay plays with this script. The rest of that folder is the real one.
    public class DemoGame : MonoBehaviour
    {
        public static readonly List<string> Begun = new List<string>();

        public void Begin(Module wasm, About about)
        {
            Begun.Add(wasm.ExportNames.Length + " " + about.name);
        }

        public static string Ends;

        public void EndsAt(About about)
        {
            Ends = about.ends;
        }

        public Coroutine Download(string address, int most, Action<byte[]> answer)
        {
            UnityWebRequest.Asked++;
            answer(UnityWebRequest.Server.TryGetValue(address, out byte[] file) && file.Length <= most ? file : null);
            return null;
        }

        public About Follow(string name, byte[] json)
        {
            var about = JsonUtility.FromJson<About>(Encoding.UTF8.GetString(json));
            return about.name == name ? about : null;
        }
    }
}

[Serializable]
public class Offer
{
    public string id = "";
    public int price;
}

namespace ManyFrames
{
    //@ docs/script-host.md: [Guest("stage")]
}

namespace Happens
{
    //@ docs/script-host.md: [Guest("buttons")]
}

namespace Online
{
    // Two of them in place of a network.
    public sealed class Connection
    {
        public int Me;
        public Connection Other;
        public string Sent = "";
        public event Action<int, string> Received;

        public void SendToOthers(string text)
        {
            Sent += text;
            Other.Received?.Invoke(Me, text);
        }
    }

    //@ docs/several-players.md: [Guest("players")]
    //@ docs/several-players.md: public class BoardScripts
}

namespace Connected
{
    //@ docs/sockets.md: public class Scores
}

namespace Aged
{
    [Guest("aged")]
    public sealed partial class Aged
    {
        public int Gold { get; private set; }

        //@ docs/new-version.md: [Since("1.3")]
    }
}

namespace OneClass
{
    using EventSample;

    //@ docs/guests.md: [Guest("game")] // what guests begin with
    //@ docs/guests.md: [Guest("events")]
    //@ plugins/files/README.md: [Guest("saves")]
    //@ docs/compiled-plugins.md: [GuestExports("market")]
    static class Offered
    {
        public static string Play(Instance plugin)
        {
            //@ docs/compiled-plugins.md: var market = new Market(plugin);
            return offers.Length + thanks;
        }
    }

    class Screens : IEventScreens
    {
        public bool OpenScreen(string name, string data)
        {
            return name == "shop";
        }
    }
}

// A component that was published as a module, with the C# of the converter: its names are those of the loader.
namespace Published
{
    using PocketWasm.Converted;

    static class Shop
    {
        public static int Downloads;

        public static string Offer(byte[] publicKey, byte[] published)
        {
            byte[] Download(string name)
            {
                Downloads++;
                return published;
            }
            var game = new ComponentImports()
                .Add("game:shop/host@1.0.0", "log", c => null)
                .Add("game:shop/host@1.0.0", "price", c => 23u);
            //@ docs/publish-component.md: var loader = new Loader(Application.persistentDataPath, Signature.Of(publicKey));
            return ((Case)plugin.Call("game:shop/shop@1.0.0#buy", "sword", 30u)).Value + " " + Downloads;
        }
    }
}

class Library
{
    public string Done = "";

    public void Start(Instance instance)
    {
        Done = "first";
    }

    public void Run(string text)
    {
        Done += " " + text;
    }

    public void StartRestored(Instance instance)
    {
        Done += " again";
    }
}

class Shown
{
    public string Last = "";
    public Action<object> Answer;

    public void Show(Offer offer)
    {
        Last = offer.id;
    }

    public void Show(string text, Action<object> answer)
    {
        Last = text;
        Answer = answer;
    }
}

static class PlayerPrefs
{
    public static string GetString(string name, string other)
    {
        return other;
    }

    public static void SetString(string name, string value) { }
}

static class Pages
{
    static string cases,
        walk;
    static int bad;

    static byte[] Bytes(string name)
    {
        return File.ReadAllBytes(Path.Combine(cases, name));
    }

    static void Is(string what, object got, object want)
    {
        if (Equals(got, want))
            Console.WriteLine("ok " + what);
        else
        {
            bad++;
            Console.WriteLine("WRONG " + what + ": got " + got + ", want " + want);
        }
    }

    static int Main(string[] a)
    {
        cases = a[0];
        walk = a[1];
        Directory.CreateDirectory("persistent");
        Both();
        Words();
        Runs(Slices());
        Runs(Turns());
        Runs(Later());
        Loads().GetAwaiter().GetResult();
        NextFile();
        Hashes().GetAwaiter().GetResult();
        Compiles();
        Files();
        Component();
        Unity();
        Scripts();
        Runs(OneClassForAll());
        return bad;
    }

    static void Runs(IEnumerator all)
    {
        for (int i = 0; i < 10000 && all.MoveNext(); i++) { }
    }

    static Instance Plugin(Imports imports = null, string name = "plugin.wasm")
    {
        imports = imports ?? new Imports();
        return new Instance(new Module(Bytes(name)), imports.Add("game", "say", "ii:", c => 0));
    }

    static void Both()
    {
        string shown = "";
        void Show(string text)
        {
            shown += text;
        }
        var module = new Module(Bytes("plugin.wasm"));
        //@ docs/use.md: var imports = new Imports().Add("game", "say"
        Is("use.md, both ways", shown + sum, "adding5");
    }

    static void Words()
    {
        byte[] file = Bytes("plugin.wasm");
        var imports = new Imports().Add("game", "say", "ii:", c => 0);
        //@ docs/module-store-instance.md: var module = new Module(file);
        Is("one file, two instances", first + " " + second, "3 1");
    }

    static IEnumerator Slices()
    {
        Instance instance = Plugin();
        long script = 1000000,
            result = 0;
        void Show(long value)
        {
            result = value;
        }
        //@ docs/use.md: Execution call = instance.Begin("eval", script);
        for (; call != null; Update())
            yield return null;
        Is("README, slices", result, script);
    }

    static IEnumerator Turns()
    {
        string said = "";
        var imports = new Imports().Add("game", "say", "i:", c =>
        {
            said += c.Int(0) + " ";
            return 0;
        });
        byte[] file = Bytes("stacks.wasm");
        //@ docs/stacks.md: var store = new Store();
        Is("stacks.md, two tasks", said + run.Result, "10 20 11 21 12 22 4");
    }

    static IEnumerator Later()
    {
        var imports = new Imports();
        var started = new List<Action<long>>();
        string asked = "";
        void StartDownload(string name, Action<long> then)
        {
            asked = name;
            started.Add(then);
        }
        //@ docs/use.md: imports.Add("game", "load"
        Instance instance = Plugin(imports, "later.wasm");
        Execution call = instance.Begin("page");
        while (!call.RunFor(2))
        {
            if (started.Count > 0)
                started[0](4711);
            yield return null;
        }
        Is("README, a result that comes later", asked + " " + call.Result, "a page 4711");
    }

    static async Task Loads()
    {
        byte[] hashFromMyConfiguration = SHA256.HashData(Bytes("plugin.wasm"));
        var hashes = new[] { Convert.ToHexString(hashFromMyConfiguration) };
        int downloads = 0;
        for (int i = 0; i < 2; i++)
            Is("README, the loader " + i, (await One(hashes[0], () => downloads++)).ExportNames.Length > 3, true);
        Is("README, one download", downloads, 1);
    }

    static async System.Threading.Tasks.Task<Module> One(string hashFromMyConfiguration, Action count)
    {
        string Hash(byte[] file)
        {
            return Convert.ToHexString(SHA256.HashData(file));
        }
        System.Threading.Tasks.Task<byte[]> Download(string name)
        {
            count();
            return Task.FromResult(Bytes("plugin.wasm"));
        }
        var imports = new Imports().Add("game", "say", "ii:", c => 0);
        var store = new Store();
        //@ docs/use.md: var loader = new Loader(
        return quickjs;
    }

    // The client that the page calls http.
    sealed class Client
    {
        public System.Threading.Tasks.Task<byte[]> GetByteArrayAsync(string address)
        {
            return System.Threading.Tasks.Task.FromResult(Bytes(address));
        }
    }

    static void NextFile()
    {
        Directory.CreateDirectory("next");
        var loader = new Loader("next", null);
        byte[] Download(string name) => Bytes("plugin.wasm");
        Instance Begin(Module module) => new Instance(module, new Imports().Add("game", "say", "ii:", c => 0));
        //@ docs/new-version.md: byte[] file = null;
        Is("new-version.md, the file", (loader.Find("event", 2) != null) + " " + (plugin != null), "True True");
    }

    static async Task Hashes()
    {
        var http = new Client();
        string address = "plugin.wasm";
        var hashes = new Dictionary<string, string>
        {
            ["shout"] = Convert.ToHexString(SHA256.HashData(Bytes(address))),
        };
        async System.Threading.Tasks.Task<string> Get()
        {
            //@ docs/net.md: Directory.CreateDirectory("plugins");
            return plugin.ExportNames.Contains("add") + "";
        }
        Is("net, by its hash", await Get(), "True");
        address = "nothing";
        Is("net, from the folder", await Get(), "True");
        address = "later.wasm";
        hashes["shout"] = "another";
        string got = "";
        try
        {
            await Get();
        }
        catch (WasmTrap)
        {
            got = "refused";
        }
        Is("net, another file", got, "refused");
    }

    static void Compiles()
    {
        byte[] bytes = Bytes("plugin.wasm");
        var imports = new Imports().Add("game", "say", "ii:", c => 0);
        //@ tools/to-csharp/README.md: bool fast = Quick.Attach(module);
        Is("a module as C#", fast + " " + instance.Call("solve", 4), "True 8");
    }

    static IEnumerator OneClassForAll()
    {
        var game = new OneClass.Game();
        var hero = game.Find("Ada");
        File.WriteAllText("shop.lua", "function onHit(hero, points) return hero:heal(points) + #game:offers() end");
        {
            var module = new Module(Bytes("guest.wasm"));
            //@ docs/compiled-plugins.md: var host = new GuestHost();
            Is("a plugin with the class", game.Gold, 70);
            game.Window.SetResult(0);
            //@ docs/compiled-plugins.md: Execution call = plugin.Begin("shop");
            for (; call != null; Frame())
                yield return null;
            Is("a plugin that waits", game.Gold, 40);
            Is("what a plugin offers", OneClass.Offered.Play(plugin), "1you have a sword");
            //@ docs/stores.md: Instance Add(Module module, int megabytes)
            int gold = game.Gold;
            Instance one = Add(module, 4),
                two = Add(module, 4);
            one.Call("sword");
            Is("a store for each partner", (one.Store != two.Store) + " " + (gold - game.Gold), "True 30");
        }
        {
            var module = new Module(Bytes("lua.wasm"));
            //@ docs/script-host.md: var scripts = new ScriptHost()
            Is("a script with the class", answer, 46L);
            string starts = "",
                path = Path.GetFullPath("scripts.state"),
                library = "function twice(x) return 2 * x end";
            for (int i = 0; i < 2; i++)
            {
                starts += SavedScripts(game, module, path, library) + " ";
                starts += File.Exists(path + ".0") || File.Exists(path + ".1");
            }
            Is("scripts from a saved start", starts, "42 True42 True");
            starts = "";
            for (int i = 0; i < 2; i++)
                starts += KeptScripts(game, module, Path.GetFullPath("scripts.kept"), library).Result + " ";
            Is("a saved start over many frames", starts, "42 first 42 kept ");
            Is("a script that waits for the next frame", Waits(module), "10 10000");
            Is("a press reaches a function in JavaScript", Presses("quickjs.wasm", "fire.js"), "buy was pressed");
            Is("a press reaches a function in Lua", Presses("lua.wasm", "fire.lua"), "buy was pressed");
            Messages();
            var events = new OneClass.Events(new OneClass.Screens());
            string code =
                "return tostring(events:has('openScreen')) .. tostring(events:has('language')) .. tostring(events:openScreen('shop', '')) .. tostring(pcall(events.language, events))";
            scripts = new ScriptHost().Add(events);
            engine = new Instance(module, new Wasi().AddTo(scripts.AddTo(new Imports()), module));
            engine.Call("_initialize");
            scripts.Start(engine);
            Is("blocks for events as one class", scripts.Run(code) + "", "truefalsetruefalse");
        }
    }

    static string Smooth(WasmFile asset, string name, string walk)
    {
        Scene.Clear();
        Debug.Lines.Clear();
        WasmBehaviour made = WasmBehaviour.Create(new GameObject(), asset),
            engine = made;
        made.StartMillisecondsPerFrame = 0.1f;
        var Script = new TextAsset
        {
            name = name,
            text = File.ReadAllText(Path.Combine(walk, "Assets", name + ".txt")),
        };
        ScriptHost scripts = new ScriptHost().Add(new ShopGame());
        scripts.AddTo(made.Imports);
        //@ unity/first-script.md: engine.StartStep =
        //@ unity/first-script.md: void Begin(WasmBehaviour engine)    // all is there
        made.Started += Begin;
        int frames = 0;
        for (; made.Instance == null && made.Error == null && frames < 100000; frames++)
            Scene.Frame();
        string said = string.Join("|", Debug.Lines);
        return said == "the shop is open, you have 100 gold|one sword, 70 gold left|no castle: not enough gold"
            ? (frames > 3) + ""
            : said + made.Error;
    }

    static string Presses(string file, string script)
    {
        var scripts = new ScriptHost();
        var buttons = new Happens.Buttons(scripts);
        string said = "";
        scripts.Printed += line => said += line;
        var engine = new Instance(new Module(Bytes(file)), scripts.Add(buttons).AddTo(new Imports()));
        engine.Call("_initialize");
        scripts.Start(engine);
        scripts.Run(File.ReadAllText(script), script);
        buttons.Pressed("sell");
        buttons.Pressed("buy");
        return said;
    }

    // What a bad script, and a bad player, can do with the class of docs/several-players.md.
    static void Messages()
    {
        var scripts = new ScriptHost();
        var sent = new List<string>();
        var players = new Online.Players(scripts, 0, sent.Add);
        var store = new Store(new Limits { Fuel = 50000000 });
        var engine = new Instance(new Module(Bytes("quickjs.wasm")), scripts.Add(players).AddTo(new Imports()), store);
        engine.Call("_initialize");
        scripts.Start(engine);
        scripts.Run("var heard = []; function received(from, text) { heard.push(from + text) }");
        scripts.Checkpoint();
        string flood = "var sent = 0; for (let i = 0; i < 10000; i++) if (players.send('m' + i)) sent++; sent",
            heard = "heard.join()";
        players.Frame();
        Is(
            "a script sends five messages in a frame",
            scripts.Run(flood) + " " + string.Join(",", sent),
            "5 m0,m1,m2,m3,m4"
        );
        players.Frame();
        Is("and five in the next one", scripts.Run(flood) + " " + sent.Count, "5 10");
        players.Frame();
        string lengths = "[200, 201].map(n => players.send('x'.repeat(n))).join()";
        Is("a message has 200 letters", scripts.Run(lengths), "true,false");
        players.Came(1, new string('x', 201));
        for (int i = 0; i < 10000; i++)
            players.Came(1, ":" + i);
        Is("a message waits for the frame", scripts.Run(heard), "");
        players.Frame();
        Is("five messages in a frame reach the script, in order", scripts.Run(heard), "1:0,1:1,1:2,1:3,1:4");
        for (int i = 0; i < 1000; i++)
            players.Frame();
        Is("a hundred messages wait", scripts.Run("heard.length + ' ' + heard[99]"), "100 1:99");
        int before = sent.Count;
        string error = "";
        try
        {
            scripts.Run("for (;;) players.send('again')");
        }
        catch (ScriptError e)
        {
            error = e.InnerException?.GetType().Name;
        }
        Is("a script that sends for ever is stopped", error + " " + (sent.Count - before), "WasmTrap 5");
        players.Came(1, ":later");
        players.Frame();
        Is("the next message arrives behind that", scripts.Run(heard), "1:later");
    }

    static string Waits(Module module)
    {
        var stage = new ManyFrames.Stage();
        ScriptHost scripts = new ScriptHost().Add(stage);
        var engine = new Instance(module, scripts.AddTo(new Imports()));
        engine.Call("_initialize");
        string library =
            "looked = 0 function solve() for i = 0, 9999 do if i % 1000 == 0 then stage.nextFrame() end looked = looked + 1 end end";
        for (bool isDone = false; !isDone; )
        {
            //@ docs/script-host.md: bool isReady = scripts.StartFor(
            isDone = isReady;
        }
        scripts.Call("solve");
        int frames = 0;
        for (; scripts.IsWaiting && frames < 1000; frames++)
        {
            stage.Frame();
            scripts.Update();
        }
        return frames + " " + scripts.Run("return looked");
    }

    static async Task<string> KeptScripts(OneClass.Game game, Module module, string path, string library)
    {
        ScriptHost scripts = new ScriptHost().Add(game);
        Imports imports = scripts.AddTo(new Imports());
        Task NextFrame() => Task.CompletedTask;
        //@ docs/script-host.md: var saved = new SavedStart(path, 1);
        return scripts.Call("twice", 21) + (saved.WasRestored ? " kept" : " first");
    }

    static object SavedScripts(OneClass.Game game, Module module, string path, string library)
    {
        ScriptHost scripts = new ScriptHost().Add(game);
        Imports imports = new Wasi().AddTo(scripts.AddTo(new Imports()), module);
        //@ docs/script-host.md: Instance engine = new SavedStart(
        return scripts.Call("twice", 21);
    }

    static void Files()
    {
        string folder = Path.GetFullPath("scores"),
            said = "";
        Directory.CreateDirectory(folder);
        byte[] scoresFile = Bytes("scores.wasm"),
            wasiFile = Bytes("wasi.wasm"),
            filesFile = Bytes("files.wasm");
        void Show(byte[] text)
        {
            said += Encoding.UTF8.GetString(text);
        }
        //@ plugins/wasi/README.md: var services = new Services
        Is("a program with files", code + " " + said.Contains("Ada"), "0 True");
        Levels(folder, filesFile);
        Own(Path.GetFullPath("own"), new Module(scoresFile), new Module(wasiFile));
    }

    static void Own(string path, Module program, Module wasi)
    {
        Directory.CreateDirectory(path);
        //@ plugins/files/README.md: var folder = new RealFolder(path)
        Is("a program with a real folder", code + " " + Directory.GetFiles(path).Length, "0 1");
        var saves = new OneClass.Saves();
        Directory.CreateDirectory(Application.persistentDataPath);
        saves.Save(7, "{}");
        Is("saves of a guest", saves.Load(7) + saves.Load(8), "{}");
    }

    static void Levels(string folder, byte[] filesFile)
    {
        byte[] bytes = { 1, 2, 3 };
        //@ plugins/files/README.md: services.WriteFile("levels/1.txt", bytes);
        //@ plugins/files/README.md: void OnApplicationPause(bool pauses)
        OnApplicationPause(true);
        Is("a level", string.Join(" ", services.FileNames()).Contains("levels/1.txt"), true);
        services.Close();
    }

    static void Component()
    {
        byte[] file = Bytes("shop.wasm");
        var prices = new Dictionary<string, uint> { ["sword"] = 25 };
        var shown = new List<string>();
        uint gold = 30;
        void Show(string name, uint price)
        {
            shown.Add(name + " " + price);
        }
        //@ docs/components.md: c => { Debug.Log((string)c[0]); return null; }
        Is(
            "a component",
            gold + " " + shown.Count,
            "5 " + ((object[])plugin.Call("game:shop/shop@1.0.0#offers", 3u)).Length
        );
        Is("a wrong type", Throws(() => plugin.Call("game:shop/shop@1.0.0#offers", "three")), "WasmTrap");
        Is("and it is over", Throws(() => plugin.Call("game:shop/shop@1.0.0#offers", 3u)), "WasmTrap");

        byte[] key = Convert.FromBase64String(File.ReadAllText(Path.Combine(cases, "public.txt"))),
            published = Bytes("published.wasm");
        Is("a published component", Published.Shop.Offer(key, published), "7 1");
        Is("and at the next start from the phone", Published.Shop.Offer(key, null), "7 1");
        // Somebody changes the file on the phone.
        foreach (string kept in Directory.GetFiles(Application.persistentDataPath, "shop*"))
        {
            byte[] all = File.ReadAllBytes(kept);
            all[all.Length / 2] ^= 1;
            File.WriteAllBytes(kept, all);
        }
        Is("a changed one is downloaded again", Published.Shop.Offer(key, published), "7 2");
    }

    static string Throws(Action act)
    {
        try
        {
            act();
            return "nothing";
        }
        catch (Exception e)
        {
            return e.GetType().Name;
        }
    }

    static WasmFile Asset(string path)
    {
        var file = ScriptableObject.CreateInstance<WasmFile>();
        file.bytes = File.ReadAllBytes(path);
        file.name = Path.GetFileNameWithoutExtension(path);
        return file;
    }

    // The Inspector fills in the key before Awake, which this stand-in cannot.
    static void Unity(GameObject made)
    {
        var one = made.AddComponent<Download>();
        one.GetComponent<WasmBehaviour>().PublicKey = File.ReadAllText(Path.Combine(walk, "key.txt"));
    }

    static void Unity()
    {
        // The same with the module in C and the one in Rust.
        foreach (string name in new[] { "coins", "coins-rust" })
        {
            Scene.Clear();
            var thing = new GameObject();
            var plugin = thing.AddComponent<WasmBehaviour>();
            plugin.Asset = Asset(Path.Combine(walk, "Assets", name + ".wasm"));
            thing.AddComponent<Game>();
            for (int i = 0; i < 9; i++)
                Scene.Frame();
            Is(
                "the first plugin, " + name,
                string.Join("|", Debug.Lines),
                "ouch: 3|coins left: -2|a coin came: -1|a coin came: 0"
            );
            Texts(plugin);
            Is("a text for it, " + name, Debug.Lines.Count + Debug.Lines.Last(), "5Ayşe: 0");
        }
        void Texts(WasmBehaviour one)
        {
            //@ unity/first-plugin.md: void Greet(WasmBehaviour plugin, string name)
            Greet(one, "Ayşe");
            Greet(one, new string('x', 300));
        }
        foreach (
            string file in new[] { Path.Combine(walk, "../server/coins.wasm"), Path.Combine(walk, "Assets/coins.wasm") }
        )
        {
            Scene.Clear();
            UnityWebRequest.Server["https://example.com/coins.wasm"] = File.ReadAllBytes(file);
            var made = new GameObject();
            Unity(made);
            for (int i = 0; i < 9; i++)
                Scene.Frame();
            bool isSigned = !file.Contains("Assets");
            Is(
                "from a server, signed: " + isSigned,
                Debug.Lines.Count > 0
                    && Debug
                        .Lines[0]
                        .StartsWith(isSigned ? "a coin came: 1" : "Error: WebAssembly: coins.wasm: could not load it"),
                true
            );
            Directory.Delete("persistent", true);
            Directory.CreateDirectory("persistent");
        }
        // The first script, with the engines of the package.
        foreach (string language in new[] { "js", "lua" })
        {
            Scene.Clear();
            var made = new GameObject();
            var engine = made.AddComponent<WasmBehaviour>();
            engine.Asset = Asset(
                Path.Combine(
                    walk,
                    "Packages/com.emindeniz99.pocketwasm/Engines",
                    language == "js" ? "quickjs.wasm" : "lua.wasm"
                )
            );
            string name = "shop." + language;
            made.AddComponent<ShopScripts>().Script = new TextAsset
            {
                name = name,
                text = File.ReadAllText(Path.Combine(walk, "Assets", name + ".txt")),
            };
            for (int i = 0; i < 3; i++)
                Scene.Frame();
            Is(
                "the first script, " + language,
                string.Join("|", Debug.Lines),
                "the shop is open, you have 100 gold|one sword, 70 gold left|no castle: not enough gold"
            );
            Is("the same without a stutter, " + language, Smooth(engine.Asset, name, walk), "True");
        }
        // A game with several players: two objects with the class of the page, and the connection between them.
        {
            Scene.Clear();
            Debug.Lines.Clear();
            Online.Connection one = new Online.Connection { Me = 0 },
                two = new Online.Connection { Me = 1, Other = one };
            one.Other = two;
            var boards = new List<Online.BoardScripts>();
            foreach (Online.Connection connection in new[] { one, two })
            {
                var made = new GameObject();
                made.AddComponent<WasmBehaviour>().Asset = Asset(Path.Combine(cases, "quickjs.wasm"));
                boards.Add(
                    made.AddComponent<Online.BoardScripts>(board =>
                    {
                        board.Connection = connection;
                        board.Script = new TextAsset
                        {
                            name = "board.js",
                            text = File.ReadAllText(Path.Combine(cases, "board.js")),
                        };
                    })
                );
            }
            Scene.Frame();
            boards[0].Press(4);
            Scene.Frame();
            boards[1].Press(0);
            Scene.Frame();
            boards[1].Press(8);
            boards[0].Press(8);
            // Each of the three needs the one before it: else it is not their turn.
            Is("a game with several players", one.Sent + " " + two.Sent, "48 0");
        }
        // The program with files of the page of settings, twice: the second player finds what the first one left.
        for (int i = 0; i < 2; i++)
        {
            Scene.Clear();
            Debug.Lines.Clear();
            var scores = new GameObject().AddComponent<Scores>();
            scores.Program = Asset(Path.Combine(cases, "scores.wasm"));
            scores.Wasi = Asset(
                Path.Combine(walk, "Packages/com.emindeniz99.pocketwasm/Samples~/Wasi/Resources/wasi.wasm")
            );
            scores.Files = Asset(Path.Combine(walk, "Packages/com.emindeniz99.pocketwasm/Files/files.wasm"));
            Scene.Frame();
            string all = string.Join("|", Debug.Lines);
            Is(
                "a program with files in Unity",
                all.Contains("120 Ada") && all.EndsWith("it ended with 0 and has scores.txt"),
                true
            );
            Is("what it kept", all.Split(new[] { "120 Ada" }, StringSplitOptions.None).Length - 1, i + 1);
            Scene.Return(true);
            Scene.Send(scores, "OnDestroy");
        }
        // What a game has before anybody knows what comes: a program of a server that sleeps and keeps a file.
        for (int i = 0; i < 2; i++)
        {
            Scene.Clear();
            Debug.Lines.Clear();
            var ready = new GameObject().AddComponent<Ready>(one =>
            {
                one.Plugin = WasmBehaviour.Create(new GameObject(), Asset(Path.Combine(cases, "program.wasm")));
                one.Plugin.Files = Asset(Path.Combine(walk, "Packages/com.emindeniz99.pocketwasm/Files/files.wasm"));
            });
            Scene.Frame();
            Is("a program that sleeps", Debug.Lines.Count, 0);
            for (int k = 0; k < 1000 && Debug.Lines.Count == 0; k++)
            {
                System.Threading.Thread.Sleep(1);
                Scene.Frame();
            }
            Is("a program that came later", string.Join("|", Debug.Lines).Trim(), "program: start " + (i + 1));
            Scene.Send(ready.Plugin, "OnDestroy");
        }
        // A saved state, and a call over frames.
        Scene.Clear();
        byte[] state;
        {
            Instance one = Plugin();
            one.Call("first");
            state = one.Save();
        }
        WasmBehaviour b = WasmBehaviour.Create(new GameObject(), Asset(Path.Combine(cases, "plugin.wasm")));
        b.Imports.Add("game", "say", "ii:", c => 0);
        //@ unity/README.md: b.Make = (module, imports, store)
        Scene.Frame();
        Is("goes on from a state", b.Call("count"), 8L);
        //@ unity/README.md: b.Begin("solve", (call, error)
        for (int i = 0; i < 1000 && Debug.Lines.Count == 0; i++)
            Scene.Frame();
        Is("a call over frames", Debug.Lines.Last(), "84");
        {
            WasmBehaviour plugin = WasmBehaviour.Create(new GameObject(), Asset(Path.Combine(cases, "plugin.wasm")));
            //@ unity/first-plugin.md: new Wallet().AddTo(plugin.Imports);
        }
        // A saved start.
        Scene.Clear();
        var fast = new Library();
        GameObject gameObject = new GameObject();
        WasmBehaviour
            .Create(gameObject, Asset(Path.Combine(cases, "plugin.wasm")))
            .Imports.Add("game", "say", "ii:", c => 0);
        {
            Library scripts = fast;
            string library = "a library";
            //@ unity/README.md: var saved = gameObject.AddComponent<WasmSavedStart>();
        }
        Scene.Frame();
        Is("the first start of a saved one", fast.Done, "first a library");
        // An event from a server, twice, and one that somebody changed.
        byte[] wasm = Bytes("offer.wasm");
        string hash = Convert.ToHexString(SHA256.HashData(wasm)).ToLowerInvariant();
        for (int round = 0; round < 3; round++)
        {
            Scene.Clear();
            UnityWebRequest.Asked = 0;
            UnityWebRequest.Server["https://example.com/events/weekend.json"] = Encoding.UTF8.GetBytes(
                "{\"name\":\"weekend\",\"version\":"
                    + (round == 2 ? 3 : 2)
                    + ",\"module\":{\"file\":\"weekend.wasm\",\"sha256\":\""
                    + (round == 2 ? "00" : hash)
                    + "\"}}"
            );
            UnityWebRequest.Server["https://example.com/events/weekend.wasm"] = wasm;
            var game = new GameObject();
            game.AddComponent<EventSample.DemoGame>();
            game.AddComponent<LiveEvent>();
            string wrong = Throws(() =>
            {
                for (int i = 0; i < 6; i++)
                    Scene.Frame();
            });
            Is(
                "an event of a server " + round,
                wrong + " " + EventSample.DemoGame.Begun.Count + " " + UnityWebRequest.Asked,
                new[] { "nothing 1 2", "nothing 2 1", "nothing 2 2" }[round]
            );
            // The team takes the event back, and an open game hears of it when it looks again.
            if (round != 1)
                continue;
            UnityWebRequest.Server["https://example.com/events/weekend.json"] = Encoding.UTF8.GetBytes(
                "{\"name\":\"weekend\",\"version\":2,\"ends\":\"2026-12-26T00:00:00Z\"}"
            );
            for (int i = 0; i < 1190; i++)
                Scene.Frame();
            string before = UnityWebRequest.Asked + " " + EventSample.DemoGame.Ends;
            for (int i = 0; i < 20; i++)
                Scene.Frame();
            Is(
                "an event that is taken back",
                before + ", " + UnityWebRequest.Asked + " " + EventSample.DemoGame.Ends,
                "1 , 2 2026-12-26T00:00:00Z"
            );
        }
    }

    static void Scripts()
    {
        byte[] file = Bytes("offer.wasm");
        int coins = 100;
        Shown shop = new Shown(),
            dialog = new Shown();
        if (coins == 0)
            Compiled(file, shop, dialog, coins);
        Is("the pieces that only compile", true, true);
    }

    static void Compiled(byte[] file, Shown shop, Shown dialog, int coins)
    {
        {
            //@ tools/scripts/README.md: JzScript script = null;
        }
        {
            byte[] kernelFile = file,
                pluginFile = file;
            string PlayerName(string id)
            {
                return id;
            }
            //@ plugins/extism/README.md: var plugin = new ExtismPlugin(
        }
        {
            //@ plugins/languages/README.md: var dart = new Dart(
        }
        {
            string folder = "a";
            byte[] publicKey = file;
            //@ plugins/signatures/README.md: StandardSignature.Of(publicKey)
        }
        Runs(More(file));
    }

    static IEnumerator More(byte[] file)
    {
        ComponentInstance plugin = null;
        void Show(object any) { }
        {
            var imports = new ComponentImports();
            void StartDownload(string name, Action<object> then) { }
            //@ docs/components.md: imports.Add("game:shop/downloads@1.0.0", "load"
        }
        {
            object[] addresses = null;
            //@ docs/components.md: ComponentCall call = plugin.Begin(
            for (; plugin != null; Update())
                yield return null;
        }
        string folder = "";
        byte[] wasi2 = file,
            filesFile = Bytes("files.wasm");
        void After(long nanoseconds, Action then) { }
        {
            //@ docs/components.md: Arguments = new[] { "report", "2026" }
            //@ docs/components.md: services.Sleep = (call, nanoseconds)
        }
        {
            Services services = null;
            ComponentFile[] plugins = null;
            var settings = new Dictionary<string, string>();
            Values(services, null, plugins, settings);
        }
    }

    static void Values(
        Services services,
        ComponentFile file,
        ComponentFile[] plugins,
        Dictionary<string, string> settings
    )
    {
        //@ docs/components.md: var values = new WasiValues
    }
}
