// Written by tools/sizes.py of the repository. Do not edit.
namespace PocketWasm.Editor
{
    static class WasmSizes
    {
        /// <summary>What a part adds to the download of a phone, in bytes: with the stripping level High, and with Minimal.</summary>
        public static int Of(string symbol, bool isHigh)
        {
            switch (symbol)
            {
                case "FULL": return isHigh ? 242601 : 251055;
                case "TINY": return isHigh ? 175908 : 181716;
                case "WASM_NO_VALIDATOR": return isHigh ? 12356 : 12733;
                case "WASM_NO_SIMD": return isHigh ? 12809 : 13491;
                case "WASM_NO_RELAXED_SIMD": return isHigh ? 286 : 1036;
                case "WASM_NO_EXCEPTIONS": return isHigh ? 5736 : 5218;
                case "WASM_NO_TAIL_CALLS": return isHigh ? 26 : 689;
                case "WASM_NO_FUNCTION_REFERENCES": return isHigh ? 22207 : 24172;
                case "WASM_NO_GC": return isHigh ? 17828 : 19079;
                case "WASM_NO_MEMORIES": return isHigh ? 1832 : 2363;
                case "WASM_NO_PIECES": return isHigh ? 9973 : 10772;
                case "WASM_NO_LOWERED": return isHigh ? 8524 : 8285;
                case "WASM_NO_WASI": return isHigh ? 6317 : 4307;
                case "WASM_NO_SNAPSHOTS": return isHigh ? 15574 : 17435;
                case "WASM_NO_SAVED_START": return isHigh ? 7139 : 8246;
                case "WASM_NO_PAUSE": return isHigh ? 37646 : 39933;
                case "WASM_NO_STACKS": return isHigh ? 10173 : 10099;
                case "WASM_NO_JOIN": return isHigh ? 5633 : 5673;
                case "WASM_NO_SERVICES": return isHigh ? 39367 : 43745;
                case "WASM_NO_FILES": return isHigh ? 11599 : 11487;
                case "WASM_NO_TRACES": return isHigh ? 4545 : 4807;
                case "WASM_NO_SECOND_SWITCH": return isHigh ? 769 : 1313;
                case "WASM_NO_BEHAVIOUR": return isHigh ? 54998 : 43781;
                case "WASM_NO_URL": return isHigh ? 32452 : 32812;
                case "WASM_NO_HTTP": return isHigh ? 23230 : 25969;
                case "WASM_NO_LOADER": return isHigh ? 7158 : 8521;
                case "WASM_ATOMICS": return isHigh ? 3083 : 1449;
                case "WASM_BROWSER": return isHigh ? 1134 : 205;
                case "WASM_SIGNATURES": return isHigh ? 9580 : 6402;
                case "WASM_GUESTS": return isHigh ? 50705 : 57029;
                case "WASM_NO_GUEST_PLUGINS": return isHigh ? 14649 : 22030;
                case "WASM_NO_GUEST_SCRIPTS": return isHigh ? 30493 : 32744;
                case "WASM_COMPILED": return isHigh ? 2956 : 7684;
                case "WASM_COMPONENTS": return isHigh ? 95451 : 101510;
                case "WASM_NO_ASYNC": return isHigh ? 20743 : 22063;
                case "WEB": return isHigh ? 231151 : 135156;
                default: return -1;
            }
        }
    }
}
