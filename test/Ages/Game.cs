// A game at two ages: with NEWER it is the app of today, and without it one that players have had for a year. Each plugin is one file for both.
#nullable enable
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using PocketWasm;

namespace Ages
{
    [Guest("game")]
    public sealed partial class Game
    {
        [GuestHidden]
        public readonly List<string> Said = new List<string>();

        [GuestHidden]
        public TaskCompletionSource<int>? Thrown;

        readonly Hero ada = new Hero();

        public int Gold { get; private set; } = 100;

        public void Log(string text)
        {
            Said.Add(text);
        }

        public Hero Find(string name) => ada;

        public Offer[] Offers() =>
            new[]
            {
                new Offer { Name = "sword", Price = 30 },
            };

#if NEWER
        /// <summary>A gift for the player.</summary>
        public void Gift(int count)
        {
            Gold += count;
        }

        // A class that the old app has not, with the name of what gives it.
        public Boss Boss() => new Boss();

        // An old function whose answer needed one field more: a new function with a struct of its own.
        public PictureOffer[] OffersWithPictures() =>
            new[]
            {
                new PictureOffer
                {
                    Name = "sword",
                    Price = 30,
                    Picture = "sword.png",
                    Mood = Mood.Happy,
                },
            };

        [GuestCanFail]
        public string Sell(string name)
        {
            return name == "sword" ? "sold" : throw new InvalidOperationException("nobody wants a " + name);
        }

        public Task<int> Dice(string text) => (Thrown = new TaskCompletionSource<int>()).Task;

        // Nobody asks for it, for has-night is a function too.
        public int Night() => 1;

        public bool HasNight { get; set; }
#endif
    }

    [Guest]
    public sealed partial class Hero
    {
        public string Name => "Ada";

#if NEWER
        public int Fly(int high) => high * 2;
#endif
    }

    [Guest]
    public partial struct Offer
    {
        public string Name;
        public int Price;
    }

#if NEWER
    [Guest]
    public sealed partial class Boss
    {
        int hp = 50;

        public string Name => "Grr";

        public int Hit(int points) => hp -= points;
    }

    public enum Mood
    {
        Sad,
        Happy,
    }

    [Guest]
    public partial struct PictureOffer
    {
        public string Name;
        public int Price;
        public string Picture;
        public Mood Mood;
    }
#endif
}
