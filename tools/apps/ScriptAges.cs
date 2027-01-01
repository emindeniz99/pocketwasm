using System;
using System.Collections.Generic;
using System.Linq;

namespace PocketWasm.Guests.Generator
{
    /// <summary>What a class of the game had for scripts in one app. Api is null when that app does not have the class.</summary>
    sealed class AppApi
    {
        public string Version;
        public ScriptApi Api;
    }

    /// <summary>One description for apps of different ages, and what a new app breaks. Unity's editor and tools/apps compile this file.</summary>
    static class ScriptAges
    {
        /// <summary>Whether a version of an app is before, at or behind another one, by its numbers: 1.10 comes after 1.9, and 2.0-beta before 2.0.</summary>
        public static int Compare(string a, string b)
        {
            int i = 0,
                k = 0;
            while (i < a.Length || k < b.Length)
            {
                long x = Number(a, ref i),
                    y = Number(b, ref k);
                if (x != y)
                    return x < y ? -1 : 1;
                string wordA = Word(a, ref i),
                    wordB = Word(b, ref k);
                // 2.0-beta has a word where 2.0 ends.
                if ((wordA == "") != (wordB == ""))
                    return wordA == "" ? 1 : -1;
                int word = string.CompareOrdinal(wordA, wordB);
                if (word != 0)
                    return word < 0 ? -1 : 1;
            }
            return 0;
        }

        // Behind the end a version goes on with zeros: 2.0 is 2.0.0.
        static long Number(string s, ref int i)
        {
            while (i < s.Length && s[i] == '.')
                i++;
            long n = 0;
            for (; i < s.Length && s[i] >= '0' && s[i] <= '9'; i++)
                n = Math.Min(n * 10 + s[i] - '0', 1000000000000);
            return n;
        }

        static string Word(string s, ref int i)
        {
            int from = i;
            while (i < s.Length && s[i] != '.' && (s[i] < '0' || s[i] > '9'))
                i++;
            return s.Substring(from, i - from).Trim(' ', '-', '_', '+', '(', ')');
        }

        /// <summary>What an app without a file of its own had, as far as [Since] says it.</summary>
        public static ScriptApi Before(ScriptApi now, string version)
        {
            Func<string, bool> isThere = since => since == null || Compare(since, version) <= 0;
            if (now == null || !isThere(now.Since))
                return null;
            return new ScriptApi
            {
                Name = now.Name,
                Class = now.Class,
                Said = now.Said,
                Since = now.Since,
                Members = now.Members.Where(m => isThere(m.Since)).ToList(),
                Types = now
                    .Types.Select(t => new ScriptType
                    {
                        Kind = t.Kind,
                        Name = t.Name,
                        Said = t.Said,
                        IsShared = t.IsShared,
                        Members = t.Members.Where(m => isThere(m.Since)).ToList(),
                    })
                    .ToList(),
            };
        }

        /// <summary>One description with all that any of the apps has.</summary>
        /// <param name="apps">From the oldest to the newest.</param>
        /// <param name="only">For the types of one app: what this one has is there without a question. Null: only what all of them have.</param>
        public static ScriptApi Join(List<AppApi> apps, string only = null)
        {
            List<AppApi> with = apps.Where(a => a.Api != null).ToList();
            if (with.Count == 0)
                return null;
            ScriptApi first = (with.FirstOrDefault(a => a.Version == only) ?? with[with.Count - 1]).Api;
            var r = new ScriptApi
            {
                Name = first.Name,
                Class = first.Class,
                Said = first.Said,
                Since = first.Since,
                Age = AgeOf(apps, a => a.Api != null, a => true, only, first.Since),
                Members = Join(apps, a => a.Api?.Members, only),
            };
            foreach (string name in Names(with, a => a.Api.Types.Select(t => t.Name)))
            {
                Func<AppApi, ScriptType> find = a => a.Api?.Types.FirstOrDefault(t => t.Name == name);
                ScriptType type = find(
                    with.FirstOrDefault(a => a.Version == only && find(a) != null) ?? with.Last(a => find(a) != null)
                );
                r.Types.Add(
                    new ScriptType
                    {
                        Kind = type.Kind,
                        Name = name,
                        Said = type.Said,
                        IsShared = type.IsShared,
                        // One that became something else: the last one counts.
                        Members = Join(
                            apps,
                            a => find(a) is ScriptType t && t.Kind == type.Kind ? t.Members : null,
                            only
                        ),
                    }
                );
            }
            return r;
        }

        /// <summary>The same as if each app had all of it.</summary>
        public static ScriptApi Whole(ScriptApi api)
        {
            Func<Age, Age> all = age => new Age(false, age.From, age.Until);
            api.Age = all(api.Age);
            foreach (ScriptMember m in api.Members.Concat(api.Types.SelectMany(t => t.Members)))
                m.Age = all(m.Age);
            return api;
        }

        // The newest order, and behind it what is gone.
        static List<string> Names(List<AppApi> apps, Func<AppApi, IEnumerable<string>> of)
        {
            return Enumerable.Reverse(apps).SelectMany(of).Distinct().ToList();
        }

        static List<ScriptMember> Join(List<AppApi> apps, Func<AppApi, List<ScriptMember>> of, string only)
        {
            List<AppApi> with = apps.Where(a => of(a) != null).ToList();
            var r = new List<ScriptMember>();
            foreach (string name in Names(with, a => of(a).Select(m => m.Name)))
            {
                Func<AppApi, ScriptMember> find = a => of(a)?.FirstOrDefault(m => m.Name == name);
                AppApi from = with.FirstOrDefault(a => a.Version == only && find(a) != null)
                    ?? with.Last(a => find(a) != null);
                ScriptMember m = find(from);
                // An app that knows a case alone can take it.
                if (only != null && m.Use == ScriptUse.Case && from.Version != only && with.Any(a => a.Version == only))
                    continue;
                r.Add(
                    new ScriptMember
                    {
                        Use = m.Use,
                        Name = name,
                        Type = m.Type,
                        Arguments = m.Arguments,
                        IsLater = m.IsLater,
                        CanFail = m.CanFail,
                        Said = m.Said,
                        Since = m.Since,
                        Age = AgeOf(apps, a => find(a) != null, a => of(a) != null, only, m.Since),
                    }
                );
            }
            return r;
        }

        // has: this app has the member. could: it has the type around it, so somebody can miss the member there.
        static Age AgeOf(List<AppApi> apps, Func<AppApi, bool> has, Func<AppApi, bool> could, string only, string since)
        {
            int first = apps.FindIndex(a => has(a)),
                last = apps.FindLastIndex(a => has(a));
            string from = apps.Take(first).Any(could) ? apps[first].Version : null;
            // Between two apps that left something, [Since] can be more exact.
            if (from != null && since != null && Compare(since, from) < 0)
                from = since;
            return new Age(
                apps.Any(a => (only == null || a.Version == only) && could(a) && !has(a)),
                from,
                apps.Skip(last + 1).Any(could) ? apps[last].Version : null
            );
        }

        // ---- what a new app breaks

        /// <summary>What scripts that are out cannot do any more in the new app, a line for each. They were written for the old one.</summary>
        public static List<string> Breaks(ScriptApi old, ScriptApi now)
        {
            var r = new List<string>();
            if (old == null)
                return r;
            if (now == null)
            {
                r.Add(old.Name + " is gone. Scripts that are out use it, so keep the class");
                return r;
            }
            Breaks(r, old, now, old.Members, now.Members, old.Name + ".");
            HashSet<string> given = Given(now),
                got = Got(now);
            foreach (ScriptType was in old.Types)
            {
                ScriptType t = now.Types.FirstOrDefault(x => x.Name == was.Name);
                // Nobody gives or takes one any more. What did is in the lines above.
                if (t == null)
                    continue;
                if (t.Kind != was.Kind)
                    r.Add(
                        was.Name
                            + " is "
                            + Named(t.Kind)
                            + " now and was "
                            + Named(was.Kind)
                            + ". Give the new one another name"
                    );
                else if (t.Kind == ScriptKind.Object)
                    Breaks(r, old, now, was.Members, t.Members, was.Name + ".");
                else if (t.Kind == ScriptKind.Enum)
                {
                    foreach (ScriptMember one in was.Members.Where(m => t.Members.All(x => x.Name != m.Name)))
                        r.Add(
                            was.Name
                                + " has no \""
                                + one.Name
                                + "\" any more. Scripts that are out write it, so keep the case"
                        );
                }
                else
                {
                    foreach (ScriptMember f in t.Members)
                        if (given.Contains(t.Name) && !f.Type.IsOption && was.Members.All(x => x.Name != f.Name))
                            r.Add(
                                t.Name
                                    + " has a new field, "
                                    + f.Name
                                    + ", and scripts that are out do not give it. Let it be one that can be null, such as int?, or take a new struct"
                            );
                    foreach (ScriptMember f in was.Members)
                    {
                        ScriptMember m = t.Members.FirstOrDefault(x => x.Name == f.Name);
                        if (m == null && (got.Contains(t.Name) || given.Contains(t.Name)))
                            r.Add(
                                t.Name
                                    + "."
                                    + f.Name
                                    + " is gone. Scripts that are out "
                                    + (got.Contains(t.Name) ? "read it" : "give it, and what they say is lost")
                                    + ". Keep the field"
                            );
                        else if (m != null && !IsSame(old, f.Type, now, m.Type, false))
                            r.Add(
                                t.Name
                                    + "."
                                    + f.Name
                                    + " is "
                                    + Say(m.Type)
                                    + " now and was "
                                    + Say(f.Type)
                                    + ". Give the new one another name"
                            );
                    }
                }
            }
            return r;
        }

        static string Named(ScriptKind kind)
        {
            return kind == ScriptKind.Enum ? "an enum"
                : kind == ScriptKind.Struct ? "a struct"
                : "a class";
        }

        static void Breaks(
            List<string> r,
            ScriptApi old,
            ScriptApi now,
            List<ScriptMember> before,
            List<ScriptMember> after,
            string of
        )
        {
            foreach (ScriptMember was in before)
            {
                ScriptMember m = after.FirstOrDefault(x => x.Name == was.Name);
                string name = of + was.Name;
                if (m == null)
                    r.Add(name + " is gone. Scripts that are out use it: keep it, also when it does nothing any more");
                else if ((m.Use == ScriptUse.Call) != (was.Use == ScriptUse.Call))
                    r.Add(
                        name
                            + (
                                m.Use == ScriptUse.Call
                                    ? " is a method now and was a property"
                                    : " is a property now and was a method"
                            )
                            + ". Give the new one another name, and keep the old one"
                    );
                else if (m.Use != ScriptUse.Call)
                {
                    if (was.Use != ScriptUse.Set && m.Use == ScriptUse.Set)
                        r.Add(name + " cannot be read any more. Scripts that are out do so");
                    if (was.Use != ScriptUse.Get && m.Use == ScriptUse.Get)
                        r.Add(name + " cannot be set any more. Scripts that are out do so");
                    if (!IsSame(old, was.Type, now, m.Type, false))
                        r.Add(name + " is " + Say(m.Type) + " now and was " + Say(was.Type) + ". " + Another(was.Name));
                }
                else
                {
                    string why = Arguments(old, was, now, m);
                    if (why != null)
                        r.Add(
                            name
                                + Signature(m)
                                + " "
                                + why
                                + ", and was "
                                + name
                                + Signature(was)
                                + ". "
                                + Another(was.Name)
                        );
                    else if (was.IsLater != m.IsLater)
                        r.Add(
                            name
                                + (
                                    m.IsLater
                                        ? " answers later now, and scripts that are out do not wait for it"
                                        : " answers at once now, and was a Task"
                                )
                                + ". "
                                + Another(was.Name)
                        );
                    else if (was.Type != null && (m.Type == null || !IsSame(old, was.Type, now, m.Type, false)))
                        r.Add(
                            name + " gives " + Say(m.Type) + " now and gave " + Say(was.Type) + ". " + Another(was.Name)
                        );
                }
            }
        }

        static string Another(string name)
        {
            return "Give the new one another name, such as "
                + char.ToUpperInvariant(name[0])
                + name.Substring(1)
                + "2, and keep the old one";
        }

        // Why a call that was right is not, or null.
        static string Arguments(ScriptApi old, ScriptMember was, ScriptApi now, ScriptMember m)
        {
            List<ScriptArgument> a = was.Arguments,
                b = m.Arguments;
            if (b.Count < a.Count)
                return "takes fewer arguments now, and what scripts give beside them is lost";
            for (int i = 0; i < a.Count; i++)
            {
                if (!IsSame(old, a[i].Type, now, b[i].Type, true))
                    return "takes something else for " + b[i].Name;
                if (a[i].CanLeaveOut && !b[i].CanLeaveOut)
                    return "needs " + b[i].Name + " now";
                // Both are numbers, and nobody but the names can tell.
                if (a[i].Name != b[i].Name && a.Any(x => x.Name == b[i].Name))
                    return "has " + b[i].Name + " in another place now, and nothing says so when a script runs";
            }
            ScriptArgument more = b.Skip(a.Count).FirstOrDefault(x => !x.CanLeaveOut);
            return more == null ? null : "needs " + more.Name + " now";
        }

        // As scripts see it: 42 fits where 1.5 does, and not the other way.
        static bool IsSame(ScriptApi old, TypeUse a, ScriptApi now, TypeUse b, bool isArgument)
        {
            if (a.IsOption && isArgument && !b.IsOption)
                return false;
            // One that takes null takes all that it took before.
            if (b.IsOption && !a.IsOption)
                return isArgument && IsSame(old, a, now, b.Of, true);
            if (a.IsNamed || b.IsNamed)
                return a.IsNamed && b.IsNamed && a.Word == b.Word;
            if (a.Of != null || b.Of != null)
                return a.Word == b.Word && IsSame(old, a.Of, now, b.Of, isArgument);
            string x = Kind(a.Word),
                y = Kind(b.Word);
            return x == y || isArgument && x == "integer" && y == "number";
        }

        static string Kind(string word)
        {
            return word == "f32" || word == "f64" ? "number"
                : word == "bool" || word == "string" || word == "bytes" ? word
                : "integer";
        }

        /// <summary>A type in words for a person.</summary>
        static string Say(TypeUse t)
        {
            return t == null ? "nothing"
                : t.IsNamed ? t.Word
                : t.IsOption ? Say(t.Of) + " or null"
                : t.IsList ? "a list of " + Say(t.Of)
                : t.Word == "string" ? "a text"
                : t.Word == "bool" ? "true or false"
                : t.Word == "bytes" ? "bytes"
                : Kind(t.Word) == "number" ? "a number"
                : "a whole number";
        }

        static string Signature(ScriptMember m)
        {
            return "(" + string.Join(", ", m.Arguments.Select(a => a.Name + (a.CanLeaveOut ? "?" : ""))) + ")";
        }

        // The structs that scripts give the game, and those that they get.
        static HashSet<string> Given(ScriptApi api)
        {
            return Reached(api, m =>
                m.Use == ScriptUse.Call ? m.Arguments.Select(a => a.Type)
                : m.Use == ScriptUse.Get ? new TypeUse[0]
                : new[] { m.Type }
            );
        }

        static HashSet<string> Got(ScriptApi api)
        {
            return Reached(api, m => m.Use == ScriptUse.Set || m.Type == null ? new TypeUse[0] : new[] { m.Type });
        }

        static HashSet<string> Reached(ScriptApi api, Func<ScriptMember, IEnumerable<TypeUse>> of)
        {
            var r = new HashSet<string>();
            var open = new Queue<TypeUse>(
                api.Members.Concat(api.Types.Where(t => t.Kind == ScriptKind.Object).SelectMany(t => t.Members))
                    .SelectMany(of)
            );
            while (open.Count > 0)
            {
                TypeUse t = open.Dequeue();
                while (t.Of != null)
                    t = t.Of;
                if (t.IsNamed && r.Add(t.Word))
                    foreach (
                        ScriptMember f in api
                            .Types.Where(x => x.Name == t.Word && x.Kind == ScriptKind.Struct)
                            .SelectMany(x => x.Members)
                    )
                        open.Enqueue(f.Type);
            }
            return r;
        }

        /// <summary>Where [Since] and what an app left say two things, a line for each.</summary>
        public static List<string> Quarrels(ScriptApi now, List<AppApi> apps, string version)
        {
            var r = new List<string>();
            if (now == null)
                return r;
            // has: null when the app has not even the type around it.
            Action<string, string, Func<ScriptApi, bool?>> look = (name, since, has) =>
            {
                if (since == null)
                    return;
                if (Compare(since, version) > 0)
                    r.Add(
                        name
                            + " has [Since(\""
                            + since
                            + "\")] in C#, and this app is "
                            + version
                            + ". Raise the version in Project Settings > Player"
                    );
                foreach (AppApi a in apps)
                    if (a.Api != null && has(a.Api) is bool isThere && isThere != Compare(since, a.Version) <= 0)
                    {
                        r.Add(
                            name
                                + " has [Since(\""
                                + since
                                + "\")] in C#, and app "
                                + a.Version
                                + (isThere ? " has it already" : " does not have it")
                                + ". What that app left counts. Change the number in C#, or take it away"
                        );
                        return;
                    }
            };
            look(now.Name, now.Since, a => true);
            foreach (ScriptMember m in now.Members)
                look(now.Name + "." + m.Name, m.Since, a => a.Members.Any(x => x.Name == m.Name));
            foreach (ScriptType t in now.Types)
            foreach (ScriptMember m in t.Members)
                look(t.Name + "." + m.Name, m.Since, a =>
                    a.Types.FirstOrDefault(x => x.Name == t.Name)?.Members.Any(x => x.Name == m.Name)
                );
            return r;
        }
    }
}
