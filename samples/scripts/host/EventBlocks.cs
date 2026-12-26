// Version 2 of what a game offers to events: tools/scripts/docs/building-blocks.md says why each is there. Every group is an interface of its own. A game implements those that it wants, and has() says no to the rest.
using System;
using System.Collections.Generic;

#if UNITY_5_3_OR_NEWER
// Without these lines a WebGL build does not check arrays. The attribute is in Runtime/Checks.cs of the package, src/WasmCore/Checks.cs here: copy that file too, once.
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, true)]
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, true)]
#endif

namespace EventSample
{
    /// <summary>One part of a view, with the names of game.d.ts. The host has checked it.</summary>
    [Serializable]
    public sealed class Part
    {
        public string kind = "",
            id = "",
            @in = "",
            text = "",
            picture = "",
            style = "",
            move = "";
        public double value,
            share;

        /// <summary>What stands in it, in the order in which to draw it.</summary>
        [NonSerialized]
        public List<Part> Parts;

        [NonSerialized]
        internal double SetAt,
            First;

        [NonSerialized]
        internal int Depth;
    }

    [Serializable]
    public sealed class PartList
    {
        public Part[] list = new Part[0];
    }

    [Serializable]
    public sealed class Happening
    {
        public string name = "",
            text = "";
        public double value;
    }

    [Serializable]
    public sealed class Facts
    {
        public string language = "",
            country = "",
            platform = "other",
            app = "";
        public int days;
    }

    [Serializable]
    public sealed class Fact
    {
        public string name = "",
            text = "";
        public double number;
    }

    [Serializable]
    public sealed class FactList
    {
        public Fact[] list = new Fact[0];
    }

    public interface IEventViews
    {
        /// <summary>Draws the window of the event: a column with all parts in it. It comes at most once in a frame, whole, also when one text changed. Null: the window is gone.
        /// used: the id of a button that was touched; of a field with what is in it now; of tabs with the place of the one that was opened; and "close" when the player closes the window. The game always draws a button for that.</summary>
        void ShowView(Part view, Action<string, string> used);
    }

    public interface IEventHappenings
    {
        /// <summary>The names that the game gives to <see cref="EventHost.Tell"/>.</summary>
        string[] Happenings { get; }
    }

    public interface IEventFacts
    {
        Facts Facts { get; }

        /// <summary>A text that stays the same for this player, such as the number of the account, so that the groups are the same on each phone. It does not go to the script. Null: the host draws one for this phone.</summary>
        string Player { get; }
    }

    public interface IEventScreens
    {
        /// <summary>Goes to a place in the game. False: there is none, or not now.</summary>
        bool OpenScreen(string name, string data);
    }

    public interface IEventStatistics
    {
        void Track(string eventName, int version, string name, Fact[] facts);
    }

    public sealed partial class EventHost
    {
        /// <summary>What hostVersion() says: the highest @since of game.d.ts. Count it up when you add functions.</summary>
        public const int Host = 2;

        static readonly string[] kinds =
        {
            "column",
            "row",
            "scroll",
            "tabs",
            "text",
            "picture",
            "button",
            "bar",
            "field",
            "clock",
        };

        // The parts of the view in their order. The game gets a tree of them.
        List<Part> view;
        bool isNew;
        int changes,
            tellings,
            touches,
            tracked;
        double passed;

        void AddBlocks(Dictionary<string, Func<object[], object>> all)
        {
            all["has"] = a => Has(all, (string)a[0]);
            all["hostVersion"] = a => Host;
            if (game is IEventViews)
            {
                all["showView"] = a => Change(new List<Part>(), Read<PartList>(a[0]).list);
                all["changeView"] = a =>
                    Change(
                        view ?? throw new InvalidOperationException("there is no view to change"),
                        Read<PartList>(a[0]).list
                    );
                all["hideView"] = a =>
                {
                    isNew |= view != null;
                    view = null;
                    return null;
                };
            }
            if (game is IEventFacts facts)
                all["facts"] = a => game.Write(facts.Facts);
            all["group"] = a => Group(Name((string)a[0]), (double)a[1]);
            if (game is IEventScreens screens)
                all["openScreen"] = a => screens.OpenScreen(Name((string)a[0]), Text(a[1]));
            if (game is IEventStatistics statistics)
                all["track"] = a =>
                {
                    string what = Name((string)a[0]);
                    Fact[] list = Read<FactList>(a[1]).list;
                    if (list == null || list.Length > rules.FactsAtOnce)
                        throw new ArgumentException(rules.FactsAtOnce + " facts at most");
                    foreach (Fact one in list)
                        if (Name(one?.name) != null && one.text?.Length > rules.LettersInFact)
                            throw new ArgumentException("a fact has " + rules.LettersInFact + " letters at most");
                    if (tracked++ < rules.TracksInMinute)
                        statistics.Track(name, Version, what, list);
                    return null;
                };
        }

        bool Has(Dictionary<string, Func<object[], object>> all, string what)
        {
            int point = what.IndexOf('.');
            if (point < 0)
                return all.ContainsKey(what);
            string of = what.Substring(0, point),
                one = what.Substring(point + 1);
            return of == "showView"
                ? all.ContainsKey(of) && Array.IndexOf(kinds, one) >= 0
                : of == "happened"
                    && game is IEventHappenings happenings
                    && Array.IndexOf(happenings.Happenings, one) >= 0;
        }

        // All changes or none: a wrong one leaves the view as it was.
        object Change(List<Part> old, Part[] parts)
        {
            if (parts == null || changes++ >= rules.ViewChangesInFrame)
                throw new InvalidOperationException(
                    "an event changes its view " + rules.ViewChangesInFrame + " times in a frame at most"
                );
            var next = new List<Part>(old);
            foreach (Part one in parts)
            {
                if (one == null)
                    throw new ArgumentException("a part is null");
                one.SetAt = passed;
                one.First = one.value;
                int place = Place(next, one.id);
                if (one.kind == "gone")
                {
                    if (place >= 0)
                        Remove(next, one.id);
                }
                else if (place < 0)
                    next.Add(one);
                else
                {
                    if (string.IsNullOrEmpty(one.@in))
                        one.@in = next[place].@in;
                    next[place] = one;
                }
                // Before the next one is looked for: a script chooses how many there are.
                if (next.Count > rules.ViewParts)
                    throw new ArgumentException("a view has " + rules.ViewParts + " parts at most");
            }
            Check(next);
            view = next;
            isNew = true;
            return null;
        }

        static int Place(List<Part> all, string id)
        {
            int i = string.IsNullOrEmpty(id) ? -1 : all.Count - 1;
            while (i >= 0 && all[i].id != id)
                i--;
            return i;
        }

        static void Remove(List<Part> all, string id)
        {
            // A list and no HashSet: that class alone brings 10 KB into a game that has no other one.
            var gone = new List<string> { id };
            // What stands in a part comes behind it.
            for (int i = 0; i < all.Count; i++)
            {
                Part one = all[i];
                if (!gone.Contains(one.id ?? "") && !gone.Contains(one.@in ?? ""))
                    continue;
                if (!string.IsNullOrEmpty(one.id))
                    gone.Add(one.id);
                all.RemoveAt(i--);
            }
        }

        void Check(List<Part> all)
        {
            var known = new Dictionary<string, Part>();
            int size = 0;
            foreach (Part one in all)
            {
                if (Array.IndexOf(kinds, one.kind) < 0)
                    throw new ArgumentException("this game has no part of the kind " + one.kind);
                Part home = null;
                if (!string.IsNullOrEmpty(one.@in) && !known.TryGetValue(one.@in, out home))
                    throw new ArgumentException("no part before this one has the id " + one.@in);
                if (home != null && Array.IndexOf(kinds, home.kind) > 3)
                    throw new ArgumentException("nothing can stand in a " + home.kind);
                one.Depth = home == null ? 1 : home.Depth + 1;
                if (one.Depth > rules.ViewDepth)
                    throw new ArgumentException("the parts stand more than " + rules.ViewDepth + " deep");
                if (string.IsNullOrEmpty(one.id))
                {
                    if (one.kind == "button" || one.kind == "field")
                        throw new ArgumentException("a " + one.kind + " needs an id");
                }
                else if (Name(one.id) == "close" || known.ContainsKey(one.id))
                    throw new ArgumentException("another id than " + one.id + ", please: it is taken");
                else
                    known[one.id] = one;
                Text(one.text);
                if (one.kind == "field" && one.text?.Length > rules.LettersInField)
                    throw new ArgumentException("a field has " + rules.LettersInField + " letters at most");
                size += (one.text ?? "").Length;
                if (!string.IsNullOrEmpty(one.picture) && !Has(one.picture))
                    throw new ArgumentException("load the picture first: " + one.picture);
            }
            if (size > rules.LettersInView)
                throw new ArgumentException("a view has " + rules.LettersInView + " letters at most");
        }

        // Once in a frame, when the script has done all that it wants.
        void Redraw()
        {
            if (!isNew)
                return;
            isNew = false;
            var views = (IEventViews)game;
            if (view == null)
            {
                views.ShowView(null, null);
                return;
            }
            var root = new Part { kind = "column", Parts = new List<Part>() };
            var homes = new Dictionary<string, Part>();
            foreach (Part one in view)
            {
                one.Parts = new List<Part>();
                if (!string.IsNullOrEmpty(one.id))
                    homes[one.id] = one;
                if (one.kind == "clock")
                    one.value = Seconds(one.First - (passed - one.SetAt) / 1000);
                else if (one.kind == "bar")
                    one.value = one.value > 0 ? Math.Min(one.value, 1) : 0;
                one.share = one.share > 0 ? Math.Min(one.share, 100) : 1;
                (string.IsNullOrEmpty(one.@in) ? root : homes[one.@in]).Parts.Add(one);
            }
            views.ShowView(root, Used);
        }

        void Used(string id, string text)
        {
            if (view == null || script == null)
                return;
            text = text ?? "";
            if (id == "close")
            {
                view = null;
                isNew = true;
            }
            else
            {
                // One that the script took away in this frame, while the player still saw it.
                int at = Place(view, id);
                if (at < 0)
                    return;
                Part one = view[at];
                if (one.kind == "field")
                    one.text = text =
                        text.Length > rules.LettersInField ? text.Substring(0, rules.LettersInField) : text;
                if (one.kind == "tabs" && int.TryParse(text, out int place))
                {
                    one.value = place;
                    isNew = true;
                }
            }
            // A finger can be faster than a script. That the window is closed is always said.
            if (id == "close" || touches < rules.TouchesWaiting)
                Call("used", () => touches--, ref touches, id, text);
        }

        /// <summary>Says what happened in the game, such as a level that was won. The script hears it in the next frame, if it wants to. name: one of <see cref="IEventHappenings.Happenings"/>.</summary>
        public void Tell(string name, double value = 0, string text = "")
        {
            if (!(game is IEventHappenings happenings) || Array.IndexOf(happenings.Happenings, name) < 0)
                throw new ArgumentException("Happenings has no " + name + ", so no event can ask for it");
            if (script == null || tellings >= rules.HappeningsWaiting)
                return;
            Call(
                "happened",
                () => tellings--,
                ref tellings,
                game.Write(
                    new Happening
                    {
                        name = name,
                        value = value,
                        text = text,
                    }
                )
            );
        }

        void Call(string function, Action then, ref int count, params object[] arguments)
        {
            if (!script.Has(function))
                return;
            count++;
            answers.Enqueue(
                new Answer
                {
                    Function = function,
                    Value = arguments,
                    Then = then,
                }
            );
        }

        // The same test always gives the same group, and two tests mix the players anew.
        object Group(string test, double groups)
        {
            if (!(groups >= 1 && groups <= 100 && groups == Math.Floor(groups)))
                throw new ArgumentException("1 to 100 groups");
            string player = (game as IEventFacts)?.Player;
            if (string.IsNullOrEmpty(player))
            {
                // No event has a name with a dot.
                player = game.Load("host.player");
                if (player == null)
                    game.Save("host.player", player = Guid.NewGuid().ToString("N"));
            }
            uint mixed = 2166136261;
            foreach (char c in test + "/" + player)
                mixed = unchecked((mixed ^ c) * 16777619);
            mixed ^= mixed >> 15;
            mixed = unchecked(mixed * 2246822519);
            mixed ^= mixed >> 13;
            return (int)(mixed % (uint)groups);
        }
    }
}
