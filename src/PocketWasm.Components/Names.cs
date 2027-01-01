#if WASM_COMPONENTS
using System.Collections.Generic;

namespace PocketWasm
{
    // The rules for names, and for the types that others need a name for. Nothing at run time depends on them, so WASM_NO_VALIDATOR takes them out.
#if WASM_NO_VALIDATOR
    sealed partial class Scope
    {
        void Take(string name, string[] extra, ref Thing one, bool import) { }

        void Take(string name, string[] extra, Thing one, Bag before, Names names, string what) { }

        static void Labels(string[] names) { }

        static void Signed(Thing function, string signature, string what) { }
    }

    sealed class Names { }
#else
    sealed partial class Scope
    {
        readonly Names importNames = new Names(),
            exportNames = new Names();

        // The types that got a name for others by an import, and by an export.
        readonly Map imported = new Map(),
            exported = new Map();

        // An import or export: its name, whether others can name the types in it, and the new types that it makes.
        void Take(string name, string[] extra, ref Thing one, bool import)
        {
            CType type = one.Type;
            if (type != null)
            {
                budget.Pay(type.Weight * 4);
                if (import && one.Own != null)
                    for (int i = 0; i < one.Own.Count; i++)
                        imported[one.Own[i]] = one;
                if (one.Sort == Sort.Type)
                {
                    // One of an instance or a component has its own list of what it gives.
                    budget.Take(((type.Exports?.Count ?? 0) + (type.Imports?.Count ?? 0)) * 100L);
                    one = new Thing(Sort.Type, new Copy(null, null).New(type)) { Own = one.Own };
                    if (!isInstance && !IsVisibleInside(one.Type, import))
                        Fail.Invalid("type not valid to be used as " + (import ? "import" : "export"));
                    (import ? imported : exported)[one.Type] = one.Type;
                }
                else if (one.Sort == Sort.Instance)
                {
                    if (!isInstance && !IsVisible(type, import))
                        Fail.Invalid("instance not valid to be used as " + (import ? "import" : "export"));
                }
                else if (one.Sort == Sort.Func && !isInstance && !IsVisible(type, import))
                    Fail.Invalid("func not valid to be used as " + (import ? "import" : "export"));
            }
            Take(
                name,
                extra,
                one,
                import ? Imports : Exports,
                import ? importNames : exportNames,
                import ? "import" : "export"
            );
        }

        void Take(string name, string[] extra, Thing one, Bag before, Names names, string what)
        {
            names.Add(name, what);
            names.Check(name, extra, one, before);
        }

        // Whether everything in it that needs a name has one.
        bool IsVisible(CType type, bool import)
        {
            if (
                type == null
                || !type.IsRigid
                || type.Kind == Kind.Component
                || imported.Has(type)
                || !import && exported.Has(type)
            )
                return true;
            if (
                type.Kind == Kind.Resource
                || type.Kind == Kind.Record
                || type.Kind == Kind.Flags
                || type.Kind == Kind.Variant
                || type.Kind == Kind.Enum
            )
                return false;
            return IsVisibleInside(type, import);
        }

        bool IsVisibleInside(CType type, bool import)
        {
            if (type.Kind == Kind.Component || type.Kind == Kind.Module)
                return true;
            if (type.Kind == Kind.Instance)
            {
                // What it exports as a type has a name for what comes behind it.
                for (int i = 0; i < type.Exports.Count; i++)
                {
                    Thing one = type.Exports[i];
                    if (one.Type == null)
                        continue;
                    if (one.Sort != Sort.Type)
                    {
                        if (!IsVisible(one.Type, import))
                            return false;
                        continue;
                    }
                    if (!IsVisibleInside(one.Type, import))
                        return false;
                    (import ? imported : exported)[one.Type] = one.Type;
                }
                return true;
            }
            // An import that is the same resource as another one: that one has to come in too.
            if (import && type.Kind == Kind.Resource && !imported.Has(type.Resource))
                return false;
            foreach (CType one in type.Of)
                if (!IsVisible(one, import))
                    return false;
            return IsVisible(type.Result, import);
        }

        static void Labels(string[] names)
        {
            if (names == null)
                return;
            var all = new Names();
            foreach (string one in names)
            {
                if (one.Length == 0)
                    Fail.Invalid("a name cannot be empty");
                if (!Names.IsLabel(one, 0, one.Length))
                    Fail.Invalid("name `" + one + "` is not in kebab case");
                all.Add(one, "field");
            }
        }

        static void Signed(Thing function, string signature, string what)
        {
            if (function != null && function.Core != null && Letters.Show(function.Core.Function) != signature)
                Fail.Invalid(
                    what
                        + " uses a core function with an incorrect signature: "
                        + Letters.Show(function.Core.Function)
                        + ", not "
                        + signature
                );
        }
    }

    sealed class Names
    {
        readonly Dictionary<string, object> used = new Dictionary<string, object>(NameHash.Compare);

        // Two names that a language may not tell apart are the same.
        public void Add(string name, string what)
        {
            var plain = new char[name.Length];
            int n = 0,
                dot = -1,
                from = Part(name);
            for (int i = from; i < name.Length; i++)
            {
                char c = name[i];
                if (c == '-')
                    continue;
                if (c == '.' && dot < 0 && from > 0)
                    dot = n;
                plain[n++] = (char)(c >= 'A' && c <= 'Z' ? c + 32 : c);
            }
            // A method with the name of its resource looks like a constructor.
            if (dot > 0 && n == dot * 2 + 1)
            {
                int k = 0;
                while (k < dot && plain[k] == plain[dot + 1 + k])
                    k++;
                if (k == dot)
                    n = dot;
            }
            string key = new string(plain, 0, n);
            if (used.TryGetValue(key, out object before))
                Fail.Invalid(what + " name `" + name + "` conflicts with previous name `" + before + "`");
            used.Add(key, name);
        }

        // Where the name of a resource begins in [method]a.b and [static]a.b. 0 for any other name.
        static int Part(string name)
        {
            return Starts(name, "[method]") || Starts(name, "[static]") ? 8 : 0;
        }

        static bool Starts(string name, string with)
        {
            int i = 0;
            while (i < with.Length && i < name.Length && name[i] == with[i])
                i++;
            return i == with.Length;
        }

        // The name itself, and what a function has to look like that belongs to a resource.
        public void Check(string name, string[] extra, Thing one, Bag before)
        {
            string implements = extra[0],
                version = extra[1];
            bool isInterface = name.IndexOf(':') >= 0;
            if (one.Sort != Sort.Instance && (implements != null || version != null))
                Fail.Invalid("only instances can have an `implements` or a `version-suffix`");
            if (version != null)
            {
                if (version.Length == 0)
                    Fail.Invalid("version suffix cannot be empty");
                if (implements == null && !isInterface)
                    Fail.Invalid("`version-suffix` requires an interface name or `implements`");
            }
            if (isInterface && implements != null)
                Fail.Invalid("name `" + name + "` is not valid with `implements`");
            if (isInterface || implements != null)
                Interface(implements ?? name, version);
            if (isInterface)
                return;
            int at = Starts(name, "[constructor]") ? 13 : Part(name);
            if (at != 8 && !IsLabel(name, at, name.Length))
                Fail.Invalid("`" + name + "` is not in kebab case, so it is not a valid extern name");
            if (at == 0)
                return;
            int dot = at == 8 ? name.IndexOf('.') : name.Length;
            if (dot < 0)
                Fail.Invalid("failed to find `.` character in `" + name + "`");
            if (!IsLabel(name, at, dot) || at == 8 && !IsLabel(name, dot + 1, name.Length))
                Fail.Invalid("`" + name + "` is not in kebab case");
            if (one.Sort != Sort.Func)
                Fail.Invalid("`" + name + "` is not a func");
            Thing resource = before.Find(name.Substring(at, dot - at));
            CType its = null,
                type = one.Type;
            if (name[1] == 'c')
            {
                its = type.Result;
                if (its == null)
                    Fail.Invalid("`" + name + "` should return one value");
                if (its.Kind == Kind.Result)
                    its = its.Of[0];
                if (its == null || its.Kind != Kind.Own)
                    Fail.Invalid("function should return `(own $T)` or `(result (own $T))`: `" + name + "`");
            }
            else if (name[1] == 'm')
            {
                if (type.Of.Length == 0)
                    Fail.Invalid("`" + name + "` should have at least one argument");
                if (type.Names[0] != "self")
                    Fail.Invalid("`" + name + "` should have a first argument called `self`");
                its = type.Of[0];
                if (its.Kind != Kind.Borrow)
                    Fail.Invalid("`" + name + "` should take a first argument of `(borrow $T)`");
            }
            if (resource == null || resource.Type == null || resource.Type.Kind != Kind.Resource)
                Fail.Invalid("the resource of `" + name + "` is not known in this context");
            if (its != null && its.Of[0] != resource.Type)
                Fail.Invalid("function does not match expected resource name: `" + name + "`");
        }

        // Words with - between them, each in small or in large letters. The first one starts with a letter.
        public static bool IsLabel(string s, int from, int to, bool large = true)
        {
            int start = from;
            bool small = false,
                big = false;
            for (int i = from; ; i++)
            {
                if (i == to || s[i] == '-')
                {
                    if (i == start || i >= to)
                        return i > start;
                    start = i + 1;
                    small = big = false;
                    continue;
                }
                char c = s[i];
                if (c >= 'a' && c <= 'z')
                    small = true;
                else if (large && c >= 'A' && c <= 'Z')
                    big = true;
                else if (c < '0' || c > '9' || i == from)
                    return false;
                if (small && big)
                    return false;
            }
        }

        // Such as wasi:http/types@0.2.1.
        static void Interface(string name, string version)
        {
            int colon = name.IndexOf(':'),
                slash = name.IndexOf('/'),
                at = name.IndexOf('@');
            int end = at < 0 ? name.Length : at;
            if (
                colon < 0
                || !IsLabel(name, 0, colon, false)
                || slash < colon
                || !IsLabel(name, colon + 1, slash, false)
                || slash >= end
                || !IsLabel(name, slash + 1, end)
            )
                Fail.Invalid("`" + name + "` is not a valid extern name: it must be an interface such as a:b/c@1.0.0");
            if (at < 0)
            {
                if (version != null)
                    Fail.Invalid("a version suffix requires the name to have a version");
                return;
            }
            string whole = name.Substring(at + 1) + version;
            int plain = Version(whole);
            if (plain < 0)
                Fail.Invalid("`" + whole + "` is not valid: invalid interface version");
            if (version != null && plain != whole.Length - version.Length)
                Fail.Invalid("`" + name.Substring(at + 1) + "` is not the canonical version of `" + whole + "`");
        }

        // How long the part of a version is that has to be the same for two that work together, or -1 when it is no version: 1 of 1.2.3, 0.2 of 0.2.6, all of 1.0.0-rc.
        public static int Version(string s)
        {
            int plus = s.IndexOf('+'),
                end = plus < 0 ? s.Length : plus,
                minus = s.IndexOf('-', 0, end),
                core = minus < 0 ? end : minus;
            int first = s.IndexOf('.'),
                second = first < 0 ? -1 : s.IndexOf('.', first + 1);
            if (
                second < 0
                || second >= core
                || !IsNumber(s, 0, first)
                || !IsNumber(s, first + 1, second)
                || !IsNumber(s, second + 1, core)
            )
                return -1;
            if (
                minus >= 0 && !AreWords(s, minus + 1, end, true)
                || plus >= 0 && !AreWords(s, plus + 1, s.Length, false)
            )
                return -1;
            return minus >= 0 ? end
                : s[0] != '0' ? first
                : s[first + 1] != '0' ? second
                : core;
        }

        static bool IsNumber(string s, int from, int to)
        {
            if (from >= to || s[from] == '0' && to - from > 1)
                return false;
            for (int i = from; i < to; i++)
                if (s[i] < '0' || s[i] > '9')
                    return false;
            return true;
        }

        static bool AreWords(string s, int from, int to, bool numbers)
        {
            for (int i = from, start = from; ; i++)
            {
                if (i == to || s[i] == '.')
                {
                    if (i == start)
                        return false;
                    // A number does not start with 0.
                    if (numbers && s[start] == '0' && i - start > 1)
                    {
                        bool all = true;
                        for (int k = start; k < i; k++)
                            all &= s[k] >= '0' && s[k] <= '9';
                        if (all)
                            return false;
                    }
                    if (i == to)
                        return true;
                    start = i + 1;
                }
                else if (
                    !(
                        s[i] >= 'a' && s[i] <= 'z'
                        || s[i] >= 'A' && s[i] <= 'Z'
                        || s[i] >= '0' && s[i] <= '9'
                        || s[i] == '-'
                    )
                )
                    return false;
            }
        }
    }
#endif
}
#endif
