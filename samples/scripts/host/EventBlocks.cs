// What a game tells events and does for them beside windows: groups 3 to 6 of tools/scripts/docs/building-blocks.md. A game that wants none leaves this file away. Every group is an interface of its own. A game implements those that it wants, and has() says no to the rest.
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

        /// <summary>So many minutes the player's clock is ahead of UTC now: 180 in Istanbul. 0 when the game does not know.</summary>
        public int minutesFromUtc;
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
        partial void AddBlocks(Dictionary<string, Func<object[], object>> all)
        {
            if (game is IEventFacts facts)
            {
                if (!string.IsNullOrEmpty(facts.Player) && !IsSecret(facts.Secret))
                    throw new ArgumentException("IEventFacts.Secret needs 16 letters or more when there is a Player");
                all["facts"] = a => game.Write(facts.Facts);
            }
            all["group"] = a => Group((string)a[0], (int)(double)a[1]);
            if (game is IEventScreens screens)
                all["openScreen"] = a =>
                {
                    if (passed >= player.Minute)
                    {
                        player.Minute = passed + 60000;
                        player.Screens = 0;
                    }
                    return !IsResting
                        && player.Screens++ < rules.ScreensInMinute
                        && screens.OpenScreen((string)a[0], (string)a[1]);
                };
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
                    if (tracked++ < rules.TracksInMinute && IsCounted(player.Tracked, rules.TracksInDay, 10))
                        statistics.Track(name, Version, (string)a[0], list);
                    return null;
                };
        }

        partial void HasHappening(string what, ref bool isThere)
        {
            isThere = game is IEventHappenings happenings && Array.IndexOf(happenings.Happenings, what) >= 0;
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
