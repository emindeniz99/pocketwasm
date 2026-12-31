// Windows of their own for events, made of parts: group 2 of tools/scripts/docs/building-blocks.md. A game that wants none leaves this file away.
using System;
using System.Collections.Generic;

#nullable disable
#if UNITY_5_3_OR_NEWER
// Without these lines a WebGL build does not check arrays. The attribute is in Runtime/Checks.cs of the package, src/PocketWasm/Checks.cs here: copy that file too, once.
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

    public interface IEventViews
    {
        /// <summary>Draws the window of an event: a column with all parts in it. It comes at most once in a frame, whole, also when one text changed. Null: the window of this event is gone, and that of another one stays.
        /// eventName: whose it is, for a game with several events at a time.
        /// used: the id of a button that was touched; of a field with what is in it now; of tabs with the place of the one that was opened; and "close" when the player closes the window. The game always draws a button for that, in a place that no part can push off the screen.</summary>
        void ShowView(string eventName, Part view, Action<string, string> used);
    }

    public sealed partial class EventHost
    {
        // The parts of the view in their order. The game gets a tree of them.
        List<Part> view;
        string[] holds,
            shows;

        // isDrawn: the game shows a window. isClosed: the player closed that one, also when the script has another one already.
        bool isNew,
            isDrawn,
            isClosed;

        // Counts what the script changed: a touch belongs to the view that the player saw.
        int edition;

        partial void AddViews(Dictionary<string, Func<object[], object>> all)
        {
            if (!(game is IEventViews))
                return;
            holds = rules.Holds.Split(' ');
            shows = rules.Shows.Split(' ');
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

        partial void HasPart(string kind, ref bool isThere)
        {
            isThere = holds != null && (kind == "gone" || IsKind(kind));
        }

        bool IsKind(string kind)
        {
            return Array.IndexOf(holds, kind) >= 0 || Array.IndexOf(shows, kind) >= 0;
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
        partial void Redraw()
        {
            if (isDrawn && (isClosed || view == null))
            {
                isDrawn = false;
                player.View = null;
                ((IEventViews)game).ShowView(name, null, null);
            }
            isClosed = false;
            if (view == null)
                isNew = false;
            // A new window waits until the player had some peace. Changes of one that is open do not.
            if (!isNew || !isDrawn && (IsResting || IsBusy))
                return;
            isNew = false;
            isDrawn = true;
            player.View = this;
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

        partial void ClearView()
        {
            // Also one that the script or the player closed in this frame.
            if (isDrawn)
            {
                player.View = null;
                ((IEventViews)game).ShowView(name, null, null);
            }
            view = null;
            isNew = isDrawn = false;
        }
    }
}
