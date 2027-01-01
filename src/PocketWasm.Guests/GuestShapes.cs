#if WASM_GUESTS && !WASM_NO_GUEST_PLUGINS
using System;
using System.Collections.Generic;
using System.Text;

namespace PocketWasm.Generated
{
    /// <summary>
    /// Whether the structs and enums that a plugin was made with are those of the game. A plugin has a field by its place, so one from before two fields changed places would take the price for the count.
    /// <para>What wit-bindgen makes puts the whole interface into a section of the module, "component-type", as the Component Model writes types. This reads it once, when the plugin starts, and looks at the functions that the plugin uses and at no others. Without the section, or with one that this does not know, a plugin starts as it is.</para>
    /// </summary>
    sealed class GuestShapes
    {
        // The types without a name of their own, from 0x73 up.
        readonly string[] simple = "string char f64 f32 u64 s64 u32 s32 u16 s16 u8 s8 bool".Split(' ');

        readonly string at;

        // A line for each: "offer name:string price:s32" or "rarity common rare".
        readonly string[] game;

        // The functions of the plugin, those that it imports or those that it gives: "guest:game/game#pay".
        readonly Dictionary<string, object> used = new Dictionary<string, object>(NameHash.Compare);

        // How many letters it may still write down. A few bytes can name a long type again and again.
        int left = 1000000;

        // What differs in the interface, and in the type that is read now.
        string said,
            wrong;

        // The types of an instance or a component, by their number. A file names only those before, so each is read once.
        sealed class Scope
        {
            // As game.wit writes the type: "list<offer>". A struct or an enum without a name begins with a blank, and is what stands behind the name in a line of the game.
            public readonly List<string> Words = new List<string>();

            // What differs in it or in one that it uses, or null.
            public readonly List<string> Wrong = new List<string>();
        }

        GuestShapes(string at, string types)
        {
            this.at = at;
            game = types.Split('\n');
        }

        /// <summary>gives: what the plugin takes its functions from, or null for the functions that it offers itself. One that is not there is one that the plugin asks for, and its structs can be as new as itself.</summary>
        public static void Check(Module module, string at, string types, Imports gives)
        {
            var one = new GuestShapes(at, types);
            foreach (Item f in gives == null ? module.Exports : module.Imports)
                if (gives == null || gives.Has(f.Module, f.Name))
                    one.used[gives == null ? f.Name : f.Module + "#" + f.Name] = one;
            var r = new Reader(module.Bytes, 8, module.Bytes.Length);
            while (r.P < r.End)
            {
                int id = r.Byte(),
                    size = r.Count(),
                    from = r.Skip(size);
                if (id == 0)
                    one.Section(new Reader(module.Bytes, from, r.P));
            }
            if (one.said != null)
                Fail.Unlinkable(
                    "the plugin was made for another version of the game: "
                        + one.said
                        + ". Make the plugin anew, or let the game keep the old one and give the new one another name"
                );
        }

        void Section(Reader r)
        {
            if (!r.Name().StartsWith("component-type", StringComparison.Ordinal))
                return;
            try
            {
                // A component with one type in it, the world of the plugin.
                r.Skip(8);
                while (r.Byte() != 7)
                    r.Skip(r.Count());
                r.Count();
                r.Count();
                Type(r, new Scope(), 0);
            }
            // Damaged, or of a later form. It says nothing then, and the module runs without it.
            catch (WasmTrap) { }
        }

        static void Unknown()
        {
            Fail.Malformed("a type that is not known here");
        }

        // Of a component or an instance. An export of a type is one more. Gives what differs for a function that the plugin uses.
        string Declarations(Reader r, int deep)
        {
            // They stand in each other three deep.
            if (deep > 4)
                Unknown();
            int n = r.Count();
            // They grow with what is read: a file can say that there are as many as it has bytes, again in each one.
            var s = new Scope();
            string first = null;
            for (; n > 0; n--)
            {
                int kind = r.Byte();
                wrong = null;
                string word = null;
                if (kind == 1)
                    word = Type(r, s, deep);
                else if (kind == 2)
                {
                    // A type of another interface: nobody knows here what it is.
                    if (r.Byte() != 3)
                        Unknown();
                    int from = r.Byte();
                    r.U();
                    if (from == 2)
                        r.U();
                    else
                        r.Name();
                }
                else if (kind == 3 || kind == 4)
                {
                    r.Byte();
                    word = r.Name();
                    int sort = r.Byte();
                    // A type under a name, or a resource.
                    if (sort == 3)
                    {
                        if (r.Byte() == 0)
                        {
                            string its = Word(r.U(), s);
                            if (its != null && its.StartsWith(" ", StringComparison.Ordinal))
                                wrong = Compare(word, its) ?? wrong;
                        }
                    }
                    else
                    {
                        Word(r.U(), s);
                        if (sort == 5 && word == at)
                            said = said ?? wrong;
                        else if (sort == 1 && used.ContainsKey(at + "#" + word))
                            first = first ?? wrong;
                        continue;
                    }
                }
                else
                    Unknown();
                s.Words.Add(word);
                s.Wrong.Add(wrong);
            }
            return first;
        }

        // How the type reads that stands here.
        string Type(Reader r, Scope s, int deep)
        {
            int kind = r.Byte();
            if (kind >= 0x73 && kind <= 0x7F)
                return simple[kind - 0x73];
            if (kind == 0x41 || kind == 0x42)
            {
                wrong = Declarations(r, deep + 1);
                return null;
            }
            // A list, an option, a handle, one that is lent.
            if (kind == 0x70 || kind == 0x6B || kind == 0x69 || kind == 0x68)
            {
                string of = Value(r, s);
                return kind == 0x69
                    ? of
                    : Short(
                        (
                            kind == 0x70 ? "list<"
                            : kind == 0x6B ? "option<"
                            : "borrow<"
                        )
                            + of
                            + ">"
                    );
            }
            // A result, a stream, a future.
            if (kind == 0x6A || kind == 0x66 || kind == 0x65)
            {
                for (int i = kind == 0x6A ? 2 : 1; i > 0; i--)
                    if (r.Byte() != 0)
                        Value(r, s);
                return null;
            }
            bool isFunction = kind == 0x40 || kind == 0x43,
                isTuple = kind == 0x6F,
                isVariant = kind == 0x71;
            // Else a struct, an enum or flags.
            if (!isFunction && !isTuple && !isVariant && kind != 0x72 && kind != 0x6D && kind != 0x6E)
                Unknown();
            var all = new StringBuilder();
            for (int n = r.Count(); n > 0; n--)
            {
                if (!isTuple)
                    all.Append(' ').Append(r.Name());
                if (isVariant ? r.Byte() != 0 : kind != 0x6D && kind != 0x6E)
                    all.Append(':').Append(Short(Value(r, s)));
                if (isVariant)
                    r.Byte();
            }
            if (!isFunction)
                return Short(all.ToString());
            // One result or none.
            if (r.Byte() == 0)
                Value(r, s);
            else
                r.Byte();
            return null;
        }

        string Short(string s)
        {
            if ((left -= s.Length) < 0)
                Unknown();
            return s;
        }

        string Value(Reader r, Scope s)
        {
            int x = (int)r.S(33);
            return x < 0 && x >= -13 ? simple[13 + x] : Word(x, s);
        }

        string Word(int type, Scope s)
        {
            if ((uint)type >= (uint)s.Words.Count)
                Unknown();
            wrong = wrong ?? s.Wrong[type];
            return s.Words[type] ?? "?";
        }

        string Compare(string name, string there)
        {
            string here = null;
            bool isThere = false;
            foreach (string line in game)
            {
                int blank = line.IndexOf(' ');
                string its = line.Substring(blank);
                if (line == name + its)
                    here = its;
                isThere |= its == there;
            }
            // A type gets a longer name when another one of the game takes its own, and then the plugin is right all the same.
            // An enum of the game may have more cases behind those that the plugin knows.
            bool isEnum = there.IndexOf(':') < 0;
            if (
                here == null
                    ? isThere
                    : here == there || isEnum && here.StartsWith(there + " ", StringComparison.Ordinal)
            )
                return null;
            string r =
                (isEnum ? "the enum " : "the struct ")
                + name
                + " has"
                + there
                + " there, and here"
                + (here ?? " is none");
            return r.Length > 1000 ? r.Substring(0, 1000) : r;
        }
    }
}
#endif
