using System;
using System.Collections.Generic;

#nullable disable
#if UNITY_5_3_OR_NEWER
// Without these lines a WebGL build does not check arrays. The attribute is in Runtime/Checks.cs of the package, src/PocketWasm/Checks.cs here: copy that file too, once.
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, true)]
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, true)]
#endif

namespace PocketWasm.Samples
{
    /// <summary>
    /// For modules of C++ that tell JavaScript about their classes when they start (Emscripten's embind). This keeps what they tell, so C# can call the methods by name.
    /// Numbers go as they are (<see cref="Bits.Of(float)"/> for floats), an object is its address. Text and values of JavaScript it does not do.
    /// </summary>
    sealed class Embind
    {
        struct Method
        {
            // Invoker: the function in the table that calls it. What: the first number that this one wants.
            public int Invoker,
                What;
        }

        readonly Dictionary<string, Method> methods = new Dictionary<string, Method>();
        readonly Dictionary<int, string> types = new Dictionary<int, string>();

        /// <summary>The module's table of functions, which its JavaScript calls __indirect_function_table. Give it before the first call.</summary>
        public Table Table;

        /// <summary>All that it can call: Class.method, and Struct.field for the fields of a struct.</summary>
        public ICollection<string> Names
        {
            get { return methods.Keys; }
        }

        /// <param name="module">The module name of the imports.</param>
        /// <param name="letters">The import for each function that embind has, when a tool made them short: "h=class a=class_function". The JavaScript of the package says which is which. Null: they have their long names.</param>
        public Imports AddTo(Imports imports, string module = "env", string letters = null)
        {
            var all = new Dictionary<string, HostFunction>
            {
                // class: its type, two types of pointers to it, five more, its name.
                { "class", c => Name(c, c.Int(10)) },
                { "value_object", c => Name(c, c.Int(1)) },
                { "class_function", c => Add(c, 1, c.Int(5), c.Int(6)) },
                { "class_class_function", c => Add(c, 1, c.Int(5), c.Int(6)) },
                { "class_constructor", c => Add(c, 0, c.Int(4), c.Int(5)) },
                { "value_object_field", c => Add(c, 1, c.Int(4), c.Int(5)) },
            };
            if (letters == null)
                foreach (KeyValuePair<string, HostFunction> one in all)
                    imports.Add(module, "_embind_register_" + one.Key, null, one.Value);
            else
                foreach (string one in letters.Split(' '))
                {
                    int i = one.IndexOf('=');
                    imports.Add(
                        module,
                        one.Substring(0, i),
                        null,
                        all.TryGetValue(one.Substring(i + 1), out HostFunction f) ? f : c => 0
                    );
                }
            return imports;
        }

        long Name(Call c, int name)
        {
            types[c.Int(0)] = Emscripten.Text(c.Memory, name);
            return 0;
        }

        long Add(Call c, int name, int invoker, int what)
        {
            string of = types.TryGetValue(c.Int(0), out string s) ? s : "?";
            // A name that is there twice takes another count of arguments. The first one stays.
            string full = of + "." + (name == 0 ? "new" : Emscripten.Text(c.Memory, c.Int(name)));
            if (!methods.ContainsKey(full))
                methods.Add(full, new Method { Invoker = invoker, What = what });
            return 0;
        }

        /// <summary>Calls a method: first the object, then its arguments. A method that gives a struct gives its address.</summary>
        public long Call(string name, params long[] arguments)
        {
            if (!methods.TryGetValue(name, out Method m))
                throw new ArgumentException("the module has no " + name);
            var all = new long[arguments.Length + 1];
            all[0] = m.What;
            arguments.CopyTo(all, 1);
            return Table[m.Invoker].Call(all);
        }
    }
}
