#nullable disable
#if UNITY_5_3_OR_NEWER
// Without these lines a WebGL build does not check arrays. The attribute is in Runtime/Checks.cs of the package, src/PocketWasm/Checks.cs here: copy that file too, once.
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, true)]
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, true)]
#endif

namespace PocketWasm.Samples
{
    /// <summary>
    /// Finds the places for the parts of a window with the rules of CSS flexbox: 89 KB, yoga.wasm of the npm package yoga-wasm-web, the layout engine of React Native.
    /// It is C++ with embind, and a tool gave its imports and exports one letter each. The letters below are those of version 0.3.3.
    /// </summary>
    sealed class Layout
    {
        public const int Column = 0,
            Row = 2,
            Left = 0,
            Top = 1,
            Right = 2,
            Bottom = 3,
            All = 8;

        readonly Embind yoga = new Embind();

        public Layout(Module module, Limits limits = null)
        {
            var imports = new Imports { MissingFunctionsTrap = true };
            yoga.AddTo(
                imports,
                "a",
                "h=class a=class_function d=class_class_function p=class_constructor m=value_object c=value_object_field l=end v=bigint B=bool A=value n=float e=integer b=view o=string k=wstring C=void"
            );
            imports
                .Add("a", "w", "i:i", c => Emscripten.Grow(c.Memory, (uint)c.Int(0)) ? 1 : 0)
                .Add("a", "x", null, Emscripten.Copy);
            var wasm = new Instance(module, imports, new Store(limits));
            yoga.Table = (Table)wasm.Export("I");
            wasm.Call("E");
        }

        /// <summary>A part of a window. What it gives is its number.</summary>
        public long New()
        {
            return yoga.Call("Node.createDefault");
        }

        /// <summary>One of Yoga's settings with a size, such as Width, MinHeight, FlexGrow or HeightPercent.</summary>
        public void Set(long part, string setting, double size)
        {
            yoga.Call("Node.set" + setting, part, Bits.Of(size));
        }

        /// <summary>One with a choice, such as FlexDirection, AlignItems, JustifyContent or FlexWrap.</summary>
        public void Choose(long part, string setting, int choice)
        {
            yoga.Call("Node.set" + setting, part, choice);
        }

        /// <summary>One for an edge: Padding, Margin or Position.</summary>
        public void Edge(long part, string setting, int edge, double size)
        {
            yoga.Call("Node.set" + setting, part, edge, Bits.Of(size));
        }

        public void Put(long child, long into)
        {
            yoga.Call("Node.insertChild", into, child, yoga.Call("Node.getChildCount", into));
        }

        /// <summary>Finds the places of all parts in this one.</summary>
        public void Do(long window, double width, double height)
        {
            // 1: from left to right.
            yoga.Call("Node.calculateLayout", window, Bits.Of(width), Bits.Of(height), 1);
        }

        /// <summary>Where a part is in the one that it lies in: Left, Top, Width or Height.</summary>
        public double Get(long part, string what)
        {
            return Bits.Double(yoga.Call("Node.getComputed" + what, part));
        }

        /// <summary>Forgets a part and all in it.</summary>
        public void Free(long part)
        {
            while (yoga.Call("Node.getChildCount", part) > 0)
            {
                long child = yoga.Call("Node.getChild", part, 0);
                yoga.Call("Node.removeChild", part, child);
                Free(child);
            }
            yoga.Call("Node.destroy", part);
        }
    }
}
