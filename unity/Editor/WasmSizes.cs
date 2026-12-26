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
                case "FULL": return isHigh ? 194108 : 199693;
                case "TINY": return isHigh ? 121243 : 130183;
                case "WASM_NO_VALIDATOR": return isHigh ? 11702 : 11042;
                case "WASM_NO_SIMD": return isHigh ? 12496 : 10291;
                case "WASM_NO_RELAXED_SIMD": return isHigh ? 1262 : 366;
                case "WASM_NO_EXCEPTIONS": return isHigh ? 5301 : 3586;
                case "WASM_NO_TAIL_CALLS": return isHigh ? 929 : 583;
                case "WASM_NO_FUNCTION_REFERENCES": return isHigh ? 24308 : 24996;
                case "WASM_NO_GC": return isHigh ? 19411 : 20081;
                case "WASM_NO_MEMORIES": return isHigh ? 2136 : 1600;
                case "WASM_NO_PIECES": return isHigh ? 1918 : 2137;
                case "WASM_NO_WASI": return isHigh ? 5290 : 4396;
                case "WASM_NO_SNAPSHOTS": return isHigh ? 8106 : 6257;
                case "WASM_NO_SAVED_START": return isHigh ? 2589 : 3783;
                case "WASM_NO_PAUSE": return isHigh ? 6369 : 6759;
                case "WASM_NO_STACKS": return isHigh ? 7905 : 7076;
                case "WASM_NO_JOIN": return isHigh ? 7138 : 4124;
                case "WASM_NO_SERVICES": return isHigh ? 25025 : 24994;
                case "WASM_NO_TRACES": return isHigh ? 4276 : 4770;
                case "WASM_NO_URL": return isHigh ? 4460 : 3528;
                case "WASM_NO_LOADER": return isHigh ? 4107 : 3744;
                case "WASM_LOWERED": return isHigh ? 1165 : 1717;
                case "WASM_LOWERED_VALUES": return isHigh ? 2192 : 2316;
                case "WASM_ATOMICS": return isHigh ? 2375 : 3439;
                case "WASM_SIGNATURES": return isHigh ? 8747 : 6090;
                case "WASM_COMPONENTS": return isHigh ? 91360 : 96937;
                case "WASM_NO_ASYNC": return isHigh ? 20899 : 20466;
                case "WEB": return isHigh ? 231151 : 135156;
                default: return -1;
            }
        }
    }
}
