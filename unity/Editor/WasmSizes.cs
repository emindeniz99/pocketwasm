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
                case "FULL": return isHigh ? 361583 : 360299;
                case "TINY": return isHigh ? 176354 : 181202;
                case "WASM_NO_VALIDATOR": return isHigh ? 13144 : 11867;
                case "WASM_NO_SIMD": return isHigh ? 13335 : 13190;
                case "WASM_NO_RELAXED_SIMD": return isHigh ? 1530 : 209;
                case "WASM_NO_EXCEPTIONS": return isHigh ? 6243 : 4339;
                case "WASM_NO_TAIL_CALLS": return isHigh ? 602 : 64;
                case "WASM_NO_FUNCTION_REFERENCES": return isHigh ? 22749 : 23895;
                case "WASM_NO_GC": return isHigh ? 18263 : 19029;
                case "WASM_NO_MEMORIES": return isHigh ? 3099 : 1918;
                case "WASM_NO_PIECES": return isHigh ? 10764 : 9489;
                case "WASM_NO_LOWERED": return isHigh ? 8473 : 8331;
                case "WASM_NO_WASI": return isHigh ? 5658 : 3346;
                case "WASM_NO_SNAPSHOTS": return isHigh ? 16003 : 17416;
                case "WASM_NO_SAVED_START": return isHigh ? 7635 : 6820;
                case "WASM_NO_PAUSE": return isHigh ? 38844 : 38975;
                case "WASM_NO_STACKS": return isHigh ? 10645 : 9577;
                case "WASM_NO_JOIN": return isHigh ? 6280 : 4212;
                case "WASM_NO_SERVICES": return isHigh ? 39578 : 42274;
                case "WASM_NO_FILES": return isHigh ? 12261 : 10730;
                case "WASM_NO_SOCKETS": return isHigh ? 116623 : 108167;
                case "WASM_NO_TRACES": return isHigh ? 5405 : 4560;
                case "WASM_NO_SECOND_SWITCH": return isHigh ? 1060 : 562;
                case "WASM_NO_BEHAVIOUR": return isHigh ? 55306 : 42486;
                case "WASM_NO_URL": return isHigh ? 32974 : 32852;
                case "WASM_NO_HTTP": return isHigh ? 24428 : 25787;
                case "WASM_NO_LOADER": return isHigh ? 7707 : 8622;
                case "WASM_ATOMICS": return isHigh ? 2381 : 2135;
                case "WASM_BROWSER": return isHigh ? 698 : 750;
                case "WASM_SIGNATURES": return isHigh ? 9061 : 4885;
                case "WASM_GUESTS": return isHigh ? 51493 : 58307;
                case "WASM_NO_GUEST_PLUGINS": return isHigh ? 15657 : 22181;
                case "WASM_NO_GUEST_SCRIPTS": return isHigh ? 30910 : 33878;
                case "WASM_COMPILED": return isHigh ? 2663 : 7542;
                case "WASM_COMPONENTS": return isHigh ? 96127 : 104030;
                case "WASM_NO_ASYNC": return isHigh ? 20837 : 21832;
                case "WEB": return isHigh ? 231151 : 135156;
                default: return -1;
            }
        }
    }
}
