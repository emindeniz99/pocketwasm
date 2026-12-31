// All events of a game at a time: which there are, when each begins and ends, and what becomes of one that fails. Make one for your game, on UnityGame. tools/scripts/docs/programmer.md, "Many events at a time".
#nullable disable
#if UNITY_5_3_OR_NEWER
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using PocketWasm;
using PocketWasm.Scripts;

// Without these lines a WebGL build does not check arrays. The attribute is in Runtime/Checks.cs of the package, src/PocketWasm/Checks.cs here: copy that file too, once.
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, true)]
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, true)]

namespace EventSample
{
    /// <summary>all.json of the server: each NAME.json as text, because the signature is for its bytes.</summary>
    [Serializable]
    public sealed class Orders
    {
        public Order[] list = new Order[0];

        /// <summary>{"stop":true} in the place of the file ends all events. Somebody can write that on a phone, at night. It needs no signature: who holds the server can keep events from players anyway.</summary>
        public bool stop;
    }

    [Serializable]
    public sealed class Order
    {
        public string name = "",
            order = "";
    }

    public sealed class UnityEvents
    {
        sealed class One
        {
            public About About;
            public EventHost Host;
            public JzScript Script;
            public double Until;
            public float Since;

            // Over, or broken: it does not begin again before there is a newer order.
            public bool IsDone;
        }

        readonly UnityGame game;
        readonly string address,
            folder;
        readonly Dictionary<string, One> all = new Dictionary<string, One>();
        bool isAsking,
            isOver;
        float asked;

        /// <summary>Gets each event before its script starts: the name, the host and the script. Here a game sets <c>script.Seed</c>, which a server needs to play the event again, and <c>host.Draw</c>. Set it before the first <see cref="Look"/>.</summary>
        public Action<string, EventHost, JzScript> Prepare;

        // An answer that did not come in this time does not come: Unity ends the coroutines of a game whose object is switched off, without a word.
        const float Lost = 120;

        /// <param name="address">Where the server has what tools/scripts writes into live/, with / at the end.</param>
        /// <param name="folder">Where the modules are kept, such as Application.persistentDataPath: in a folder of their own below it, which nothing else may use.</param>
        public UnityEvents(UnityGame game, string address, string folder)
        {
            this.game = game;
            this.address = address;
            this.folder = Path.Combine(folder, "event-modules");
        }

        /// <summary>Asks the server for the newest orders, begins the events that are on, and gives the open ones their newest end. Call it at the start, when the player comes back to the app, and every five minutes: then an event begins while the game is open, and one that the team took back ends.</summary>
        public void Look()
        {
            if (isAsking && Time.realtimeSinceStartup < asked + Lost)
                return;
            isAsking = true;
            asked = Time.realtimeSinceStartup;
            game.Download(address + "all.json", 1000000, file =>
            {
                isAsking = false;
                if (file != null && !isOver)
                    Follow(file);
            });
        }

        void Follow(byte[] file)
        {
            Orders orders;
            try
            {
                orders = game.Read<Orders>(Encoding.UTF8.GetString(file));
            }
            catch (ArgumentException e)
            {
                Debug.LogWarning("all.json: " + e.Message);
                return;
            }
            if (orders != null && orders.stop)
            {
                foreach (One one in new List<One>(all.Values))
                    if (!one.IsDone)
                        End(one);
                return;
            }
            var on = new HashSet<string>();
            foreach (Order one in orders?.list ?? new Order[0])
                try
                {
                    Follow(one, on);
                }
                // An order with an end that is no date, or a file that another program has: the other events begin all the same.
                catch (Exception e)
                    when (e is FormatException
                        || e is ArgumentException
                        || e is IOException
                        || e is UnauthorizedAccessException
                    )
                {
                    Debug.LogWarning(one.name + ": " + e.Message);
                    // Its module stays for the next look.
                    on.Add(one.name);
                }
            // The other modules go from the phone, also those of events that ended while the player was away. What players got stays noted, for an event can come again.
            try
            {
                foreach (string kept in Directory.GetFiles(folder))
                    if (!on.Contains(Path.GetFileNameWithoutExtension(kept)))
                        File.Delete(kept);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
        }

        void Follow(Order one, HashSet<string> on)
        {
            About about = one == null ? null : game.Follow(one.name, Encoding.UTF8.GetBytes(one.order));
            if (about == null)
                return;
            all.TryGetValue(about.name, out One was);
            bool isLost = was != null && was.Host == null && Time.realtimeSinceStartup >= was.Since + Lost;
            if (was != null && !was.IsDone && !isLost)
                // A new version waits for the next start of the game.
                was.Until = about.Until;
            else if ((was == null || isLost || about.serial > was.About.serial) && about.IsOn(game.Now))
                Fetch(about);
            if (game.Now < about.Until)
                on.Add(about.name);
        }

        void Fetch(About about)
        {
            var one = new One
            {
                About = about,
                Until = about.Until,
                Since = Time.realtimeSinceStartup,
            };
            all[about.name] = one;
            try
            {
                Directory.CreateDirectory(folder);
            }
            // The phone is full, and Keep says so again.
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
            // Only the module that the order names, also when it goes back to an older version.
            var loader = new Loader(folder, about.Takes);
            Module module = loader.Find(about.name, about.version, about.version);
            if (module != null)
            {
                Begin(one, module);
                return;
            }
            game.Download(address + about.module.file, 5000000, file =>
            {
                // It can come late, after another one was asked for.
                if (isOver || one.IsDone || all[about.name] != one)
                    return;
                try
                {
                    module = file == null ? null : Keep(loader, about, file);
                }
                // Not the file that the order names, such as in the middle of an upload.
                catch (WasmTrap e)
                {
                    Debug.LogWarning(about.name + ": " + e.Message);
                }
                // Its time can be over by now, also by a newer order, and the answer of a server says what time it is.
                if (module != null && about.IsOn(game.Now) && game.Now < one.Until)
                    Begin(one, module);
                else
                    // The next look asks again.
                    all.Remove(about.name);
            });
        }

        static Module Keep(Loader loader, About about, byte[] file)
        {
            try
            {
                return loader.Keep(about.name, about.version, file, about.version);
            }
            // The phone is full: play it now, and download it again the next time.
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                return loader.Read(about.name, about.version, file);
            }
        }

        void Begin(One one, Module module)
        {
            Try(one, () =>
            {
                EventRules rules = one.About.Rules();
                one.Host = new EventHost(one.About.name, game, rules) { Version = one.About.version };
                one.Script = new JzScript(
                    module,
                    one.Host.Functions,
                    new Limits { Fuel = rules.Steps, Bytes = rules.Megabytes << 20 }
                );
                one.Script.Log = (level, line) => Debug.Log(one.About.name + ": " + line);
                if (game.HasServerTime)
                    one.Script.Clock = () => game.Now;
                one.Script.Unhandled = e => Say(one, e);
                Prepare?.Invoke(one.About.name, one.Host, one.Script);
                one.Host.Begin(one.Script);
                one.Script.Call("start", one.About.Start());
            });
        }

        /// <summary>In each frame.</summary>
        public void Advance(double milliseconds)
        {
            // A copy: an event can begin or end meanwhile.
            foreach (One one in new List<One>(all.Values))
                if (one.Host == null || one.IsDone)
                    continue;
                else if (game.Now >= one.Until)
                    End(one);
                else
                    Try(one, () => one.Host.Advance(milliseconds));
        }

        /// <summary>The player touched the badge or the offer of this event.</summary>
        public void Touched(string eventName)
        {
            if (all.TryGetValue(eventName, out One one) && one.Host != null && !one.IsDone)
                Try(one, one.Host.Touched);
        }

        /// <summary>What happened in the game, for all events: <see cref="EventHost.Tell"/>.</summary>
        public void Tell(string name, double value = 0, string text = "")
        {
            foreach (One one in new List<One>(all.Values))
                if (one.Host != null && !one.IsDone)
                    Try(one, () => one.Host.Tell(name, value, text));
        }

        /// <summary>The names of the events that are open now.</summary>
        public string[] Open
        {
            get
            {
                var names = new List<string>();
                foreach (One one in all.Values)
                    if (one.Host != null && !one.IsDone)
                        names.Add(one.About.name);
                return names.ToArray();
            }
        }

        /// <summary>The scene ends.</summary>
        public void End()
        {
            isOver = true;
            foreach (One one in new List<One>(all.Values))
                if (!one.IsDone)
                    End(one);
        }

        static void End(One one)
        {
            one.IsDone = true;
            one.Host?.End();
        }

        static void Say(One one, ScriptException e)
        {
            Debug.LogWarning(one.About.name + ": " + e.Name + ": " + e.Message + "\n" + one.Script?.Report(e));
            one.Host?.Failed(e);
        }

        // One event ends, and the others and the game go on.
        static void Try(One one, Action act)
        {
            try
            {
                act();
            }
            catch (ScriptException e)
            {
                Say(one, e);
            }
            catch (Exception e)
                when (e is WasmTrap
                    || e is IOException
                    || e is UnauthorizedAccessException
                    || e is ArgumentException
                    || e is FormatException
                    || e is InvalidOperationException
                )
            {
                Debug.LogWarning(one.About.name + ": " + e.Message);
                one.Host?.Failed(e);
                End(one);
            }
        }
    }
}
#endif
