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
                case "FULL": return isHigh ? 194583 : 200494;
                case "TINY": return isHigh ? 111681 : 120586;
                case "WASM_NO_VALIDATOR": return isHigh ? 12520 : 10313;
                case "WASM_NO_SIMD": return isHigh ? 12568 : 10702;
                case "WASM_NO_RELAXED_SIMD": return isHigh ? 607 : 422;
                case "WASM_NO_EXCEPTIONS": return isHigh ? 5207 : 4163;
                case "WASM_NO_TAIL_CALLS": return isHigh ? 30 : 468;
                case "WASM_NO_FUNCTION_REFERENCES": return isHigh ? 23451 : 24559;
                case "WASM_NO_GC": return isHigh ? 18242 : 19997;
                case "WASM_NO_MEMORIES": return isHigh ? 2107 : 2448;
                case "WASM_NO_PIECES": return isHigh ? 965 : 822;
                case "WASM_NO_WASI": return isHigh ? 5183 : 4865;
                case "WASM_NO_SNAPSHOTS": return isHigh ? 8204 : 6101;
                case "WASM_NO_SAVED_START": return isHigh ? 2481 : 2759;
                case "WASM_NO_PAUSE": return isHigh ? 9094 : 9558;
                case "WASM_NO_STACKS": return isHigh ? 8345 : 7175;
                case "WASM_NO_JOIN": return isHigh ? 6900 : 5073;
                case "WASM_NO_SERVICES": return isHigh ? 15163 : 16568;
                case "WASM_NO_FILES": return isHigh ? 9705 : 8890;
                case "WASM_NO_TRACES": return isHigh ? 4269 : 4477;
                case "WASM_NO_BEHAVIOUR": return isHigh ? 27229 : 24863;
                case "WASM_NO_URL": return isHigh ? 6877 : 5957;
                case "WASM_NO_LOADER": return isHigh ? 5836 : 5533;
                case "WASM_LOWERED": return isHigh ? 4562 : 4345;
                case "WASM_ATOMICS": return isHigh ? 2680 : 3536;
                case "WASM_BROWSER": return isHigh ? 755 : 186;
                case "WASM_SIGNATURES": return isHigh ? 9335 : 6202;
                case "WASM_GUESTS": return isHigh ? 39668 : 49938;
                case "WASM_NO_GUEST_PLUGINS": return isHigh ? 9529 : 15487;
                case "WASM_NO_GUEST_SCRIPTS": return isHigh ? 26877 : 29284;
                case "WASM_COMPONENTS": return isHigh ? 93623 : 99258;
                case "WASM_NO_ASYNC": return isHigh ? 20080 : 21919;
                case "WEB": return isHigh ? 231151 : 135156;
                default: return -1;
            }
        }
    }
}
