// The game that tools/sizes.py builds with and without each part: a component of its own that asks a server for something, as most games do (not with NO_WEB), with ALONE the core and nothing around it, and with WASM a WebAssembly component and each class of the package, because the linker of Unity throws away what nobody uses.
using System;
using UnityEngine;
#if WASM
using PocketWasm;
#endif

public class Own : MonoBehaviour
{
    void Update()
    {
        transform.position += new Vector3(Time.deltaTime, 0, 0);
    }
}

#if WASM_GUESTS
[Guest]
public partial struct Offer
{
    public string Name;
    public int Price;
}

[Guest]
public sealed partial class Hero
{
    public string Name { get; set; }

    public int Heal(int points)
    {
        return points;
    }
}

[Guest("game")]
public sealed partial class Game
{
    public readonly Hero Ada = new Hero();

    [GuestCanFail]
    public void Pay(int price)
    {
        Debug.Log(price);
    }

    public Offer[] Offers()
    {
        return new Offer[3];
    }

    public System.Threading.Tasks.Task<int?> Ask(string text, string[] buttons)
    {
        return System.Threading.Tasks.Task.FromResult((int?)(text.Length + buttons.Length));
    }
}
#endif

static class Program
{
    static void Main()
    {
        try
        {
            new GameObject().AddComponent<Own>();
#if !NO_WEB
            var request = UnityEngine.Networking.UnityWebRequest.Get("https://example.com/scores");
            request.SendWebRequest().completed += x =>
                Debug.Log(request.result + " " + request.error + request.downloadHandler.data.Length);
#endif
#if ALONE
            // The core without the package around it.
            var limits = new Store(new Limits { Fuel = 1000000 });
            Imports given = new Imports().Add("game", "say", "ii:", c =>
            {
                Debug.Log(c.Text(0));
                return 0;
            });
            Debug.Log(new Instance(new Module(new byte[8]), given, limits).Call("add", 2, 3));
#elif WASM
#if WASM_NO_BEHAVIOUR
            Imports given = new Imports().Add("game", "say", "ii:", c =>
            {
                Debug.Log(c.Text(0));
                return 0;
            });
            Debug.Log(new Instance(new Module(new byte[8]), given).Call("add", 2, 3));
#else
            WasmBehaviour b = WasmBehaviour.Create(new GameObject(), Resources.Load<WasmFile>("a"));
            b.FrameFunction = "update";
            b.Imports.Add("game", "say", "ii:", c =>
            {
                Debug.Log(c.Text(0));
                return 0;
            });
#if WASM_BROWSER
            var file = new Module(new byte[8]);
            if (!Browser.TryUse(file, out string why))
                Debug.Log(why);
#endif
            b.Started += x => Debug.Log(x.Call("add", 2, 3));
#if !WASM_NO_SNAPSHOTS
            b.Make = (module, imports, store) =>
                Instance.FromState(new Instance(module, imports).Save(), module, imports, store);
#endif
#endif
            Use(new Module(new byte[8]), new Imports());
#endif
        }
        catch (Exception e)
        {
            Console.WriteLine(e.GetType().Name);
        }
    }

#if WASM && !ALONE
    static void Use(Module module, Imports imports)
    {
#if !WASM_NO_LOWERED && !WASM_NO_PIECES
        Lowered.AddTo(imports);
#endif
#if !WASM_NO_WASI
        new Wasi { Write = (stream, bytes) => Debug.Log(bytes.Length) }.AddTo(imports, module);
#endif
#if !WASM_NO_JOIN
        new Joiner().AddTo(imports);
#endif
#if !WASM_NO_SERVICES
        var services = new Services
        {
#if !WASM_NO_FILES
            Files = module,
            Folder = Application.persistentDataPath,
#endif
            Write = (stream, bytes) => Debug.Log(bytes.Length),
        };
        services.AddTo(imports);
#if !WASM_NO_FILES
        services.WriteFile("a", services.ReadFile("b"));
#endif
#endif
#if !WASM_NO_SNAPSHOTS && !WASM_NO_SAVED_START
        new SavedStart("a", 3).Start(module, imports, () => new Store(), x => x.Call("start"));
#endif
#if !WASM_NO_STACKS
        var store = new Store();
        var stacks = new Stacks(store);
        new Instance(module, stacks.AddTo(imports), store).Call("run");
        stacks.Stop();
#endif
#if WASM_SIGNATURES
        new Loader("a", Signature.Of(new byte[32])).Keep("a", 1, new byte[8]);
#elif !WASM_NO_LOADER
        new Loader("a", (name, version, file) => version > 1).Keep("a", 1, new byte[8]);
#endif
#if WASM_GUESTS
        var game = new Game();
#if !WASM_NO_GUEST_PLUGINS
        var host = new GuestHost();
        new Instance(module, game.AddTo(imports, host)).Call("shop");
        host.Update();
#endif
#if !WASM_NO_GUEST_SCRIPTS
        ScriptHost scripts = new ScriptHost().Add(game);
        scripts.Start(new Instance(module, scripts.AddTo(imports)));
        scripts.Run("a");
        scripts.Call("b", game.Ada, 5);
        scripts.Update();
#endif
#endif
#if WASM_COMPONENTS
        ComponentImports functions = new ComponentImports().Add("game:host/log", "say", c =>
        {
            Debug.Log((string)c[0]);
            return null;
        });
        var component = new ComponentInstance(new ComponentFile(new byte[8]), functions);
#if !WASM_NO_SERVICES
        component = ComponentInstance.Start(services, new ComponentFile(new byte[8]), null, functions);
#endif
        ComponentCall later = component.Begin("run", 41u, "text");
        while (!later.RunFor(2))
            Debug.Log(later.IsWaiting);
#endif
    }
#endif
}
