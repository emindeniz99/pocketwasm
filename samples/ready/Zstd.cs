using System;

#nullable disable
#if UNITY_5_3_OR_NEWER
// Without these lines a WebGL build does not check arrays. The attribute is in Runtime/Checks.cs of the package, src/PocketWasm/Checks.cs here: copy that file too, once.
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, true)]
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, true)]
#endif

namespace PocketWasm.Samples
{
    /// <summary>
    /// Unpacks what zstd packed: 23 KB, zstd-decoder.wasm of the npm package zstd-wasm-decoder. It imports nothing at all, so it is the simplest one here.
    /// Its functions have short names; its JavaScript says what they are: pb where to begin with the output, dS unpack one block of bytes, cd take a dictionary.
    /// </summary>
    sealed class Zstd
    {
        // What fits in at once, packed and unpacked. The memory of the module has room for both and does not grow.
        const int MostPacked = 1 << 21,
            MostUnpacked = 9830464;

        readonly Instance wasm;
        readonly int room;

        public Zstd(Module zstd, Limits limits = null)
        {
            wasm = new Instance(zstd, new Imports(), new Store(limits));
            wasm.Call("_initialize");
            room = (int)wasm.Call("malloc", MostPacked);
        }

        /// <summary>Unpacks at most 2 MB of packed bytes into at most 9.8 MB.</summary>
        public byte[] Unpack(byte[] packed)
        {
            if (packed.Length > MostPacked)
                throw new ArgumentException("more than 2 MB: pack it in parts");
            int to = room + MostPacked;
            wasm.Memory.Write(room, packed);
            wasm.Call("pb", to);
            int length = (int)wasm.Call("dS", to, MostUnpacked, room, packed.Length);
            if (length < 0)
                throw new FormatException("these are not the bytes that zstd packed: its error " + -length);
            return wasm.Memory.Read(to, length).ToArray();
        }
    }
}
