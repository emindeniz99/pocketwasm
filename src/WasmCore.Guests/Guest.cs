#if WASM_GUESTS
using System;

namespace WasmCore
{
    /// <summary>
    /// Guests may use this type: compiled plugins and scripts. A source generator writes the code for it, so the type has to be partial.
    /// <para>On a class with a name it is what guests begin with, such as "game". On a class without one: an object of it stays in C#, and a guest gets a number for it. On a struct: it is copied, with its public fields.</para>
    /// <para>On a member it gives another name, as scripts write it.</para>
    /// </summary>
    [AttributeUsage(
        AttributeTargets.Class
            | AttributeTargets.Struct
            | AttributeTargets.Method
            | AttributeTargets.Property
            | AttributeTargets.Field,
        Inherited = false
    )]
    public sealed class GuestAttribute : Attribute
    {
        public GuestAttribute(string name = null) { }
    }

    /// <summary>A public member that no guest sees.</summary>
    [AttributeUsage(AttributeTargets.Method | AttributeTargets.Property | AttributeTargets.Field)]
    public sealed class GuestHiddenAttribute : Attribute { }

    /// <summary>An exception of this method is an answer for compiled guests: the function gives a result with the message in place of the value. Without it the exception passes through the module and reaches the game. Scripts get an error either way.</summary>
    [AttributeUsage(AttributeTargets.Method)]
    public sealed class GuestCanFailAttribute : Attribute { }

    /// <summary>
    /// The functions that a compiled plugin offers to the game. The class is partial, and so is each of its methods: <c>public partial string Greet(string name);</c>. A source generator writes them, and a constructor that takes the plugin.
    /// <para>With <see cref="GuestCanFailAttribute"/> a method throws a <see cref="GuestFailed"/> when the plugin gives an error.</para>
    /// </summary>
    [AttributeUsage(AttributeTargets.Class)]
    public sealed class GuestExportsAttribute : Attribute
    {
        /// <param name="name">Such as "shop" for the interface guest:shop/shop, or the whole name of an interface that somebody else wrote: "aprv:verifier/verify@0.2.0". Empty for functions that stand in the world itself and in no interface.</param>
        public GuestExportsAttribute(string name) { }
    }

    /// <summary>A plugin gave an error in place of a value. The plugin goes on, and the message is its own.</summary>
    public sealed class GuestFailed : Exception
    {
        public GuestFailed(string message)
            : base(message) { }
    }
}

// Only generated code uses what is in here.
namespace WasmCore.Generated
{
    /// <summary>The place of an enum's value among its names.</summary>
    public static class GuestEnum
    {
        /// <summary>Which of an enum's values this is.</summary>
        public static int Place(int[] values, int v)
        {
            int i = Array.IndexOf(values, v);
            return i >= 0
                ? i
                : throw new InvalidOperationException("an enum for a guest has the value " + v + ", which has no name");
        }

        /// <summary>The number of an enum's value, when they count from 0.</summary>
        public static int Case(int v, int count)
        {
            if ((uint)v >= (uint)count)
                throw new InvalidOperationException("an enum for a guest has the value " + v + ", which has no name");
            return v;
        }
    }

#if !WASM_NO_GUEST_SCRIPTS
    /// <summary>What the generator writes for a class with [Guest].</summary>
    public interface IGuest
    {
        GuestType Type { get; }

        /// <summary>A script uses a member: its arguments are in the values, and what it gives goes there.</summary>
        void Call(int member, Packed p);
    }

    /// <summary>What a script engine has to know of a type: a line for each member.</summary>
    public sealed class GuestType
    {
        /// <summary>The name for scripts of a class that they begin with, or null.</summary>
        public readonly string Root;

        /// <summary>"c Hero", or "r Offer" for one that is copied, and a line for each member: g reads, s sets, m is a method, a one whose answer comes later, f a field.</summary>
        public readonly string Text;

        /// <summary>The class above it that guests know too, or null.</summary>
        public readonly GuestType Base;

        /// <summary>A sum of the name and the text, made by the generator.</summary>
        public readonly int Sum;

        // The types that its members use, and the classes below it. A function, because two types can use each other.
        readonly Func<GuestType[]> uses;

        public GuestType(string root, string text, int sum, GuestType above, Func<GuestType[]> uses)
        {
            Root = root;
            Text = text;
            Sum = sum;
            Base = above;
            this.uses = uses;
        }

        public GuestType[] Uses()
        {
            return uses();
        }
    }
#endif
}
#endif
