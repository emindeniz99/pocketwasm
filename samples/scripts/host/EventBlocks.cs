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

        /// <summary>The coins that a button costs, or 0. Draw them on it, with your own coin: a touch on it is all that the player is asked.</summary>
        public double price;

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
        /// <summary>Draws the window of an event: a column with all parts in it. It comes at most once in a frame, whole, also when one text changed. Null: the window of this event is gone, and that of another one stays.
        /// eventName: whose it is, for a game with several events at a time.
        /// used: the id of a button that was touched; of a field with what is in it now; of tabs with the place of the one that was opened; and "close" when the player closes the window. The game always draws a button for that, in a place that no part can push off the screen.</summary>
        void ShowView(string eventName, Part view, Action<string, string> used);
    }

    public interface IEventHappenings
    {
        /// <summary>The names that the game gives to <see cref="EventHost.Tell"/>.</summary>
        string[] Happenings { get; }
    }

    public interface IEventFacts
    {
        Facts Facts { get; }

        /// <summary>A text that stays the same for this player, such as the number of the account, so that the groups are the same on each phone. It does not go to the script. Null: the host draws one for this phone.
        /// The first one that the host gets, or draws, is saved and stays, so nobody changes the group when the account comes later.</summary>
        string Player { get; }

        /// <summary>16 letters or more that only the team knows, the same in each version of the game. Without it a script could try numbers of accounts until the groups fit. Null when <see cref="Player"/> is null.</summary>
        string Secret { get; }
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
        public const int Host = 3;

        // The parts of the view in their order. The game gets a tree of them.
        List<Part> view;

        // isDrawn: the game shows a window. isClosed: the player closed that one, also when the script has another one already.
        bool isNew,
            isDrawn,
            isClosed,
            isPressed;

        // Counts what the script changed: a touch belongs to the view that the player saw.
        int edition,
            changes,
            tellings,
            touches,
            tracked,
            screens;
        double passed;

        // What happens a few times in a day, whatever starts anew.
        sealed class Count
        {
            public string Key;

            /// <summary>For all events of the game together, and not for each.</summary>
            public bool IsShared;
            public double Day = -1;
            public int Of;
        }

        readonly Count counted = new Count { Key = "/tracked" },
            shown = new Count { Key = "/ads", IsShared = true };
        string[] holds,
            shows;

        void AddBlocks(Dictionary<string, Func<object[], object>> all)
        {
            holds = rules.Holds.Split(' ');
            shows = rules.Shows.Split(' ');
            all["has"] = a => Has(all, (string)a[0]);
            all["hostVersion"] = a => Host;
            if (game is IEventViews)
            {
                all["showView"] = a => Change(new List<Part>(), Read<PartList>(a[0]).list, false);
                all["changeView"] = a =>
                    Change(
                        view ?? throw new InvalidOperationException("there is no view to change"),
                        Read<PartList>(a[0]).list,
                        true
                    );
                all["hideView"] = a =>
                {
                    isNew |= view != null;
                    view = null;
                    edition++;
                    return null;
                };
            }
            if (game is IEventFacts facts)
            {
                if (!string.IsNullOrEmpty(facts.Player) && !IsSecret(facts.Secret))
                    throw new ArgumentException("IEventFacts.Secret needs 16 letters or more when there is a Player");
                all["facts"] = a => game.Write(facts.Facts);
            }
            all["group"] = a => Group((string)a[0], (int)(double)a[1]);
            if (game is IEventScreens screens)
                all["openScreen"] = a =>
                    !IsResting
                    && this.screens++ < rules.ScreensInMinute
                    && screens.OpenScreen((string)a[0], (string)a[1]);
            if (game is IEventStatistics statistics)
                all["track"] = a =>
                {
                    Fact[] list = Read<FactList>(a[1]).list;
                    if (list == null || list.Length > rules.FactsAtOnce)
                        throw new ArgumentException(rules.FactsAtOnce + " facts at most");
                    foreach (Fact one in list)
                    {
                        Name(one?.name);
                        // A name too, and no sentence: what a player wrote has no place in statistics.
                        if (!string.IsNullOrEmpty(one.text))
                            Name(one.text);
                    }
                    if (tracked++ < rules.TracksInMinute && IsCounted(counted, rules.TracksInDay, 10))
                        statistics.Track(name, Version, (string)a[0], list);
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
                ? all.ContainsKey(of) && (one == "gone" || IsKind(one))
                : of == "happened"
                    && game is IEventHappenings happenings
                    && Array.IndexOf(happenings.Happenings, one) >= 0;
        }

        bool IsKind(string kind)
        {
            return Array.IndexOf(holds, kind) >= 0 || Array.IndexOf(shows, kind) >= 0;
        }

        // ahead: so many are saved at a time, because each save waits for the disk.
        bool IsCounted(Count one, int most, int ahead)
        {
            double day = Today();
            // No event has the name _. Another one may have counted meanwhile, so it is read each time.
            string key = (one.IsShared ? "_" : name) + one.Key;
            if (one.Day != day || one.IsShared)
            {
                one.Day = day;
                string[] old = (game.Load(key) ?? "").Split(' ');
                one.Of = old[0] == day + "" && old.Length > 1 && int.TryParse(old[1], out int n) ? n : 0;
            }
            if (one.Of >= most)
                return false;
            if (one.Of++ % ahead == 0)
                game.Save(key, day + " " + (one.Of + ahead - 1));
            return true;
        }

        // All changes or none: a wrong one leaves the view as it was.
        object Change(List<Part> old, Part[] parts, bool isChange)
        {
            if (parts == null || changes++ >= rules.ViewChangesInFrame)
                throw new InvalidOperationException(
                    "an event changes its view " + rules.ViewChangesInFrame + " times in a frame at most"
                );
            var next = new List<Part>(old);
            var said = new List<string>();
            foreach (Part one in parts)
            {
                if (one == null)
                    throw new ArgumentException("a part is null");
                if (one.kind != "gone")
                {
                    Look(one);
                    if (!string.IsNullOrEmpty(one.id) && said.Contains(one.id))
                        throw new ArgumentException(Taken(one.id));
                    said.Add(one.id);
                }
                one.SetAt = passed;
                one.First = one.value;
                int place = Place(next, one.id);
                if (one.kind == "gone")
                {
                    if (!isChange)
                        throw new ArgumentException("this game has no part of the kind gone");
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
            edition++;
            return null;
        }

        static string Taken(string id)
        {
            return "another id than " + id + ", please: it is taken";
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

        // What can be wrong with a part alone.
        void Look(Part one)
        {
            if (!IsKind(one.kind))
                throw new ArgumentException("this game has no part of the kind " + one.kind);
            if (string.IsNullOrEmpty(one.id))
            {
                if (one.kind == "button" || one.kind == "field")
                    throw new ArgumentException("a " + one.kind + " needs an id");
            }
            else if (Name(one.id) == "close")
                throw new ArgumentException(Taken(one.id));
            Text(one.text);
            if (one.kind == "field" && one.text?.Length > rules.LettersInField)
                throw new ArgumentException("a field has " + rules.LettersInField + " letters at most");
            if (Price(one.price, false) > 0 && one.kind != "button")
                throw new ArgumentException("only a button has a price");
            if (!string.IsNullOrEmpty(one.picture) && !Has(one.picture))
                throw new ArgumentException("load the picture first: " + one.picture);
        }

        // How they stand in each other.
        void Check(List<Part> all)
        {
            var known = new Dictionary<string, Part>();
            int size = 0;
            foreach (Part one in all)
            {
                Part home = null;
                if (!string.IsNullOrEmpty(one.@in) && !known.TryGetValue(one.@in, out home))
                    throw new ArgumentException("no part before this one has the id " + one.@in);
                if (home != null && Array.IndexOf(holds, home.kind) < 0)
                    throw new ArgumentException("nothing can stand in a " + home.kind);
                one.Depth = home == null ? 1 : home.Depth + 1;
                if (one.Depth > rules.ViewDepth)
                    throw new ArgumentException("the parts stand more than " + rules.ViewDepth + " deep");
                if (!string.IsNullOrEmpty(one.id))
                    known[one.id] = one;
                size += (one.text ?? "").Length;
            }
            if (size > rules.LettersInView)
                throw new ArgumentException("a view has " + rules.LettersInView + " letters at most");
        }

        // Once in a frame, when the script has done all that it wants.
        void Redraw()
        {
            if (isDrawn && (isClosed || view == null))
            {
                isDrawn = false;
                ((IEventViews)game).ShowView(name, null, null);
            }
            isClosed = false;
            if (view == null)
                isNew = false;
            // A new window waits until the player had some peace. Changes of one that is open do not.
            if (!isNew || !isDrawn && IsResting)
                return;
            isNew = false;
            isDrawn = true;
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
            int seen = edition;
            ((IEventViews)game).ShowView(name, root, (id, text) => Used(seen, id, text));
        }

        void Used(int seen, string id, string text)
        {
            if (view == null || script == null || !isDrawn || isClosed)
                return;
            text = text ?? "";
            var answer = new Answer { Function = "used", Then = () => touches-- };
            if (id == "close")
            {
                view = null;
                isClosed = true;
                edition++;
                Rest();
            }
            else
            {
                // One that the script took away in this frame, while the player still saw it.
                int at = Place(view, id);
                if (at < 0)
                    return;
                Part one = view[at];
                if (one.kind == "button")
                {
                    // One touch at a time, and only for the view that the player saw: when the first touch changes it, a second one would press another button.
                    if (isPressed || seen != edition)
                        return;
                    answer.Price = (int)one.price;
                    answer.Then = () =>
                    {
                        touches--;
                        isPressed = false;
                    };
                    answer.Still = () => seen == edition;
                }
                else
                    answer.Still = () => view != null && Place(view, id) >= 0;
                if (one.kind == "field")
                {
                    int most = rules.LettersInField;
                    if (text.Length > most)
                        text = text.Substring(0, char.IsHighSurrogate(text[most - 1]) ? most - 1 : most);
                    // Some fields also tell of a text that the script gave them.
                    if (text == (one.text ?? ""))
                        return;
                    one.text = text;
                }
                if (one.kind == "tabs" && int.TryParse(text, out int place))
                {
                    one.value = place;
                    isNew = true;
                }
                Touch();
            }
            // A finger can be faster than a script. That the window is closed is always said.
            if (id != "close" && touches >= rules.TouchesWaiting)
                return;
            answer.Value = new object[] { id, text };
            if (Call(answer, ref touches))
                isPressed |= answer.Price >= 0;
        }

        /// <summary>Says what happened in the game, such as a level that was won. The script hears it in the next frame, if it wants to. name: one of <see cref="IEventHappenings.Happenings"/>.</summary>
        public void Tell(string name, double value = 0, string text = "")
        {
            if (!(game is IEventHappenings happenings) || Array.IndexOf(happenings.Happenings, name) < 0)
                throw new ArgumentException("Happenings has no " + name + ", so no event can ask for it");
            if (script == null || tellings >= rules.HappeningsWaiting)
                return;
            var what = new Happening
            {
                name = name,
                value = value,
                text = text,
            };
            Call(
                new Answer
                {
                    Function = "happened",
                    Value = new object[] { game.Write(what) },
                    Then = () => tellings--,
                },
                ref tellings
            );
        }

        bool Call(Answer one, ref int count)
        {
            if (!script.Has(one.Function))
                return false;
            count++;
            answers.Enqueue(one);
            return true;
        }

        // The same test always gives the same group, and two tests mix the players anew.
        object Group(string test, int groups)
        {
            // No event has a name with a dot.
            const string key = "host.player";
            var facts = game as IEventFacts;
            string player = game.Load(key);
            if (player == null)
            {
                player = IsSecret(facts?.Secret) ? facts.Player : null;
                if (string.IsNullOrEmpty(player))
                    player = Guid.NewGuid().ToString("N");
                game.Save(key, player);
            }
            return GroupOf(facts?.Secret ?? "", test, player, groups);
        }

        static bool IsSecret(string secret)
        {
            return secret?.Length >= 16;
        }

        /// <summary>The group of a player, from 0, as the script gets it: for a server that wants to know it too.</summary>
        public static int GroupOf(string secret, string test, string player, int groups)
        {
            ulong k0 = 14695981039346656037,
                k1 = 7809847782465536322;
            foreach (char c in secret)
            {
                k0 = unchecked((k0 ^ c) * 1099511628211);
                k1 = unchecked((k1 ^ c) * 1099511628211);
            }
            return (int)(Mix(k0, k1, test + "/" + player) % (uint)groups);
        }

        // SipHash-2-4 over the bytes of a text: small, and nobody finds the key or the text from what comes out.
        internal static ulong Mix(ulong k0, ulong k1, string text)
        {
            ulong a = k0 ^ 0x736f6d6570736575,
                b = k1 ^ 0x646f72616e646f6d,
                c = k0 ^ 0x6c7967656e657261,
                d = k1 ^ 0x7465646279746573,
                next = 0;
            for (int i = 0; i < text.Length; i++)
            {
                next |= (ulong)text[i] << i % 4 * 16;
                if (i % 4 != 3)
                    continue;
                d ^= next;
                Turn(2, ref a, ref b, ref c, ref d);
                a ^= next;
                next = 0;
            }
            next |= (ulong)(text.Length * 2) << 56;
            d ^= next;
            Turn(2, ref a, ref b, ref c, ref d);
            a ^= next;
            c ^= 255;
            Turn(4, ref a, ref b, ref c, ref d);
            return a ^ b ^ c ^ d;
        }

        static void Turn(int times, ref ulong a, ref ulong b, ref ulong c, ref ulong d)
        {
            while (times-- > 0)
                unchecked
                {
                    a += b;
                    b = (b << 13 | b >> 51) ^ a;
                    a = a << 32 | a >> 32;
                    c += d;
                    d = (d << 16 | d >> 48) ^ c;
                    a += d;
                    d = (d << 21 | d >> 43) ^ a;
                    c += b;
                    b = (b << 17 | b >> 47) ^ c;
                    c = c << 32 | c >> 32;
                }
        }
    }
}
