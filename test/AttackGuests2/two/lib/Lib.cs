// Classes for guests in an assembly of their own, as an asmdef of Unity makes one.
using System.Collections.Generic;
using PocketWasm;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("two")]

namespace Lib
{
    // Nothing here gives one to a guest. The game does.
    [Guest]
    public partial struct Cell
    {
        public int X;
        public string Name;
        public Unit Who;
    }

    public enum Side
    {
        Left,
        Right,
    }

    [Guest]
    public partial class Unit
    {
        public int Hp = 5;
        public Side Side;
        public List<string> Tags = new List<string> { "a" };

        public Unit Twin()
        {
            return new Elite();
        }

        public virtual int Power()
        {
            return 1;
        }
    }

    [Guest]
    public partial class Elite : Unit
    {
        public int Extra = 9;

        public override int Power()
        {
            return 2;
        }
    }

    [Guest("lib")]
    public partial class Root
    {
        public Unit Get()
        {
            return new Unit();
        }

        public List<string> All()
        {
            return new List<string>();
        }
    }
}
