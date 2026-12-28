// Repairs a method of a game that is in the store, by a script or a plugin from your server. The game marks the methods that may need it. Copy this file into the game; a game without it has nothing of all this. docs/repairs.md
#nullable disable
using System;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;
using WasmCore;
using WasmCore.Generated;

#if UNITY_5_3_OR_NEWER
// Without these lines a WebGL build does not check arrays. The attribute is in Runtime/Checks.cs of the package, src/WasmCore/Checks.cs here: copy that file too, once.
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, true)]
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, true)]
#endif

namespace LiveGame
{
    /// <summary>
    /// A method that a script or a plugin from your server may answer in place of the code in the app.
    /// <para>Write its head alone, <c>[CanRepair] public partial int Price(Item item);</c>, and its code under the name OldPrice. Its class is partial.</para>
    /// </summary>
    [AttributeUsage(AttributeTargets.Method)]
    public sealed class CanRepairAttribute : Attribute
    {
        /// <param name="name">For who repairs it. Without one: the class and the method, Shop.Price.</param>
        public CanRepairAttribute(string name = null) { }
    }

    /// <summary>All methods that are repaired now. Make one for the game, and use it on the main thread.</summary>
    public sealed class Repairs
    {
        readonly Marked[] marked;
        readonly List<Repair> all = new List<Repair>();
        readonly int thread = Environment.CurrentManagedThreadId;

        // The call that a repair answers now. One repair can call a method that another one answers.
        RepairedCall now;

        /// <summary>A repair failed and is out: whose it was, the method, and with what. The code of the app has run in its place. For your report, such as Report of LivePlugins.</summary>
        public event Action<string, string, Exception> Failed;

        /// <param name="marked"><c>new MarkedMethods()</c>, which the generator writes. A game with several assemblies gives one of each.</param>
        public Repairs(params Marked[] marked)
        {
            this.marked = marked;
        }

        /// <summary>Whose repair answers this method, or null.</summary>
        public string By(string method)
        {
            return Find(method, out Marked of, out int number) ? of.At(number)?.By : null;
        }

        bool Find(string name, out Marked of, out int number)
        {
            foreach (Marked one in marked)
                if ((number = Array.IndexOf(one.List, name)) >= 0)
                {
                    of = one;
                    return true;
                }
            of = null;
            number = 0;
            return false;
        }

        void Add(string method, string by, object plugin)
        {
            if (!Find(method, out Marked of, out int number))
                throw new ArgumentException("this app has no method " + method + " that can be repaired");
            ref Repair at = ref of.At(number);
            // The order in which they load would say who wins. So the first one stays, and the team reads about the second.
            if (at != null)
                throw new InvalidOperationException(method + " is repaired already, by " + at.By);
            all.Add(at = new Repair(this, method, by, plugin));
        }

        /// <summary>The code of the app counts again, for each method that this one repaired. A call that runs goes on to its end.</summary>
        public void TakeOut(string by)
        {
            for (int i = all.Count - 1; i >= 0; i--)
                if (all[i].By == by)
                    TakeOut(all[i]);
        }

        void TakeOut(Repair one)
        {
            if (!all.Remove(one))
                return;
            Find(one.Method, out Marked of, out int number);
            of.At(number) = null;
        }

        void Say(string by, string method, Exception e)
        {
            // The game is in the middle of its own work, and a fault in the report is none of that.
            try
            {
                Failed?.Invoke(by, method, e);
            }
            catch (Exception) { }
        }

        // Whether it has an answer. Else the code of the app runs.
        internal bool Run(Repair one, RepairedCall call, bool isVoid)
        {
            // A repair that calls the method it repairs gets the code of the app, and so does another thread.
            if (one.IsRunning || Environment.CurrentManagedThreadId != thread)
                return false;
            RepairedCall outer = now;
            now = call;
            one.IsRunning = true;
            try
            {
                one.Answer(call);
                if (!isVoid && !call.HasResult)
                    throw new ArgumentException("the repair of " + one.Method + " gave nothing");
                return true;
            }
            catch (Exception e)
            {
                call.HasResult = false;
                // An error of the old code is the game's own, as if nobody had repaired anything. It comes through a plugin as it is.
                Exception own = call.Threw ?? (call.IsInOld ? e : null);
                if (own != null)
                {
                    if (!Has(e, own))
                        Broke(one, e);
                    ExceptionDispatchInfo.Capture(own).Throw();
                }
                Broke(one, e);
                // It has run once already. A second time would pay twice.
                return call.HasRun;
            }
            finally
            {
                one.IsRunning = false;
                now = outer;
            }
        }

        static bool Has(Exception e, Exception cause)
        {
            for (; e != null; e = e.InnerException)
                if (e == cause)
                    return true;
            return false;
        }

        void Broke(Repair one, Exception e)
        {
            if (one.IsOutOfReach(e))
            {
                // The engine or the plugin does something else just now. Next time it may answer.
                if (!one.HasSaid)
                    Say(one.By, one.Method, e);
                one.HasSaid = true;
                return;
            }
            // A trap can leave a plugin in the middle of its work, and an engine that was stopped may not come back.
            if (one.IsBeyondRepair(e))
                foreach (Repair other in all.ToArray())
                    if (other.IsOf(one))
                        TakeOut(other);
            TakeOut(one);
            Say(one.By, one.Method, e);
        }

        /// <summary>For generated code: the call that a repair answers now.</summary>
        public RepairedCall Now()
        {
            if (now == null)
                throw new InvalidOperationException("the old code runs only while a repair answers a call");
            return now;
        }

#if !WASM_NO_GUEST_SCRIPTS
        // ---- scripts

        /// <summary>What a script engine needs before the first repair: Give(scripts), then the engine starts with First.</summary>
        public void Give(ScriptHost scripts)
        {
            scripts.Give(new ForScripts(this));
        }

        // The function of the scripts for a method. A point would mean a function in an object.
        internal static string NameFor(string method)
        {
            return "repair_" + method.Replace('.', '_');
        }

        string loading;
        ScriptHost engine;
        readonly List<ScriptHost> ready = new List<ScriptHost>();

        /// <summary>Runs a script that calls <c>repair("Shop.Price", (item) => ...)</c>. False: it failed, nothing of it stays, and <see cref="Failed"/> has heard of it.</summary>
        /// <param name="by">The name for reports, such as shop-7.</param>
        /// <param name="scripts">An engine for repairs alone. A script that runs for ever takes others with it.</param>
        /// <param name="language">js, lua or py.</param>
        public bool Run(string by, ScriptHost scripts, string code, string language)
        {
            TakeOut(by);
            loading = by;
            engine = scripts;
            try
            {
                if (!ready.Contains(scripts))
                {
                    scripts.Run(
                        language == "lua" ? Lua
                            : language == "py" ? Python
                            : JavaScript,
                        "repairs"
                    );
                    ready.Add(scripts);
                }
                scripts.Run(code, by);
#if !WASM_NO_SNAPSHOTS
                // A script that never ends stops the engine. Then it goes back to here.
                scripts.Remember();
#endif
                return true;
            }
            catch (Exception e)
            {
                TakeOut(by);
                Say(by, "", e);
                return false;
            }
            finally
            {
                loading = null;
                engine = null;
            }
        }

        // What each language calls: repair(name, f) and old(...). What C# calls has the name that add gives.
        const string JavaScript =
                // apply, for ... takes twice as long in QuickJS.
                "var old = function() { return repairs.old.apply(repairs, arguments) };\n"
                + "var repair = (name, f) => { globalThis[repairs.add(name)] = function() { repairs.result(f.apply(null, arguments)) } }",
            Lua =
                "function old(...) return repairs.old(...) end\n"
                + "function repair(name, f) _G[repairs.add(name)] = function(...) repairs.result((f(...))) end end",
            Python =
                "old = repairs.old\n"
                + "def repair(name, f):\n    globals()[repairs.add(name)] = lambda *a: repairs.result(f(*a))";

        // What scripts see as repairs.
        sealed class ForScripts : IGuest
        {
            readonly Repairs home;
            readonly GuestType type;

            public ForScripts(Repairs home)
            {
                this.home = home;
                type = new GuestType("repairs", "c Repairs\nm add\nm old\nm result\nm has", null, () =>
                {
                    var types = new List<GuestType>();
                    foreach (Marked one in home.marked)
                        types.AddRange(one.Types());
                    return types.ToArray();
                });
            }

            public GuestType Type
            {
                get { return type; }
            }

            public void Call(int member, Packed p)
            {
                switch (member)
                {
                    case 0:
                        string name = p.Next().Text();
                        if (home.loading == null)
                            throw new InvalidOperationException("repair stands outside of functions that run later");
                        home.Add(name, home.loading, home.engine);
                        p.Give(NameFor(name));
                        return;
                    case 1:
                        RepairedCall call = home.Now();
                        try
                        {
                            call.Pack(RepairedCall.OldCode, p);
                        }
                        catch (Exception e) when (call.IsInOld)
                        {
                            call.Threw = e;
                            throw;
                        }
                        return;
                    case 2:
                        home.Now().Pack(RepairedCall.Answer, p);
                        break;
                    default:
                        p.Give(home.Find(p.Next().Text(), out Marked of, out int number));
                        return;
                }
                p.GiveNull();
            }
        }
#endif

#if !WASM_NO_GUEST_SCRIPTS
        /// <summary>Runs the script that pack.mjs put into a module, for one that comes as a plugin. False: it failed, or there is none.</summary>
        public bool Run(string by, ScriptHost scripts, Instance packed)
        {
            foreach (string export in packed.Module.ExportNames)
                if (export.StartsWith("repairs.", StringComparison.Ordinal))
                {
                    var text = packed.Memory.Read(0, (int)packed.Call(export));
                    return Run(by, scripts, System.Text.Encoding.UTF8.GetString(text), export.Substring(8));
                }
            TakeOut(by);
            Say(by, "", new ArgumentException("there is no script in this module: samples/repairs/pack.mjs"));
            return false;
        }
#endif

#if !WASM_NO_GUEST_PLUGINS
        // ---- compiled plugins

        /// <summary>Gives a plugin the old code of each method that it asks for. Before its instance is made.</summary>
        public Imports AddTo(Imports imports, Module module, GuestHost host)
        {
            if (Array.IndexOf(module.ImportNames, "guest:old/old") >= 0)
                foreach (Marked one in marked)
                    one.AddOld(imports, this, host);
            return imports;
        }

        /// <summary>Takes each repair that the plugin offers. False: one of them cannot be, so nothing of it stays, and <see cref="Failed"/> has heard of it.</summary>
        /// <param name="by">The name for reports, as in LivePlugins.</param>
        /// <param name="host">The one of <see cref="AddTo"/>.</param>
        public bool Use(string by, Instance plugin, GuestHost host)
        {
            TakeOut(by);
            try
            {
                const string at = "guest:repairs/repairs#";
                var offers = new object[marked.Length];
                foreach (string export in plugin.Module.ExportNames)
                    if (export.StartsWith(at, StringComparison.Ordinal))
                    {
                        string name = export.Substring(at.Length);
                        int i = 0;
                        for (; i < marked.Length && (name = NameFor(marked[i], export.Substring(at.Length))) == null; )
                            i++;
                        if (name == null)
                            throw new ArgumentException(
                                "this app has no method that a plugin calls " + export.Substring(at.Length)
                            );
                        Add(name, by, offers[i] = offers[i] ?? marked[i].Offered(plugin, host));
                    }
                return true;
            }
            catch (Exception e)
            {
                TakeOut(by);
                Say(by, "", e);
                return false;
            }
        }

        // Which method shop-price is: Shop.Price.
        static string NameFor(Marked one, string kebab)
        {
            foreach (string name in one.List)
            {
                int at = 0;
                // Without the points and lines the letters are the same.
                foreach (char c in name)
                    if (c != '.' && c != '_')
                    {
                        if (at < kebab.Length && kebab[at] == '-')
                            at++;
                        if (at >= kebab.Length || char.ToLowerInvariant(c) != kebab[at++])
                        {
                            at = -1;
                            break;
                        }
                    }
                if (at == kebab.Length)
                    return name;
            }
            return null;
        }
#endif
    }

    /// <summary>One method, while somebody repairs it. For generated code.</summary>
    public sealed class Repair
    {
        readonly Repairs home;
        readonly object plugin;
#if !WASM_NO_GUEST_SCRIPTS
        readonly string forScripts;
#endif
        internal readonly string Method,
            By;
        internal bool IsRunning,
            HasSaid;

        internal Repair(Repairs home, string method, string by, object plugin)
        {
            this.home = home;
            this.plugin = plugin;
            Method = method;
            By = by;
#if !WASM_NO_GUEST_SCRIPTS
            forScripts = plugin is ScriptHost ? Repairs.NameFor(method) : null;
#endif
        }

        public bool Run(RepairedCall call, bool isVoid)
        {
            return home.Run(this, call, isVoid);
        }

        internal bool IsOf(Repair other)
        {
            return plugin == other.plugin || By == other.By;
        }

        internal void Answer(RepairedCall call)
        {
#if !WASM_NO_GUEST_SCRIPTS
            if (plugin is ScriptHost scripts)
            {
                scripts.Call(forScripts, call);
                return;
            }
#endif
#if !WASM_NO_GUEST_PLUGINS
            call.Run(plugin);
#endif
        }

        // What ScriptHost throws before a script begins, such as when a value for another one is half written. What goes wrong in a script is a ScriptError.
        internal bool IsOutOfReach(Exception e)
        {
#if WASM_NO_GUEST_SCRIPTS
            return false;
#else
            return plugin is ScriptHost && e is InvalidOperationException;
#endif
        }

        internal bool IsBeyondRepair(Exception e)
        {
#if !WASM_NO_GUEST_SCRIPTS
            if (plugin is ScriptHost)
#if WASM_NO_SNAPSHOTS
                return e is WasmTrap || e.InnerException is WasmTrap;
#else
                return false;
#endif
#endif
            return e is WasmTrap;
        }
    }

    /// <summary>What one call of a repaired method has. For generated code.</summary>
    public abstract class RepairedCall
#if !WASM_NO_GUEST_SCRIPTS
        : IGuestCopy
#endif
    {
        /// <summary>The object whose method it is, or null.</summary>
        public object On;

        /// <summary>Whether the repair gave its answer, and whether the old code ran to its end.</summary>
        public bool HasResult,
            HasRun;
        internal bool HasBegun;

        // What the old code threw into a script, which may catch it.
        internal Exception Threw;

        internal bool IsInOld
        {
            get { return HasBegun && !HasRun; }
        }

        protected void Begins()
        {
            HasBegun = true;
            HasRun = false;
        }

#if !WASM_NO_GUEST_SCRIPTS
        /// <summary>What Pack does: writes the arguments for a script, runs the old code with those that a script gives, or takes the answer.</summary>
        public const int Arguments = 0,
            OldCode = 1,
            Answer = 2;
        public abstract void Pack(int what, Packed p);

        public void Give(Packed p)
        {
            Pack(Arguments, p);
        }
#endif
#if !WASM_NO_GUEST_PLUGINS
        public abstract void Run(object plugin);
#endif
    }

    /// <summary>The methods with [CanRepair] of one assembly, by a number. The generator writes it.</summary>
    public abstract class Marked
    {
        string[] list;

        public string[] List
        {
            get { return list = list ?? Names.Split('\n'); }
        }

        public abstract string Names { get; }
        public abstract ref Repair At(int number);
#if !WASM_NO_GUEST_SCRIPTS
        public abstract GuestType[] Types();
#endif
#if !WASM_NO_GUEST_PLUGINS
        public abstract object Offered(Instance plugin, GuestHost host);
        public abstract void AddOld(Imports imports, Repairs repairs, GuestHost host);
#endif
    }
}
