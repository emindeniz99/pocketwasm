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
                case "FULL": return isHigh ? 189168 : 195636;
                case "TINY": return isHigh ? 117723 : 126539;
                case "WASM_NO_VALIDATOR": return isHigh ? 13885 : 13819;
                case "WASM_NO_SIMD": return isHigh ? 13069 : 12956;
                case "WASM_NO_RELAXED_SIMD": return isHigh ? 736 : 1542;
                case "WASM_NO_EXCEPTIONS": return isHigh ? 6454 : 5074;
                case "WASM_NO_TAIL_CALLS": return isHigh ? 325 : 1042;
                case "WASM_NO_FUNCTION_REFERENCES": return isHigh ? 24045 : 24587;
                case "WASM_NO_GC": return isHigh ? 18146 : 19207;
                case "WASM_NO_MEMORIES": return isHigh ? 2891 : 2704;
                case "WASM_NO_PIECES": return isHigh ? 2356 : 2535;
                case "WASM_NO_WASI": return isHigh ? 5574 : 7033;
                case "WASM_NO_SNAPSHOTS": return isHigh ? 9645 : 8982;
                case "WASM_NO_SAVED_START": return isHigh ? 3256 : 3460;
                case "WASM_NO_PAUSE": return isHigh ? 10924 : 12021;
                case "WASM_NO_STACKS": return isHigh ? 5672 : 4058;
                case "WASM_NO_JOIN": return isHigh ? 8196 : 5260;
                case "WASM_NO_SERVICES": return isHigh ? 25317 : 26415;
                case "WASM_NO_TRACES": return isHigh ? 6464 : 6588;
                case "WASM_NO_URL": return isHigh ? 5145 : 4174;
                case "WASM_NO_LOADER": return isHigh ? 4911 : 5151;
                case "WASM_ATOMICS": return isHigh ? 3273 : 2926;
                case "WASM_BROWSER": return isHigh ? 915 : 482;
                case "WASM_SIGNATURES": return isHigh ? 8595 : 5935;
                case "WASM_COMPONENTS": return isHigh ? 91912 : 94575;
                case "WASM_NO_ASYNC": return isHigh ? 22490 : 22277;
                case "WEB": return isHigh ? 231151 : 135156;
                default: return -1;
            }
        }
    }
}
