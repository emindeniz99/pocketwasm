using System;
using UnityEngine;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("PocketWasm.Editor")]

namespace PocketWasm
{
    /// <summary>A .wasm file of the project, as an asset.</summary>
    public sealed class WasmFile : ScriptableObject
    {
        // Not in the Inspector: it would show each byte.
        [SerializeField, HideInInspector]
        internal byte[] bytes = new byte[0];

        // The editor has read and checked it, so the game need not do it again at each start.
        [SerializeField, HideInInspector]
        internal bool isChecked = false;

        [NonSerialized]
        Module module;

        // What module was made of.
        [NonSerialized]
        byte[] read;

        /// <summary>The bytes of the file.</summary>
        public byte[] Bytes
        {
            get { return bytes; }
        }

        /// <summary>The module in the file, the same one each time: it is read once, and it keeps the code that its last instance made, so the next copy of a prefab or the next start of an event is shorter. That memory stays as long as the asset.</summary>
        /// <exception cref="WasmTrap">It is no module, or a part of the engine that it needs is not in the game.</exception>
        public Module Module
        {
            get
            {
                // In the editor an import gives other bytes to the same object.
                if (module == null || read != bytes)
                {
                    module = new Module(bytes, !isChecked);
                    read = bytes;
                }
                return module;
            }
        }
    }
}
