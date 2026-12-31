// What the game gives to its guests. This class exists once, for scripts in JavaScript and Lua and for plugins in Rust.
#nullable enable
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using PocketWasm;

namespace OneGame
{
    public enum Rarity
    {
        Common,
        Rare,
        Epic,
    }

    /// <summary>Something that the shop sells. A struct is copied.</summary>
    [Guest]
    public partial struct Offer
    {
        public string Name;
        public int Price;
        public Rarity Rarity;

        /// <summary>What it is worth to the game. No guest sees this.</summary>
        [GuestHidden]
        public double Margin;
    }

    /// <summary>A hero of the player. The object stays in C#, and guests hold a number for it.</summary>
    [Guest]
    public sealed partial class Hero
    {
        public string Name { get; }
        public int Hp { get; private set; } = 100;

        public Hero(string name)
        {
            Name = name;
        }

        /// <summary>Drinks a potion.</summary>
        /// <returns>The points after it.</returns>
        public int Heal(int points)
        {
            return Hp = Math.Min(100, Hp + points);
        }

        // Not public, so no guest can call it.
        internal void Hurt(int points)
        {
            Hp -= points;
        }
    }

    /// <summary>The game, as guests see it.</summary>
    [Guest("game")]
    public sealed partial class Game
    {
        readonly Hero ada = new Hero("Ada");
        readonly Func<string, string[], Task<int?>> window;

        public Game(Func<string, string[], Task<int?>> window)
        {
            this.window = window;
            ada.Hurt(60);
        }

        /// <summary>What the player owns.</summary>
        public int Gold { get; private set; } = 100;

        /// <summary>A line in the log of the game.</summary>
        public void Log(string text)
        {
            Console.WriteLine("  " + text);
        }

        /// <summary>Takes gold for something.</summary>
        [GuestCanFail]
        public void Pay(int price)
        {
            if (price < 0 || price > Gold)
                throw new InvalidOperationException("not enough gold: " + Gold);
            Gold -= price;
        }

        /// <summary>What the shop has today.</summary>
        public Offer[] Offers()
        {
            return new[]
            {
                new Offer { Name = "sword", Price = 30 },
                new Offer
                {
                    Name = "größter Schild",
                    Price = 55,
                    Rarity = Rarity.Rare,
                },
                new Offer
                {
                    Name = "crown",
                    Price = 500,
                    Rarity = Rarity.Epic,
                },
            };
        }

        /// <summary>The hero with this name, or nothing.</summary>
        public Hero? Find(string name)
        {
            return name == ada.Name ? ada : null;
        }

        /// <summary>Asks the player. Gives the number of the button from 0 on, or nothing when the window was closed.</summary>
        public Task<int?> Ask(string text, string[] buttons)
        {
            return window(text, buttons);
        }
    }
}
