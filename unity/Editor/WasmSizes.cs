// Written by tools/sizes.py of the repository. Do not edit.
namespace WasmCore.Editor
{
    static class WasmSizes
    {
        /// <summary>What a part adds to the download of a phone, in bytes: with the stripping level High, and with Minimal.</summary>
        public static int Of(string symbol, bool isHigh)
        {
            switch (symbol)
            {
                case "FULL": return isHigh ? 194610 : 200168;
                case "TINY": return isHigh ? 122706 : 130506;
                case "WASM_NO_VALIDATOR": return isHigh ? 12777 : 8530;
                case "WASM_NO_SIMD": return isHigh ? 11631 : 9722;
                case "WASM_NO_RELAXED_SIMD": return isHigh ? 518 : 582;
                case "WASM_NO_EXCEPTIONS": return isHigh ? 4929 : 3837;
                case "WASM_NO_TAIL_CALLS": return isHigh ? 592 : 206;
                case "WASM_NO_FUNCTION_REFERENCES": return isHigh ? 24335 : 23788;
                case "WASM_NO_GC": return isHigh ? 19395 : 18757;
                case "WASM_NO_MEMORIES": return isHigh ? 1847 : 1375;
                case "WASM_NO_PIECES": return isHigh ? 2137 : 1445;
                case "WASM_NO_WASI": return isHigh ? 5278 : 3842;
                case "WASM_NO_SNAPSHOTS": return isHigh ? 7281 : 5054;
                case "WASM_NO_SAVED_START": return isHigh ? 3002 : 1845;
                case "WASM_NO_PAUSE": return isHigh ? 6416 : 6040;
                case "WASM_NO_STACKS": return isHigh ? 8327 : 6001;
                case "WASM_NO_JOIN": return isHigh ? 5850 : 4948;
                case "WASM_NO_SERVICES": return isHigh ? 24703 : 23845;
                case "WASM_NO_TRACES": return isHigh ? 3732 : 3629;
                case "WASM_NO_BEHAVIOUR": return isHigh ? 21391 : 17739;
                case "WASM_NO_URL": return isHigh ? 3477 : 3507;
                case "WASM_NO_LOADER": return isHigh ? 3642 : 3465;
                case "WASM_ATOMICS": return isHigh ? 2264 : 3443;
                case "WASM_SIGNATURES": return isHigh ? 8887 : 5985;
                case "WASM_GUESTS": return isHigh ? 35323 : 43153;
                case "WASM_NO_GUEST_PLUGINS": return isHigh ? 8030 : 11741;
                case "WASM_NO_GUEST_SCRIPTS": return isHigh ? 23512 : 26122;
                case "WASM_COMPONENTS": return isHigh ? 91504 : 96929;
                case "WASM_NO_ASYNC": return isHigh ? 20060 : 18869;
                case "WEB": return isHigh ? 231151 : 135156;
                default: return -1;
            }
        }
    }
}
