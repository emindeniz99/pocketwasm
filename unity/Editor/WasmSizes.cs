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
                case "FULL": return isHigh ? 189168 : 195668;
                case "TINY": return isHigh ? 117723 : 126539;
                case "WASM_NO_VALIDATOR": return isHigh ? 13885 : 13808;
                case "WASM_NO_SIMD": return isHigh ? 13069 : 12934;
                case "WASM_NO_RELAXED_SIMD": return isHigh ? 736 : 1559;
                case "WASM_NO_EXCEPTIONS": return isHigh ? 6454 : 4921;
                case "WASM_NO_TAIL_CALLS": return isHigh ? 325 : 934;
                case "WASM_NO_FUNCTION_REFERENCES": return isHigh ? 24045 : 24773;
                case "WASM_NO_GC": return isHigh ? 18146 : 19174;
                case "WASM_NO_MEMORIES": return isHigh ? 2891 : 2876;
                case "WASM_NO_PIECES": return isHigh ? 2356 : 2553;
                case "WASM_NO_WASI": return isHigh ? 5574 : 7102;
                case "WASM_NO_SNAPSHOTS": return isHigh ? 9645 : 8972;
                case "WASM_NO_SAVED_START": return isHigh ? 3256 : 3419;
                case "WASM_NO_PAUSE": return isHigh ? 10924 : 12001;
                case "WASM_NO_STACKS": return isHigh ? 5672 : 3756;
                case "WASM_NO_JOIN": return isHigh ? 8196 : 5351;
                case "WASM_NO_SERVICES": return isHigh ? 25317 : 26389;
                case "WASM_NO_TRACES": return isHigh ? 6464 : 6620;
                case "WASM_NO_URL": return isHigh ? 5145 : 4305;
                case "WASM_NO_LOADER": return isHigh ? 4911 : 5357;
                case "WASM_ATOMICS": return isHigh ? 3273 : 2961;
                case "WASM_SIGNATURES": return isHigh ? 8595 : 5983;
                case "WASM_GUESTS": return isHigh ? 35564 : 39017;
                case "WASM_NO_GUEST_PLUGINS": return isHigh ? 7890 : 8200;
                case "WASM_NO_GUEST_SCRIPTS": return isHigh ? 24228 : 25793;
                case "WASM_COMPONENTS": return isHigh ? 91912 : 94476;
                case "WASM_NO_ASYNC": return isHigh ? 22490 : 22081;
                case "WEB": return isHigh ? 231151 : 135156;
                default: return -1;
            }
        }
    }
}
